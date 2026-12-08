"""storage_rules.py -- How long an opened food keeps in the fridge (docs/features/pantry.md point
5, wish 20d).

Knowledge, not runtime logic: the hand-kept ``storage_rules.json`` (one row per food group,
each with a named source) is exported into ``recipes.db`` as the table ``storage_rules`` by
every ingest run (``write_db.create_schema``), like the other knowledge the app needs. The
app only compares a pantry item's opened date with ``opened_days`` and shows a quiet hint;
it never reads this file.

No rule without a source: ``load`` refuses a rule whose source is not listed, so a value can
always be traced back (shown in the app next to the hint).
"""

from __future__ import annotations

import json
import sqlite3
from functools import cache
from pathlib import Path
from typing import Any

_FILE = Path(__file__).with_name("storage_rules.json")


@cache
def load() -> tuple[dict[str, Any], ...]:
    """The rules in file order, each with its source's title and URL resolved."""
    data = json.loads(_FILE.read_text(encoding="utf-8"))
    sources: dict[str, dict[str, str]] = data["sources"]
    rules: list[dict[str, Any]] = []
    seen: set[str] = set()
    for rule in data["rules"]:
        rule_id = rule["id"]
        source = sources.get(rule["source"])
        if source is None:
            raise ValueError(f"storage rule {rule_id!r} names an unknown source {rule['source']!r}")
        if rule_id in seen:
            raise ValueError(f"storage rule {rule_id!r} is listed twice")
        days = rule["opened_days"]
        if not isinstance(days, int) or days <= 0:
            raise ValueError(f"storage rule {rule_id!r} needs opened_days > 0")
        if not rule["words"]:
            raise ValueError(f"storage rule {rule_id!r} names no words")
        seen.add(rule_id)
        rules.append(
            {
                "id": rule_id,
                "words": [w.lower() for w in rule["words"]],
                "unless": [w.lower() for w in rule.get("unless", [])],
                "opened_days": days,
                "source": source["title"],
                "source_url": source["url"],
            }
        )
    return tuple(rules)


def write(conn: sqlite3.Connection) -> None:
    """Creates ``storage_rules`` if needed and replaces its rows with the current file."""
    conn.execute("""
        CREATE TABLE IF NOT EXISTS storage_rules (
            id            TEXT PRIMARY KEY,
            position      INTEGER NOT NULL,
            words_json    TEXT NOT NULL,
            unless_json   TEXT NOT NULL,
            opened_days   INTEGER NOT NULL,
            source        TEXT NOT NULL,
            source_url    TEXT NOT NULL
        )
    """)
    conn.execute("DELETE FROM storage_rules")
    conn.executemany(
        "INSERT INTO storage_rules (id, position, words_json, unless_json, opened_days, source, "
        "source_url) VALUES (?, ?, ?, ?, ?, ?, ?)",
        [
            (
                r["id"],
                i,
                json.dumps(r["words"], ensure_ascii=False),
                json.dumps(r["unless"], ensure_ascii=False),
                r["opened_days"],
                r["source"],
                r["source_url"],
            )
            for i, r in enumerate(load())
        ],
    )
