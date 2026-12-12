"""row_backfill.py -- Category keys and the values older recipe rows get filled in (write_db).

Split from write_db.py: ``create_schema`` calls the backfills once per open, ``upsert_recipe``
the category suggestion.
"""

from __future__ import annotations

import json
import sqlite3
from typing import Any

from daolicious_ingest import variant_store
from daolicious_ingest.categorize import suggest_tags


def tags_of(enriched_recipe: dict[str, Any]) -> list[str]:
    """Category keys: given by the pipeline, else suggested from title and ingredients."""
    given = enriched_recipe.get("tags")
    if isinstance(given, list):
        return [str(t) for t in given]
    names = [
        str(i.get("canonical_name") or i.get("raw") or "")
        for i in enriched_recipe.get("ingredients", [])
        if isinstance(i, dict)
    ]
    return suggest_tags(
        str(enriched_recipe.get("title", "")),
        names,
        [str(c) for c in enriched_recipe.get("source_categories", []) or []],
    )


def backfill_source_hash(conn: sqlite3.Connection) -> None:
    """Older rows get the hash of their stored text: "changed since" works without a re-import."""
    rows = conn.execute(
        "SELECT id, title, ingredients_json, instructions_json FROM recipes "
        "WHERE source_hash IS NULL"
    ).fetchall()
    for recipe_id, title, ingredients_json, instructions_json in rows:
        try:
            recipe = {
                "title": title or "",
                "ingredients": json.loads(ingredients_json or "[]"),
                "instructions": json.loads(instructions_json or "[]"),
            }
        except json.JSONDecodeError:
            # Unreadable text: no hash, the app then never says "changed since" for it.
            continue
        conn.execute(
            "UPDATE recipes SET source_hash = ? WHERE id = ?",
            (variant_store.source_hash(recipe), recipe_id),
        )


def backfill_tags(conn: sqlite3.Connection) -> None:
    """Older rows get suggested tags and their first ingest time, without re-evaluation."""
    conn.execute(
        "UPDATE recipes SET first_ingested_at = ingested_at WHERE first_ingested_at IS NULL"
    )
    rows = conn.execute(
        "SELECT id, title, ingredients_json FROM recipes WHERE tags_json IS NULL"
    ).fetchall()
    for recipe_id, title, ingredients_json in rows:
        try:
            ingredients = json.loads(ingredients_json or "[]")
        except json.JSONDecodeError:
            ingredients = []
        recipe = {"title": title or "", "ingredients": ingredients}
        conn.execute(
            "UPDATE recipes SET tags_json = ? WHERE id = ?",
            (json.dumps(tags_of(recipe), ensure_ascii=False), recipe_id),
        )
