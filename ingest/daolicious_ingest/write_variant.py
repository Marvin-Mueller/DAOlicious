"""write_variant.py -- Write an adapted variant of one stored recipe (ADR 0034).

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
import sqlite3
from collections.abc import Callable, Sequence
from datetime import UTC, datetime
from typing import Any

from daolicious_ingest import departments, techniques, variant_store
from daolicious_ingest.llm_role import RoleClassifier, default_role_classifier
from daolicious_ingest.llm_variant import (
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
from daolicious_ingest.variant_base import (
    OWN_BASE,
    base_source,
    own_exists,
    read_base,
)
from daolicious_ingest.variant_base import (
    TIME_KEYS as _TIME_KEYS,
)
from daolicious_ingest.write_db import connect, create_schema

_log = get_logger(__name__)

BASE_ORIGINAL = variant_store.ORIGINAL_BASE


ScoreFn = Callable[[dict[str, Any]], dict[str, Any]]
ScoreMany = Callable[[list[dict[str, Any]]], list[dict[str, Any]]]

_KEY_SEPARATORS = ("|", "=")


def swaps_key(swaps: Sequence[Swap]) -> str:
    """What a variant resolves, as stored in ``recipe_variants.concerns``: ``line=substitute``
    per swap, by line, joined with ``|`` (``1=Hafersahne|4=Reismehl``).

    Keyed by the swaps rather than by trait names (ADR 0034 addendum): two parties that need
    the same substitutes share one variant, and the runtime finds it from the substitutes it
    already picked (``StoredVariant.SwapKey`` in C#, same format).
    """
    return "|".join(f"{s.line}={s.substitute}" for s in sorted(swaps, key=lambda s: s.line))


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
    return build_recipe_dict(
        str(row["source_url"]), str(row["id"]), raw, classifier, kept, title_names_foods=False
    )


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
    departments.annotate(enriched, split=False)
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

    *title* and *servings* are an own version's (None = the base's). An own version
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

    *base* ``own:<household>`` writes on top of that household's own version: the
    swaps name its lines, and ``missing`` means it keeps none (any more).
    Never raises for LLM problems: without a writer or with an answer that does not fit the
    recipe nothing is stored and the app keeps its derived view.
    """
    if not picks:
        raise ValueError("A variant needs at least one swap.")
    if base != BASE_ORIGINAL and not OWN_BASE.fullmatch(base):
        raise ValueError(f"Unknown variant base {base!r}.")
    conn = connect(db_path)
    try:
        create_schema(conn)
        row = read_base(conn, recipe_id, base)
        # No write lock while the LLM writes: the app may change or delete our version meanwhile.
        conn.commit()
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
        if conn.in_transaction:
            conn.commit()
        # Our version may have gone while the LLM wrote: check again under the write lock.
        conn.execute("BEGIN IMMEDIATE")
        if variant_store.is_own_base(base) and not own_exists(conn, recipe_id, base):
            conn.rollback()
            return "missing"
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
