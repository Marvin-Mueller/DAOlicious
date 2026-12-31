"""discover_store.py -- The ``discoveries`` table: rated finds nobody has imported (ADR 0094)."""

from __future__ import annotations

import json
import sqlite3
from collections.abc import Sequence
from typing import Any


def create(conn: sqlite3.Connection) -> None:
    """Create the table (schema 20). No recipe text: lines are canonical names and roles only."""
    conn.execute("""
        CREATE TABLE IF NOT EXISTS discoveries (
            id                  TEXT PRIMARY KEY,
            source_url          TEXT NOT NULL,
            portal              TEXT NOT NULL,
            title               TEXT NOT NULL,
            total_time_minutes  INTEGER,
            lines_json          TEXT NOT NULL DEFAULT '[]',
            flags_json          TEXT NOT NULL DEFAULT '[]',
            flags_version       INTEGER,
            found_on            TEXT NOT NULL
        )
    """)


def store(conn: sqlite3.Connection, portal: str, rated: dict[str, Any], day: str) -> None:
    """Keep one rated page as a find of *day*."""
    lines = [
        {"canonical_name": line.get("canonical_name"), "role": line.get("role")}
        for line in rated.get("ingredients", [])
    ]
    conn.execute(
        "INSERT OR REPLACE INTO discoveries (id, source_url, portal, title, total_time_minutes,"
        " lines_json, flags_json, flags_version, found_on) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)",
        (
            rated["id"],
            rated["source_url"],
            portal,
            rated["title"],
            rated.get("total_time_minutes"),
            json.dumps(lines, ensure_ascii=False),
            json.dumps(rated.get("flags", []), ensure_ascii=False),
            rated.get("flags_version"),
            day,
        ),
    )


def drop_until(conn: sqlite3.Connection, day: str) -> None:
    """Forget the finds of *day* and before."""
    conn.execute("DELETE FROM discoveries WHERE found_on <= ?", (day,))


def keep_portals(conn: sqlite3.Connection, names: Sequence[str]) -> None:
    """Forget the finds of every portal that is not among *names*."""
    marks = ", ".join("?" for _ in names)
    conn.execute(f"DELETE FROM discoveries WHERE portal NOT IN ({marks})", tuple(names))
