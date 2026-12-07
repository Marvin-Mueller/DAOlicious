"""trash.py -- Recipes the household deleted (soft delete, ADR 0013).

The web app marks a deleted recipe with ``deletedAt`` in ``recipe-extras.json``
next to the database and purges it after a few days. Until then the row stays in
``recipes.db``; "refresh all" must skip it, so it does not fetch or rate recipes
nobody wants (and spend LLM calls on them).
"""

from __future__ import annotations

import json
from pathlib import Path

EXTRAS_FILE_NAME = "recipe-extras.json"


def deleted_recipe_ids(db_path: str) -> set[str]:
    """IDs marked as deleted in ``recipe-extras.json`` next to *db_path*.

    A missing or unreadable file means nothing is deleted.
    """
    path = Path(db_path).parent / EXTRAS_FILE_NAME
    try:
        entries = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return set()
    if not isinstance(entries, list):
        return set()
    return {
        str(entry["recipeId"])
        for entry in entries
        if isinstance(entry, dict) and entry.get("recipeId") and entry.get("deletedAt")
    }
