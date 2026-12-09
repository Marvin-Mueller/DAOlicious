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
        --recipe yellow-kartoffelgratin --swap 2=Hafersahne [--base own:<household>]
"""

from __future__ import annotations

import argparse
import json
import re
import sqlite3
from collections.abc import Callable, Sequence
from datetime import UTC, datetime
from typing import Any

from daolicious_ingest import departments, techniques, variant_store
from daolicious_ingest.llm_role import RoleClassifier, default_role_classifier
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
from daolicious_ingest.recipe_build import build_recipe_dict, stored_roles
from daolicious_ingest.rules_stamp import current_stamp
from daolicious_ingest.score_bridge import score_recipe
from daolicious_ingest.write_db import connect, create_schema

_log = get_logger(__name__)

BASE_ORIGINAL = variant_store.ORIGINAL_BASE

_TIME_KEYS: tuple[str, ...] = (
    "prep_time_minutes",
    "cook_time_minutes",
    "rest_time_minutes",
    "total_time_minutes",
)

ScoreFn = Callable[[dict[str, Any]], dict[str, Any]]
ScoreMany = Callable[[list[dict[str, Any]]], list[dict[str, Any]]]

_KEY_SEPARATORS = ("|", "=")
#: ``ingest_meta`` key prefix: a variant that failed to re-rate under a stamp is not retried
#: until the stamp changes (same rule as recipes in rerate.py).
_FAILED_PREFIX = "variant_failed:"

#: An own version's base as the app passes it: ``own:`` and a household id.
_OWN_BASE = re.compile(re.escape(variant_store.OWN_PREFIX) + r"[A-Za-z0-9_-]+")


def swaps_key(swaps: Sequence[Swap]) -> str:
    """What a variant resolves, as stored in ``recipe_variants.concerns``: ``line=substitute``
    per swap, by line, joined with ``|`` (``1=Hafersahne|4=Reismehl``).

    Keyed by the swaps rather than by trait names (ADR 0034 addendum): two parties that need
    the same substitutes share one variant, and the runtime finds it from the substitutes it
    already picked (``StoredVariant.SwapKey`` in C#, same format).
    """
    return "|".join(f"{s.line}={s.substitute}" for s in sorted(swaps, key=lambda s: s.line))


def read_base(
    conn: sqlite3.Connection, recipe_id: str, base: str = BASE_ORIGINAL
) -> dict[str, Any] | None:
    """The stored text a variant is written from, or None when it does not exist.

    *base* ``original`` is the recipe row; ``own:<household>`` is that household's own version
    (wish 43b) laid over the recipe row: its lines, steps and times, and its title and servings
    where it has them. None when the household keeps no own version of the recipe.
    """
    conn.row_factory = sqlite3.Row
    try:
        row = conn.execute(
            "SELECT id, title, source_url, ingredients_json, instructions_json, servings, "
            + ", ".join(_TIME_KEYS)
            + " FROM recipes WHERE id = ?",
            (recipe_id,),
        ).fetchone()
        own = (
            conn.execute(
                "SELECT title, servings, ingredients_json, instructions_json, "
                + ", ".join(_TIME_KEYS)
                + " FROM recipe_variants WHERE recipe_id = ? AND base = ? AND concerns = ?",
                (recipe_id, base, variant_store.OWN_CONCERNS),
            ).fetchone()
            if row is not None and variant_store.is_own_base(base)
            else None
        )
    finally:
        conn.row_factory = None
    if row is None or (variant_store.is_own_base(base) and own is None):
        return None
    if own is None:
        return dict(row)
    overrides = {key: own[key] for key in own.keys() if own[key] is not None}  # noqa: SIM118
    return {**dict(row), **overrides}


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

    Raises ValueError for a line the recipe does not have, and for a substitute that holds
    a separator of the key (``|`` or ``=``).
    """
    ingredients = json.loads(row["ingredients_json"] or "[]")
    swaps = []
    for line, substitute in sorted(picks.items()):
        if not 0 <= line < len(ingredients) or not substitute.strip():
            raise ValueError(f"No ingredient line {line} to swap.")
        if any(sep in substitute for sep in _KEY_SEPARATORS):
            raise ValueError(f"Substitute {substitute!r} holds a key separator (| or =).")
        item = ingredients[line]
        original = str(item.get("canonical_name") or item.get("name") or item.get("raw") or "")
        swaps.append(Swap(line, original, substitute.strip()))
    return tuple(swaps)


def variant_input(
    row: dict[str, Any], variant: WrittenVariant, classifier: RoleClassifier | None
) -> dict[str, Any]:
    """Scorer input of a variant, built like an import; untouched lines keep the base's role."""
    raw = {
        "title": row["title"],
        "source_url": row["source_url"],
        "ingredients": [text for text, _ in variant.ingredients],
        "instructions": list(variant.instructions),
        "servings": row["servings"],
        **dict(zip(_TIME_KEYS, variant.times, strict=True)),
    }
    kept = stored_roles(row.get("ingredients_json"))  # a new title never flips them (#405)
    return build_recipe_dict(str(row["source_url"]), str(row["id"]), raw, classifier, kept)


def rate(
    row: dict[str, Any],
    variant: WrittenVariant,
    score_fn: ScoreFn,
    classifier: RoleClassifier | None = None,
) -> dict[str, Any]:
    """Rate the variant's lines with the same pipeline as an import (roles, scorer).

    Pass the same role classifier as the base's import, so a line the variant did not
    touch keeps its structural role (and the variant its Red/Yellow decision).
    """
    enriched = score_fn(variant_input(row, variant, classifier))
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
    title: str | None = None,
    servings: int | None = None,
) -> None:
    """Store a rated variant (INSERT OR REPLACE). Commit is the caller's responsibility.

    *title* and *servings* are an own version's (wish 43b; None = the base's). An own version
    also keeps its nutrition values (the original's would not match its lines).
    """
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
            total_time_minutes, flags_version, rules_stamp, source_hash, written_at,
            techniques_json, title, servings, nutrition_json
        ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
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
            # The variant's own steps (docs/features/techniques.md): tagged like the recipe's.
            json.dumps(techniques.tag(list(variant.instructions)), ensure_ascii=False),
            title,
            servings,
            _own_nutrition(base, concerns, enriched),
        ),
    )


def _own_nutrition(base: str, concerns: str, enriched: dict[str, Any]) -> str | None:
    """An own version's nutrition values from the scorer; NULL for adapted variants."""
    nutrition = enriched.get("nutrition")
    own = variant_store.is_own_base(base) and concerns == variant_store.OWN_CONCERNS
    if not own or nutrition is None:
        return None
    return json.dumps(nutrition, ensure_ascii=False)


def stale_variants(conn: sqlite3.Connection) -> list[tuple[str, str, str]]:
    """Variants whose base text changed since they were written (ADR 0034, decision 3).

    Own versions and what stands on them are never stale against the original (wish 43b):
    the household keeps its text, the app says "changed since"; adapted variants on top of an
    own version are dropped when that version is saved again (import_draft).
    """
    rows = conn.execute(
        "SELECT v.recipe_id, v.base, v.concerns, v.source_hash FROM recipe_variants v "
        "WHERE v.base NOT LIKE 'own:%'"
    ).fetchall()
    stale = []
    for recipe_id, base, concerns, source_hash in rows:
        row = read_base(conn, recipe_id)
        try:
            current = None if row is None else base_source(row).source_hash()
        except (ValueError, TypeError, AttributeError):
            current = None  # unreadable base: the variant cannot be trusted either
        if current != source_hash:
            stale.append((recipe_id, base, concerns))
    return stale


def variants_due(conn: sqlite3.Connection, stamp: str) -> bool:
    """True when any stored variant was rated under other rules than *stamp*."""
    row = conn.execute(
        "SELECT 1 FROM recipe_variants WHERE rules_stamp IS NULL OR rules_stamp <> ? LIMIT 1",
        (stamp,),
    ).fetchone()
    return row is not None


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


def refresh_variants(
    conn: sqlite3.Connection,
    stamp: str,
    score_many: ScoreMany,
    classifier: RoleClassifier | None = None,
) -> tuple[int, int]:
    """Keep stored variants true after an update (ADR 0034, decision 3; ADR 0019).

    A variant whose base text changed (or cannot be read) is removed: the app falls back to
    the derived view until a new one is written on request. Variants rated under older rules
    are re-rated from their stored lines in one scorer batch, with the role classifier of the
    re-rating. Returns (removed, re-rated). A variant that fails to re-rate is logged, kept and
    not retried until the stamp changes. Commit is the caller's responsibility.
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
    batch: list[tuple[sqlite3.Row, WrittenVariant, dict[str, Any]]] = []
    for row in rows:
        failed_key = _FAILED_PREFIX + f"{row['recipe_id']}|{row['base']}|{row['concerns']}"
        if _failed_under(conn, failed_key, stamp):
            continue
        # An adapted text on top of an own version is rated on that version's lines; the own
        # version itself on the original's, with its own title and servings.
        on_own = variant_store.is_own_base(row["base"]) and row["concerns"]
        base_row = read_base(conn, row["recipe_id"], row["base"] if on_own else BASE_ORIGINAL)
        if base_row is None:
            continue
        base_row = _with_own_overrides(base_row, row)
        try:
            variant = _stored_variant(row)
            batch.append((row, variant, variant_input(base_row, variant, classifier)))
        except (ValueError, TypeError, KeyError, json.JSONDecodeError) as exc:
            _mark_failed(conn, failed_key, stamp, exc)
    rerated = 0
    for (row, variant, _), enriched in zip(batch, _score_all(batch, score_many), strict=True):
        if isinstance(enriched, Exception):
            key = _FAILED_PREFIX + f"{row['recipe_id']}|{row['base']}|{row['concerns']}"
            _mark_failed(conn, key, stamp, enriched)
            continue
        departments.annotate(enriched)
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
            title=row["title"],
            servings=row["servings"],
        )
        rerated += 1
    return removed, rerated


def _with_own_overrides(base_row: dict[str, Any], variant_row: sqlite3.Row) -> dict[str, Any]:
    """The base as an own version shows it: its own title and servings where it has them."""
    keys: tuple[str, ...] = ("title", "servings")
    overrides: dict[str, Any] = {
        key: variant_row[key]
        for key in keys
        if key in variant_row.keys() and variant_row[key] is not None  # noqa: SIM118 -- sqlite3.Row
    }
    return {**base_row, **overrides}


def _score_all(
    batch: list[tuple[sqlite3.Row, WrittenVariant, dict[str, Any]]], score_many: ScoreMany
) -> list[dict[str, Any] | Exception]:
    """One scorer run for all; if that fails, one by one so one bad variant stays alone."""
    inputs = [scorer_in for _, _, scorer_in in batch]
    if not inputs:
        return []
    try:
        return list(score_many(inputs))
    except Exception:
        results: list[dict[str, Any] | Exception] = []
        for item in inputs:
            try:
                results.append(score_many([item])[0])
            except Exception as exc:
                results.append(exc)
        return results


def _failed_under(conn: sqlite3.Connection, key: str, stamp: str) -> bool:
    row = conn.execute("SELECT value FROM ingest_meta WHERE key = ?", (key,)).fetchone()
    return row is not None and row[0] == stamp


def _mark_failed(conn: sqlite3.Connection, key: str, stamp: str, reason: object) -> None:
    _log.warning("%s not re-rated: %s", key.removeprefix(_FAILED_PREFIX), reason)
    conn.execute("INSERT OR REPLACE INTO ingest_meta (key, value) VALUES (?, ?)", (key, stamp))


def write_variant(  # noqa: PLR0913 -- keyword injection points, like import_url
    db_path: str,
    recipe_id: str,
    picks: dict[int, str],
    *,
    writer: VariantWriter | None = None,
    score_fn: ScoreFn | None = None,
    now_fn: Callable[[], str] | None = None,
    role_classifier: RoleClassifier | None = None,
    base: str = BASE_ORIGINAL,
) -> str:
    """Write, rate and store one variant. Returns ``written``, ``missing``, ``off`` or ``failed``.

    *base* ``own:<household>`` writes on top of that household's own version (wish 43b): the
    swaps name its lines, and ``missing`` means it keeps none (any more).
    Never raises for LLM problems: without a writer or with an answer that does not fit the
    recipe nothing is stored and the app keeps its derived view.
    """
    if not picks:
        raise ValueError("A variant needs at least one swap.")
    if base != BASE_ORIGINAL and not _OWN_BASE.fullmatch(base):
        raise ValueError(f"Unknown variant base {base!r}.")
    conn = connect(db_path)
    try:
        create_schema(conn)
        row = read_base(conn, recipe_id, base)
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
        classifier = (
            role_classifier if role_classifier is not None else default_role_classifier(db_path)
        )
        enriched = rate(row, variant, score_fn or score_recipe, classifier)
        written_at = (now_fn or _now)()
        upsert_variant(
            conn,
            recipe_id=recipe_id,
            concerns=swaps_key(swaps),
            variant=variant,
            enriched=enriched,
            source_hash=recipe.source_hash(),
            written_at=written_at,
            base=base,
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
    parser.add_argument(
        "--base",
        default=BASE_ORIGINAL,
        help="original (default) or own:<household> to adapt that household's own version",
    )
    args = parser.parse_args(argv)
    result = write_variant(args.db, args.recipe, dict(args.swap), base=args.base)
    _log.info("Variant of %s: %s", args.recipe, result)
    print(result)


if __name__ == "__main__":
    main()
