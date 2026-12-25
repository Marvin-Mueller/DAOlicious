"""The recipes.db contract (data/recipes-db-contract.json) seen from the writer.

The C# reader checks the same file (RecipeDbContractTests), so a column added on one
side only fails one of the two suites. No network, temporary files only.
"""

from __future__ import annotations

import hashlib
import json
import sqlite3
from pathlib import Path
from typing import Any

import pytest

from daolicious_ingest.write_db import SCHEMA_VERSION, create_schema

CONTRACT_PATH = Path(__file__).resolve().parents[2] / "data" / "recipes-db-contract.json"

# Fingerprints of the tables of every released schema version, frozen here on purpose: a
# changed table list then fails unless it comes with a new schemaVersion (and a new entry
# here and in the contract). Never edit a released line.
RELEASED_FINGERPRINTS = {
    1: "4692f44f7873d8edd51b27f4720bf285f2dc475bc1cada486872a1c49dade019",
    2: "a03d6cf9c5f6e0be4d6ec3aaada86a3d69c5e9553e6b28fe1d22cfd119f78efc",
    3: "e575a71069491805445906ce82a188870faba3df9dd788ddf490c0a004ef3567",
    4: "8159f023fc0ba22104b06ff6e816375469abd60806fa5dc13af2e53054d0845b",
    5: "a2e2567cd3f83da24cc579e5b7d8282c553ccc9be9ef89a7b95643d6ee32f9ac",
    6: "29eac2baee92d4fa8ffbde842646cbf962fdffcfc38b2c413e28251051299c48",
    7: "aa239d773dd7fe3227b34f48304d2184298152e68ce7c4364d6cf5b0920ac294",
    8: "c786bfeeb3ab66e281159ee903c65c5f33ef435feecbe5ec9bd1808a96feb857",
    9: "fcd7ddd2e4e3cf343744f97e2549d418a3c3c6177919aad429c6a486668945f9",
    10: "846ebf3ba669742e2ec7396d80ff75057d8551ba49cf2d18dbf9bb8eedbdb40d",
    11: "3ffd5123b9dca8973cd1bbdaa6086d3f381cfe3554f3f174a1149d8ea1ca6438",
    12: "42e843938f7969be94940b492cdf24a1047167030fd517d7569aeaab5fcabb2a",
    13: "ccd1fe71dc8e59b9eb200bd2b775ee7e112696e10b5dea5985f7e7a767e84447",
    14: "931cc9000c0629e3f30f09170a87864ac563d3751fc1d76980f7981f9d13c04e",
    15: "d785937366ea7e6bc12b53dc943afa24d059f8f35593e7c884c21294fef65657",
    16: "dab4d409ecf9dbfb6d6b075643df6077a45d1847fb6b7dfe542951d544e77732",
    17: "4f8c27443aac1fcdcf9d25ed77980fba5789549dc15307e459d8c5477ebd0bc9",
    18: "64b1e81037c21fe739e05586a45b8b42a7421ba7934a53144b0dce5d29fa242b",
    19: "e443fba2717ea46761de2df21544da1b6f53219b036bd9f876e5ee4db6bc29e0",
    20: "6e01fbed7e8f934b7836feefd8aa5d14ce1df627847685a05aa274813c5ac230",
    21: "f0115e27e127e37027dc0de1d7b7d8e33a16e66deb38cb1a8e410e1ccfd6a0b5",
}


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


def _fingerprint(tables: dict[str, Any]) -> str:
    canonical = json.dumps(tables, sort_keys=True, separators=(",", ":"))
    return hashlib.sha256(canonical.encode("utf-8")).hexdigest()


def test_schema_version_matches_the_contract():
    assert _contract()["schemaVersion"] == SCHEMA_VERSION


def test_tables_match_the_fingerprint_of_the_current_schema_version():
    contract = _contract()
    version = contract["schemaVersion"]
    assert contract["tablesFingerprints"][str(version)] == _fingerprint(contract["tables"]), (
        "The tables changed: raise schemaVersion and add a fingerprint for the new version."
    )


def test_released_fingerprints_are_never_edited():
    contract = _contract()
    listed = {int(v): f for v, f in contract["tablesFingerprints"].items()}
    assert sorted(listed) == list(range(1, contract["schemaVersion"] + 1))
    for version, fingerprint in RELEASED_FINGERPRINTS.items():
        assert listed[version] == fingerprint
    assert max(RELEASED_FINGERPRINTS) == contract["schemaVersion"], (
        "Freeze the fingerprint of the new schema version in RELEASED_FINGERPRINTS."
    )


@pytest.mark.parametrize(
    "table",
    [
        "recipes",
        "recipe_translations",
        "ingest_meta",
        "products",
        "recipe_variants",
        "recipe_households",
    ],
)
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
