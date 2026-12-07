"""The recipes.db contract (data/recipes-db-contract.json) seen from the writer.

The C# reader checks the same file (RecipeDbContractTests), so a column added on one
side only fails one of the two suites. No network, temporary files only.
"""

from __future__ import annotations

import json
import sqlite3
from pathlib import Path
from typing import Any

import pytest

from daolicious_ingest.write_db import SCHEMA_VERSION, create_schema

CONTRACT_PATH = Path(__file__).resolve().parents[2] / "data" / "recipes-db-contract.json"


def _contract() -> dict[str, Any]:
    return json.loads(CONTRACT_PATH.read_text(encoding="utf-8"))


def _columns(conn: sqlite3.Connection, table: str) -> list[tuple[str, str]]:
    # table is a fixed name from the contract file, never input.
    return [(row[1], row[2].upper()) for row in conn.execute(f"PRAGMA table_info({table})")]


def _expected(table: str) -> list[tuple[str, str]]:
    return [(c["name"], c["type"]) for c in _contract()["tables"][table]]


@pytest.fixture
def conn(tmp_path):
    connection = sqlite3.connect(str(tmp_path / "recipes.db"))
    yield connection
    connection.close()


def test_schema_version_matches_the_contract():
    assert _contract()["schemaVersion"] == SCHEMA_VERSION


@pytest.mark.parametrize("table", ["recipes", "recipe_translations", "ingest_meta"])
def test_fresh_db_has_exactly_the_contract_columns(conn, table):
    create_schema(conn)
    assert _columns(conn, table) == _expected(table)


def test_contract_lists_every_table_the_ingest_creates(conn):
    create_schema(conn)
    tables = {row[0] for row in conn.execute("SELECT name FROM sqlite_master WHERE type = 'table'")}
    assert tables == set(_contract()["tables"])


def test_fresh_db_is_stamped_with_the_schema_version(conn):
    create_schema(conn)
    assert conn.execute("PRAGMA user_version").fetchone()[0] == SCHEMA_VERSION


def test_oldest_table_is_migrated_to_the_contract_and_stamped(conn):
    # The first schema (iteration 1): no times, image, flags version, origin, tags, stamp, servings.
    conn.execute("""
        CREATE TABLE recipes (
            id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL,
            verdict INTEGER NOT NULL, has_unfixable_core INTEGER NOT NULL,
            ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL, ingested_at TEXT NOT NULL
        )
    """)
    conn.execute(
        "INSERT INTO recipes VALUES ('a', 'Gratin', 'manual', 1, 0, '[]', '[]', '2026-01-01')"
    )
    assert conn.execute("PRAGMA user_version").fetchone()[0] == 0

    create_schema(conn)

    assert sorted(_columns(conn, "recipes")) == sorted(_expected("recipes"))
    assert conn.execute("PRAGMA user_version").fetchone()[0] == SCHEMA_VERSION
    assert conn.execute("SELECT title FROM recipes WHERE id = 'a'").fetchone()[0] == "Gratin"


def test_a_newer_stamp_is_never_lowered(conn):
    conn.execute(f"PRAGMA user_version = {SCHEMA_VERSION + 1}")
    create_schema(conn)
    assert conn.execute("PRAGMA user_version").fetchone()[0] == SCHEMA_VERSION + 1
