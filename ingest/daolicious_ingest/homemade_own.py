"""homemade_own.py -- Own versions rated with the household's homemade links (ADR 0073, point 1).

A household's own version of a recipe (``own:<household>`` in ``recipe_variants``) belongs to one
household, so it needs no overlay row: ``homemade.py`` rates it in place with the links, and
``ingest_meta`` remembers with which, so an unlink rates it as bought again.
"""

from __future__ import annotations

import hashlib
import json
import sqlite3
from typing import Any

from daolicious_ingest import variant_store
from daolicious_ingest.homemade_links import Due, Household, carried_by, stamp_of

_OWN_KEY = "homemade_own:"
"""``ingest_meta`` key prefix: household and recipe id of an own version rated with links."""


def _digest(text: str) -> str:
    return hashlib.sha256(text.encode("utf-8")).hexdigest()


def due(home: Household) -> list[Due]:
    """Own versions to rate: links changed, or saved or re-rated since without them.

    The record in ``ingest_meta`` is "<links stamp>:<digest of the flags written with it>". When
    the stored flags are no longer those, something else rated the row, always as bought.
    """
    prefix = f"{_OWN_KEY}{home.household}:"
    recorded = {
        str(key).removeprefix(prefix): str(value)
        for key, value in home.conn.execute(
            "SELECT key, value FROM ingest_meta WHERE substr(key, 1, ?) = ?", (len(prefix), prefix)
        ).fetchall()
    }
    found: list[Due] = []
    for recipe_id in sorted(home.own_ids | recorded.keys()):
        row = home.own(recipe_id)
        carried = carried_by(home, row) if row is not None else []
        record = recorded.get(recipe_id)
        if row is None or not carried:
            if row is not None and record and record.endswith(_digest(row["flags_json"])):
                found.append((row, [], ""))
            elif record:
                _forget(home, recipe_id)
            continue
        stamp = stamp_of({**row, "flags_json": None}, carried)
        if record != f"{stamp}:{_digest(row['flags_json'])}":
            found.append((row, carried, stamp))
    return found


def households(conn: sqlite3.Connection) -> set[str]:
    """Households with an own version rated with links, also when the last link is gone since."""
    keys = conn.execute(
        "SELECT key FROM ingest_meta WHERE substr(key, 1, ?) = ?", (len(_OWN_KEY), _OWN_KEY)
    ).fetchall()
    return {str(key).removeprefix(_OWN_KEY).split(":", 1)[0] for (key,) in keys}


def _forget(home: Household, recipe_id: str) -> None:
    home.conn.execute(
        "DELETE FROM ingest_meta WHERE key = ?", (f"{_OWN_KEY}{home.household}:{recipe_id}",)
    )


def store(home: Household, row: dict[str, Any], stamp: str, enriched: dict[str, Any]) -> None:
    flags = json.dumps(enriched.get("flags", []), ensure_ascii=False)
    home.conn.execute(
        "UPDATE recipe_variants SET flags_json = ?, flags_version = ?, verdict = ?"
        " WHERE recipe_id = ? AND base = ? AND concerns = ?",
        (
            flags,
            enriched.get("flags_version"),
            int(enriched.get("verdict", 0)),
            row["id"],
            variant_store.own_base(home.household),
            variant_store.OWN_CONCERNS,
        ),
    )
    if not stamp:
        _forget(home, row["id"])
        return
    home.conn.execute(
        "INSERT OR REPLACE INTO ingest_meta (key, value) VALUES (?, ?)",
        (f"{_OWN_KEY}{home.household}:{row['id']}", f"{stamp}:{_digest(flags)}"),
    )
