"""Imports into a shared recipe DB with several households (ADR 0036 decision 5, wish 17b).

The recipe row is stored once; ``recipe_households`` says who has it (``write_db``). These
helpers keep one household's import from rewriting a row another household has too.
"""

from __future__ import annotations

import sqlite3
from pathlib import Path
from typing import Any

from daolicious_ingest.write_db import add_membership, connect, create_schema

_VERDICT_NAMES = ("Green", "Yellow", "Red")


class SharedRecipeError(ValueError):
    """The row belongs to other households too; writing it would change their recipe."""


def members(conn: sqlite3.Connection, recipe_id: str) -> set[str]:
    """The households with a membership for *recipe_id*."""
    rows = conn.execute(
        "SELECT household_id FROM recipe_households WHERE recipe_id = ?", (recipe_id,)
    ).fetchall()
    return {str(h) for (h,) in rows}


def set_members(
    conn: sqlite3.Connection, recipe_id: str, households: set[str], added_at: str
) -> None:
    """*recipe_id* belongs to exactly *households* (a refresh that moved a recipe to a new id)."""
    conn.execute("DELETE FROM recipe_households WHERE recipe_id = ?", (recipe_id,))
    for household in sorted(households):
        add_membership(conn, recipe_id, household, added_at)


def join_existing(
    db_path: str, recipe_id: str, household: str, added_at: str
) -> dict[str, Any] | None:
    """Add *household* to a stored recipe instead of importing it again.

    ADR 0036 decision 5: a recipe already in the DB from the same source is not ingested
    again. Applies when the row exists and anyone but *household* alone has it (another
    household joining, or a shared row); returns the stored recipe then. None when the row
    is new or only *household* has it: the import runs as before (re-import refreshes it).
    """
    if not Path(db_path).exists():
        return None
    conn = connect(db_path)
    try:
        create_schema(conn)
        row = conn.execute(
            "SELECT id, title, source_url, verdict, has_unfixable_core, image_path"
            " FROM recipes WHERE id = ?",
            (recipe_id,),
        ).fetchone()
        if row is None or members(conn, recipe_id) == {household}:
            conn.commit()
            return None
        add_membership(conn, recipe_id, household, added_at)
        conn.commit()
    finally:
        conn.close()
    rid, title, source_url, verdict, unfixable, image_path = row
    return {
        "id": rid,
        "title": title,
        "source_url": source_url,
        "verdict": verdict,
        "verdict_name": _VERDICT_NAMES[verdict] if 0 <= verdict < len(_VERDICT_NAMES) else "",
        "has_unfixable_core": bool(unfixable),
        "image_path": image_path,
    }


def refuse_shared(conn: sqlite3.Connection, recipe_id: str, household: str) -> None:
    """Raise when another household also has *recipe_id* (editing it would change theirs).

    Writing a copy per household is an open point for wish 17c (ADR 0036 amendment).
    """
    others = members(conn, recipe_id) - {household}
    if others:
        raise SharedRecipeError(
            f"Recipe {recipe_id} is shared with another household; editing it is not possible yet."
        )
