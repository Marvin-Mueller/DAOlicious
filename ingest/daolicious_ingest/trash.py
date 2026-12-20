"""trash.py -- Recipes the households deleted (soft delete, ADR 0013, ADR 0036).

The web app marks a deleted recipe with ``deletedAt`` in the household's
``recipe-extras.json`` and purges it after a few days. Until then the row stays in
``recipes.db``; "refresh all" must skip it, so it does not fetch or rate recipes
nobody wants (and spend LLM calls on them).

With several households (ADR 0036, decision 5) a recipe is only "nobody wants it"
when every household that has it (``recipe_households``) marked it deleted.
Household one lives in the folder of the DB, every other one in
``households/<id>/`` next to it. A recipe without memberships is household one's.
"""

from __future__ import annotations

import json
import sqlite3
from pathlib import Path

from daolicious_ingest.write_db import BUSY_TIMEOUT_S, HOME_HOUSEHOLD

EXTRAS_FILE_NAME = "recipe-extras.json"
HOUSEHOLDS_FOLDER = "households"


def deleted_recipe_ids(db_path: str) -> set[str]:
    """IDs that every household having them marked as deleted.

    A missing or unreadable extras file means that household deleted nothing. A recipe
    without any membership is household one's (as in the app).
    """
    root = Path(db_path).parent
    deleted_home = _deleted_in(root / EXTRAS_FILE_NAME)
    owners = _memberships(db_path)
    if not any(h != HOME_HOUSEHOLD for hs in owners.values() for h in hs):
        return deleted_home
    deleted_by: dict[str, set[str]] = {HOME_HOUSEHOLD: deleted_home}
    for households in owners.values():
        for household in households - deleted_by.keys():
            deleted_by[household] = _deleted_in(
                root / HOUSEHOLDS_FOLDER / household / EXTRAS_FILE_NAME
            )
    candidates = set().union(*deleted_by.values())
    return {
        rid
        for rid in candidates
        if all(rid in deleted_by[h] for h in owners.get(rid) or {HOME_HOUSEHOLD})
    }


def deleted_by(db_path: str, household: str) -> set[str]:
    """IDs *household* has in its trash (whatever other households did with them)."""
    root = Path(db_path).parent
    if household == HOME_HOUSEHOLD:
        return _deleted_in(root / EXTRAS_FILE_NAME)
    return _deleted_in(root / HOUSEHOLDS_FOLDER / household / EXTRAS_FILE_NAME)


def _deleted_in(path: Path) -> set[str]:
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


def _memberships(db_path: str) -> dict[str, set[str]]:
    """Recipe id -> households that have it; empty for a DB from before memberships."""
    if not Path(db_path).exists():
        return {}
    conn = sqlite3.connect(db_path, timeout=BUSY_TIMEOUT_S)
    try:
        (exists,) = conn.execute(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'recipe_households'"
        ).fetchone()
        rows = (
            conn.execute("SELECT recipe_id, household_id FROM recipe_households").fetchall()
            if exists
            else []
        )
    finally:
        conn.close()
    result: dict[str, set[str]] = {}
    for recipe_id, household in rows:
        result.setdefault(str(recipe_id), set()).add(str(household))
    return result
