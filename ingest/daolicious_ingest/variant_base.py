"""variant_base.py -- The text a written variant stands on (ADR 0034, wish 15c and 43b).

The recipe row itself (base ``original``) or a household's own version laid over it (base
``own:<household>``, docs/features/our-version.md point 8). Split out of write_variant.py.
"""

from __future__ import annotations

import json
import re
import sqlite3
from typing import Any

from daolicious_ingest import variant_store
from daolicious_ingest.llm_translate import RecipeSource

TIME_KEYS: tuple[str, ...] = (
    "prep_time_minutes",
    "cook_time_minutes",
    "rest_time_minutes",
    "total_time_minutes",
)

#: Columns an own version leaves to the recipe row when it stores none.
_FALLBACK_KEYS = frozenset({"title", "servings"})

#: An own version's base as the app passes it: ``own:`` and a household id.
OWN_BASE = re.compile(re.escape(variant_store.OWN_PREFIX) + r"[A-Za-z0-9_-]+")


def read_base(
    conn: sqlite3.Connection, recipe_id: str, base: str = variant_store.ORIGINAL_BASE
) -> dict[str, Any] | None:
    """The stored text a variant is written from, or None when it does not exist.

    *base* ``original`` is the recipe row; ``own:<household>`` is that household's own version
    (wish 43b) laid over the recipe row: its lines, steps and times as stored (an empty time
    stays empty), and its title and servings where it has them. None when the household keeps
    no own version of the recipe.
    """
    conn.row_factory = sqlite3.Row
    try:
        row = conn.execute(
            "SELECT id, title, source_url, ingredients_json, instructions_json, servings, "
            + ", ".join(TIME_KEYS)
            + " FROM recipes WHERE id = ?",
            (recipe_id,),
        ).fetchone()
        own = (
            conn.execute(
                "SELECT title, servings, ingredients_json, instructions_json, "
                + ", ".join(TIME_KEYS)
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
    # Lines, steps and times as our version stores them, NULL included (OwnVersions.Apply shows
    # them so); only title and servings fall back to the recipe row.
    overrides = {
        key: own[key]
        for key in own.keys()  # noqa: SIM118
        if own[key] is not None or key not in _FALLBACK_KEYS
    }
    return {**dict(row), **overrides}


def own_exists(conn: sqlite3.Connection, recipe_id: str, base: str) -> bool:
    """Whether the household still keeps the own version *base* of the recipe."""
    return (
        conn.execute(
            "SELECT 1 FROM recipe_variants WHERE recipe_id = ? AND base = ? AND concerns = ?",
            (recipe_id, base, variant_store.OWN_CONCERNS),
        ).fetchone()
        is not None
    )


def base_source(row: dict[str, Any]) -> RecipeSource:
    """The base text: title, raw ingredient lines and steps (hash shared with translations)."""
    lines = tuple(
        str(item.get("raw", "")).strip()
        for item in json.loads(row["ingredients_json"] or "[]")
        if isinstance(item, dict)
    )
    steps = tuple(str(s) for s in json.loads(row["instructions_json"] or "[]"))
    return RecipeSource(str(row["title"]), lines, steps)
