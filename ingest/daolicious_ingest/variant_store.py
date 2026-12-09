"""variant_store.py -- The ``recipe_variants`` table: schema, migration and housekeeping.

Written variants (ADR 0034 with addendum, wish 15c, write_variant.py) and a household's own
version of a recipe (wish 43b, docs/features/our-version.md) share this table. Split out of
write_db.py so the table's rules live in one place.
"""

from __future__ import annotations

import contextlib
import sqlite3
from typing import Any

from daolicious_ingest.llm_translate import RecipeSource

ORIGINAL_BASE = "original"
"""Base of variants written on top of the recipe's own text."""

OWN_PREFIX = "own:"
"""Base prefix of a household's own version: ``own:<household id>`` (docs/features/our-version.md)."""

OWN_CONCERNS = ""
"""Swaps key of an own version row itself: the base text, nothing resolved."""


def own_base(household: str) -> str:
    """The ``base`` value of a household's own version and of adapted variants on top of it."""
    return f"{OWN_PREFIX}{household}"


def is_own_base(base: str) -> bool:
    return base.startswith(OWN_PREFIX)


def create(conn: sqlite3.Connection) -> None:
    """Create the table and add columns newer than an existing file."""
    # One row per recipe, base (``original``, or ``own:<household>`` for a household's own
    # version, wish 43b) and the swaps it resolves, stored in ``concerns`` as
    # ``line=substitute`` by line, joined with ``|`` (empty for the own version itself).
    # Lines (each with ``replaces``) and flags in the same format as ``recipes``; changes_json
    # lists every change with its reason; source_hash is the hash of the base text it was
    # written from (for an own version: the original's text it was made from).
    conn.execute("""
        CREATE TABLE IF NOT EXISTS recipe_variants (
            recipe_id           TEXT NOT NULL,
            base                TEXT NOT NULL,
            concerns            TEXT NOT NULL,
            ingredients_json    TEXT NOT NULL,
            instructions_json   TEXT NOT NULL,
            flags_json          TEXT NOT NULL,
            changes_json        TEXT NOT NULL,
            verdict             INTEGER NOT NULL,
            prep_time_minutes   INTEGER,
            cook_time_minutes   INTEGER,
            rest_time_minutes   INTEGER,
            total_time_minutes  INTEGER,
            flags_version       INTEGER,
            rules_stamp         TEXT,
            source_hash         TEXT NOT NULL,
            written_at          TEXT NOT NULL,
            techniques_json     TEXT,
            title               TEXT,
            nutrition_json      TEXT,
            servings            INTEGER,
            PRIMARY KEY (recipe_id, base, concerns)
        )
    """)
    columns = {row[1] for row in conn.execute("PRAGMA table_info(recipe_variants)").fetchall()}
    # techniques_json: techniques of the variant's own steps (docs/features/techniques.md).
    # title, nutrition_json, servings: an own version's title, values and yield (wish 43b);
    # NULL = the base's. All NULL on older rows.
    for name, kind in (
        ("techniques_json", "TEXT"),
        ("title", "TEXT"),
        ("nutrition_json", "TEXT"),
        ("servings", "INTEGER"),
    ):
        if name not in columns:
            # Fixed names from the tuple above, never input; ALTER takes no parameters.
            conn.execute(f"ALTER TABLE recipe_variants ADD COLUMN {name} {kind}")


def source_hash(enriched_recipe: dict[str, Any]) -> str:
    """Hash of a recipe's text (title, raw lines, steps), as variants store it."""
    return RecipeSource(
        str(enriched_recipe["title"]),
        tuple(
            str(item.get("raw", "")).strip()
            for item in enriched_recipe.get("ingredients", [])
            if isinstance(item, dict)
        ),
        tuple(str(step) for step in enriched_recipe.get("instructions", [])),
    ).source_hash()


def drop_stale(conn: sqlite3.Connection, enriched_recipe: dict[str, Any]) -> None:
    """A recipe written with other text (edit, re-import) loses its written variants.

    Their lines and swap keys point at the old text (ADR 0034 addendum); the app falls back
    to the derived view until one is written again. Re-rating keeps the text and the variants.
    A household's own version (``own:*``) and the adapted variants on top of it are kept:
    they are household work and point at the own text, not the original's (wish 43b); the
    app says "changed since" by comparing the own row's source_hash with the recipe's.
    """
    # A table not created yet (schema older than version 4) has nothing to drop.
    with contextlib.suppress(sqlite3.OperationalError):
        conn.execute(
            "DELETE FROM recipe_variants WHERE recipe_id = ? AND source_hash <> ? "
            "AND base NOT LIKE 'own:%'",
            (enriched_recipe["id"], source_hash(enriched_recipe)),
        )


def delete_own(conn: sqlite3.Connection, recipe_id: str, household: str) -> int:
    """Remove a household's own version and the adapted variants on top of it."""
    cursor = conn.execute(
        "DELETE FROM recipe_variants WHERE recipe_id = ? AND base = ?",
        (recipe_id, own_base(household)),
    )
    return cursor.rowcount
