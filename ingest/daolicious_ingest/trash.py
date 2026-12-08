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

EXTRAS_FILE_NAME = "recipe-extras.json"
HOME_HOUSEHOLD = "home"
HOUSEHOLDS_FOLDER = "households"


def deleted_recipe_ids(db_path: str) -> set[str]:
    """IDs that every household having them marked as deleted.

    A missing or unreadable extras file means that household deleted nothing.
    """
    root = Path(db_path).parent
    deleted_home = _deleted_in(root / EXTRAS_FILE_NAME)
    others = _other_memberships(db_path)
    if not others:
        return deleted_home
    deleted_by: dict[str, set[str]] = {}
    for recipe_id, households in others.items():
        for household in households:
            if household not in deleted_by:
                deleted_by[household] = _deleted_in(
                    root / HOUSEHOLDS_FOLDER / household / EXTRAS_FILE_NAME
                )
    candidates = deleted_home | {
        rid for rid, hs in others.items() if all(rid in deleted_by[h] for h in hs)
    }
    return {
        rid
        for rid in candidates
        if all(rid in deleted_by[h] for h in others.get(rid, ()))
        and (rid in deleted_home or not _home_has(db_path, rid))
    }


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


def _query(db_path: str, sql: str, params: tuple[str, ...] = ()) -> list[tuple[str, ...]]:
    """Rows of *sql*, or none when the DB or the membership table does not exist yet."""
    if not Path(db_path).exists():
        return []
    conn = sqlite3.connect(db_path)
    try:
        return conn.execute(sql, params).fetchall()
    except sqlite3.OperationalError:  # DB from before memberships (schema 5)
        return []
    finally:
        conn.close()


def _other_memberships(db_path: str) -> dict[str, set[str]]:
    """Recipe id -> households other than household one that have it."""
    result: dict[str, set[str]] = {}
    for recipe_id, household in _query(
        db_path,
        "SELECT recipe_id, household_id FROM recipe_households WHERE household_id <> ?",
        (HOME_HOUSEHOLD,),
    ):
        result.setdefault(str(recipe_id), set()).add(str(household))
    return result


def _home_has(db_path: str, recipe_id: str) -> bool:
    """Household one has the recipe: a membership of its own, or none at all."""
    rows = _query(
        db_path,
        "SELECT household_id FROM recipe_households WHERE recipe_id = ?",
        (recipe_id,),
    )
    return not rows or any(h == HOME_HOUSEHOLD for (h,) in rows)
