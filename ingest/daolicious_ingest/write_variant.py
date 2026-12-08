"""write_variant.py -- Write an adapted variant of one stored recipe (ADR 0034, wish 15c).

A *written variant* is the recipe as a party can cook it with the substitutes the runtime
picked for them, rewritten once where a substitute cooks differently (amounts, a helper
ingredient, a step, a cooking time). It is written on request for one recipe and one set of
swaps, never in bulk, rated with the same pipeline as any recipe and stored in the table
``recipe_variants`` of recipes.db. The app only reads that table and shows the variant after
the household reviewed it once; it never writes or rates one (CLAUDE.md).

Without ``ANTHROPIC_API_KEY`` (or with ``DAOLICIOUS_VARIANTS=off``) nothing is written and
the app keeps the derived view of stage 15b.

CLI::

    python -m daolicious_ingest.write_variant --db data/recipes.db \\
        --recipe yellow-kartoffelgratin --swap 2=Hafersahne
"""

from __future__ import annotations

import argparse
import json
import sqlite3
from collections.abc import Callable, Sequence
from datetime import UTC, datetime
from typing import Any

from daolicious_ingest import departments
from daolicious_ingest.importer import _build_recipe_dict
from daolicious_ingest.llm_translate import RecipeSource
from daolicious_ingest.llm_variant import (
    Change,
    Swap,
    VariantSource,
    VariantWriter,
    WrittenVariant,
    default_writer,
)
from daolicious_ingest.logs import get_logger
from daolicious_ingest.rules_stamp import current_stamp
from daolicious_ingest.score_bridge import score_recipe
from daolicious_ingest.write_db import connect, create_schema

_log = get_logger(__name__)

BASE_ORIGINAL = "original"

_TIME_KEYS: tuple[str, ...] = (
    "prep_time_minutes",
    "cook_time_minutes",
    "rest_time_minutes",
    "total_time_minutes",
)

ScoreFn = Callable[[dict[str, Any]], dict[str, Any]]


def swaps_key(swaps: Sequence[Swap]) -> str:
    """What a variant resolves, as stored in ``recipe_variants.concerns``: ``line=substitute``
    per swap, by line, joined with ``|`` (``1=Hafersahne|4=Reismehl``).

    Keyed by the swaps rather than by trait names (ADR 0034 addendum): two parties that need
    the same substitutes share one variant, and the runtime finds it from the substitutes it
    already picked (``StoredVariant.SwapKey`` in C#, same format).
    """
    return "|".join(f"{s.line}={s.substitute}" for s in sorted(swaps, key=lambda s: s.line))


def read_base(conn: sqlite3.Connection, recipe_id: str) -> dict[str, Any] | None:
    """The stored recipe a variant is written from, or None when it does not exist."""
    conn.row_factory = sqlite3.Row
    try:
        row = conn.execute(
            "SELECT id, title, source_url, ingredients_json, instructions_json, servings, "
            + ", ".join(_TIME_KEYS)
            + " FROM recipes WHERE id = ?",
            (recipe_id,),
        ).fetchone()
    finally:
        conn.row_factory = None
    return dict(row) if row is not None else None


def base_source(row: dict[str, Any]) -> RecipeSource:
    """The base text: title, raw ingredient lines and steps (hash shared with translations)."""
    lines = tuple(
        str(item.get("raw", "")).strip()
        for item in json.loads(row["ingredients_json"] or "[]")
        if isinstance(item, dict)
    )
    steps = tuple(str(s) for s in json.loads(row["instructions_json"] or "[]"))
    return RecipeSource(str(row["title"]), lines, steps)


def swaps_for(row: dict[str, Any], picks: dict[int, str]) -> tuple[Swap, ...]:
    """Swaps from ``line index -> substitute``; the original is the line's stored name.

    Raises ValueError for a line the recipe does not have.
    """
    ingredients = json.loads(row["ingredients_json"] or "[]")
    swaps = []
    for line, substitute in sorted(picks.items()):
        if not 0 <= line < len(ingredients) or not substitute.strip():
            raise ValueError(f"No ingredient line {line} to swap.")
        item = ingredients[line]
        original = str(item.get("canonical_name") or item.get("name") or item.get("raw") or "")
        swaps.append(Swap(line, original, substitute.strip()))
    return tuple(swaps)


def rate(row: dict[str, Any], variant: WrittenVariant, score_fn: ScoreFn) -> dict[str, Any]:
    """Rate the variant's lines with the same pipeline as an import (roles, scorer)."""
    raw = {
        "title": row["title"],
        "source_url": row["source_url"],
        "ingredients": [text for text, _ in variant.ingredients],
        "instructions": list(variant.instructions),
        "servings": row["servings"],
        **dict(zip(_TIME_KEYS, variant.times, strict=True)),
    }
    enriched = score_fn(_build_recipe_dict(str(row["source_url"]), str(row["id"]), raw, None))
    departments.annotate(enriched)
    return enriched


def upsert_variant(  # noqa: PLR0913 -- one row, every part named
    conn: sqlite3.Connection,
    *,
    recipe_id: str,
    concerns: str,
    variant: WrittenVariant,
    enriched: dict[str, Any],
    source_hash: str,
    written_at: str,
    base: str = BASE_ORIGINAL,
) -> None:
    """Store a rated variant (INSERT OR REPLACE). Commit is the caller's responsibility."""
    ingredients = enriched.get("ingredients", [])
    for item, (_, replaces) in zip(ingredients, variant.ingredients, strict=False):
        if isinstance(item, dict):
            item["replaces"] = replaces
    changes = [{"kind": c.kind, "where": c.where, "reason": c.reason} for c in variant.changes]
    conn.execute(
        """
        INSERT OR REPLACE INTO recipe_variants (
            recipe_id, base, concerns, ingredients_json, instructions_json, flags_json,
            changes_json, verdict, prep_time_minutes, cook_time_minutes, rest_time_minutes,
            total_time_minutes, flags_version, rules_stamp, source_hash, written_at
        ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
        """,
        (
            recipe_id,
            base,
            concerns,
            json.dumps(ingredients, ensure_ascii=False),
            json.dumps(list(variant.instructions), ensure_ascii=False),
            json.dumps(enriched.get("flags", []), ensure_ascii=False),
            json.dumps(changes, ensure_ascii=False),
            int(enriched["verdict"]),
            *variant.times,
            enriched.get("flags_version"),
            enriched.get("rules_stamp") or current_stamp(),
            source_hash,
            written_at,
        ),
    )


def stale_variants(conn: sqlite3.Connection) -> list[tuple[str, str, str]]:
    """Variants whose base text changed since they were written (ADR 0034, decision 3)."""
    rows = conn.execute(
        "SELECT v.recipe_id, v.base, v.concerns, v.source_hash FROM recipe_variants v"
    ).fetchall()
    stale = []
    for recipe_id, base, concerns, source_hash in rows:
        row = read_base(conn, recipe_id)
        if row is None or base_source(row).source_hash() != source_hash:
            stale.append((recipe_id, base, concerns))
    return stale


def _stored_variant(row: sqlite3.Row) -> WrittenVariant:
    """A stored variant back as written, for re-rating it under new rules."""
    lines = json.loads(row["ingredients_json"] or "[]")
    return WrittenVariant(
        tuple((str(item.get("raw", "")), int(item.get("replaces", -1))) for item in lines),
        tuple(json.loads(row["instructions_json"] or "[]")),
        tuple(row[k] for k in _TIME_KEYS),
        tuple(
            Change(str(c["kind"]), int(c["where"]), str(c["reason"]))
            for c in json.loads(row["changes_json"] or "[]")
        ),
    )


def refresh_variants(conn: sqlite3.Connection, stamp: str, score_fn: ScoreFn) -> tuple[int, int]:
    """Keep stored variants true after an update (ADR 0034, decision 3; ADR 0019).

    A variant whose base text changed is removed (the app falls back to the derived view
    until a new one is written on request); one rated under older rules is re-rated from its
    stored lines. Returns (removed, re-rated); a variant that fails to re-rate is logged and
    kept. Commit is the caller's responsibility.
    """
    removed = 0
    for recipe_id, base, concerns in stale_variants(conn):
        conn.execute(
            "DELETE FROM recipe_variants WHERE recipe_id = ? AND base = ? AND concerns = ?",
            (recipe_id, base, concerns),
        )
        removed += 1
    conn.row_factory = sqlite3.Row
    try:
        rows = conn.execute(
            "SELECT * FROM recipe_variants WHERE rules_stamp IS NULL OR rules_stamp <> ?",
            (stamp,),
        ).fetchall()
    finally:
        conn.row_factory = None
    rerated = 0
    for row in rows:
        base_row = read_base(conn, row["recipe_id"])
        if base_row is None:
            continue
        try:
            variant = _stored_variant(row)
            enriched = rate(base_row, variant, score_fn)
        except Exception as exc:
            _log.warning("Variant %s (%s) not re-rated: %s", row["recipe_id"], row["concerns"], exc)
            continue
        enriched["rules_stamp"] = stamp
        upsert_variant(
            conn,
            recipe_id=row["recipe_id"],
            concerns=row["concerns"],
            variant=variant,
            enriched=enriched,
            source_hash=row["source_hash"],
            written_at=row["written_at"],
            base=row["base"],
        )
        rerated += 1
    return removed, rerated


def write_variant(  # noqa: PLR0913 -- keyword injection points, like import_url
    db_path: str,
    recipe_id: str,
    picks: dict[int, str],
    *,
    writer: VariantWriter | None = None,
    score_fn: ScoreFn | None = None,
    now_fn: Callable[[], str] | None = None,
) -> str:
    """Write, rate and store one variant. Returns ``written``, ``missing``, ``off`` or ``failed``.

    Never raises for LLM problems: without a writer or with an answer that does not fit the
    recipe nothing is stored and the app keeps its derived view.
    """
    if not picks:
        raise ValueError("A variant needs at least one swap.")
    conn = connect(db_path)
    try:
        create_schema(conn)
        row = read_base(conn, recipe_id)
        if row is None:
            return "missing"
        writer = writer if writer is not None else default_writer(db_path)
        if writer is None:
            return "off"
        recipe = base_source(row)
        times = tuple(row[k] for k in _TIME_KEYS)
        swaps = swaps_for(row, picks)
        variant = writer.write(VariantSource(recipe, times, swaps))
        if variant is None:
            return "failed"
        enriched = rate(row, variant, score_fn or score_recipe)
        written_at = (now_fn or _now)()
        upsert_variant(
            conn,
            recipe_id=recipe_id,
            concerns=swaps_key(swaps),
            variant=variant,
            enriched=enriched,
            source_hash=recipe.source_hash(),
            written_at=written_at,
        )
        conn.commit()
        return "written"
    finally:
        conn.close()


def _now() -> str:
    return datetime.now(UTC).replace(microsecond=0).isoformat()


def _parse_swap(text: str) -> tuple[int, str]:
    line, _, substitute = text.partition("=")
    if not substitute.strip():
        raise argparse.ArgumentTypeError("--swap needs LINE=SUBSTITUTE")
    try:
        return int(line), substitute.strip()
    except ValueError as exc:
        raise argparse.ArgumentTypeError("--swap needs a line number") from exc


def main(argv: Sequence[str] | None = None) -> None:
    """argparse entry point: write one variant on request."""
    parser = argparse.ArgumentParser(description="Write an adapted variant of a stored recipe.")
    parser.add_argument("--db", default="data/recipes.db")
    parser.add_argument("--recipe", required=True, help="Recipe ID")
    parser.add_argument(
        "--swap", action="append", type=_parse_swap, required=True, help="LINE=SUBSTITUTE"
    )
    args = parser.parse_args(argv)
    result = write_variant(args.db, args.recipe, dict(args.swap))
    _log.info("Variant of %s: %s", args.recipe, result)
    print(result)


if __name__ == "__main__":
    main()
