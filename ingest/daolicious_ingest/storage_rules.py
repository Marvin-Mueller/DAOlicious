"""storage_rules.py -- How long an opened food keeps in the fridge (docs/features/pantry.md point
5, wish 20d), and how long a cooked dish keeps its quality in the freezer
(docs/features/meal-prep.md point 4).

Knowledge, not runtime logic: the hand-kept ``storage_rules.json`` (one row per food group,
each with a named source) is exported into ``recipes.db`` as the tables ``storage_rules`` and
``freezer_rules`` by every ingest run (``write_db.create_schema``), like the other knowledge the
app needs. The app only compares a pantry item's opened date with ``opened_days`` (a frozen
dish's frozen date with ``frozen_months``) and shows a quiet hint;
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


def _load(part: str, number: str, kind: str) -> tuple[dict[str, Any], ...]:
    """The rules of one part of the file in file order, each with its source resolved. Only the
    last rule of ``freezer`` may name no words (it then holds for every other dish)."""
    data = json.loads(_FILE.read_text(encoding="utf-8"))
    sources: dict[str, dict[str, str]] = data["sources"]
    entries = data.get(part, [])
    rules: list[dict[str, Any]] = []
    seen: set[str] = set()
    for i, rule in enumerate(entries):
        rule_id = rule["id"]
        source = sources.get(rule["source"])
        if source is None:
            raise ValueError(f"{kind} rule {rule_id!r} names an unknown source {rule['source']!r}")
        if rule_id in seen:
            raise ValueError(f"{kind} rule {rule_id!r} is listed twice")
        value = rule[number]
        if not isinstance(value, int) or value <= 0:
            raise ValueError(f"{kind} rule {rule_id!r} needs {number} > 0")
        if not rule["words"] and (part != "freezer" or i != len(entries) - 1):
            raise ValueError(f"{kind} rule {rule_id!r} names no words")
        seen.add(rule_id)
        rules.append(
            {
                "id": rule_id,
                "words": [w.lower() for w in rule["words"]],
                "unless": [w.lower() for w in rule.get("unless", [])],
                number: value,
                "source": source["title"],
                "source_url": source["url"],
            }
        )
    return tuple(rules)


@cache
def load() -> tuple[dict[str, Any], ...]:
    """The opened rules in file order, each with its source's title and URL resolved."""
    return _load("rules", "opened_days", "storage")


@cache
def load_freezer() -> tuple[dict[str, Any], ...]:
    """The freezer rules in file order; the last may name no words (every other dish)."""
    return _load("freezer", "frozen_months", "freezer")


def _write(
    conn: sqlite3.Connection, table: str, number: str, rules: tuple[dict[str, Any], ...]
) -> None:
    """Creates ``table`` if needed and replaces its rows (table and column are constants)."""
    conn.execute(f"""
        CREATE TABLE IF NOT EXISTS {table} (
            id            TEXT PRIMARY KEY,
            position      INTEGER NOT NULL,
            words_json    TEXT NOT NULL,
            unless_json   TEXT NOT NULL,
            {number} INTEGER NOT NULL,
            source        TEXT NOT NULL,
            source_url    TEXT NOT NULL
        )
    """)
    conn.execute(f"DELETE FROM {table}")
    conn.executemany(
        f"INSERT INTO {table} (id, position, words_json, unless_json, {number}, source, "
        "source_url) VALUES (?, ?, ?, ?, ?, ?, ?)",
        [
            (
                r["id"],
                i,
                json.dumps(r["words"], ensure_ascii=False),
                json.dumps(r["unless"], ensure_ascii=False),
                r[number],
                r["source"],
                r["source_url"],
            )
            for i, r in enumerate(rules)
        ],
    )


def write(conn: sqlite3.Connection) -> None:
    """Creates ``storage_rules`` and ``freezer_rules`` if needed and replaces their rows with
    the current file."""
    _write(conn, "storage_rules", "opened_days", load())
    _write(conn, "freezer_rules", "frozen_months", load_freezer())
