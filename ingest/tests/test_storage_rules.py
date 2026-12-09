"""How long opened foods keep, exported for the pantry hint (docs/features/pantry.md point 5, wish
20d)."""

from __future__ import annotations

import json
import sqlite3

from daolicious_ingest import storage_rules
from daolicious_ingest.write_db import create_schema


def test_every_rule_has_a_source_with_title_and_url():
    rules = storage_rules.load()

    assert rules
    for rule in rules:
        assert rule["opened_days"] > 0
        assert rule["words"]
        assert rule["source"].strip()
        assert rule["source_url"].startswith("https://")


def test_narrower_rules_come_before_the_ones_they_end_with():
    # "sauerrahm" ends with "rahm": sour cream must match before cream (first match wins).
    ids = [r["id"] for r in storage_rules.load()]

    assert ids.index("sour-cream") < ids.index("cream")


def test_create_schema_writes_the_rules_in_file_order_and_replaces_them():
    conn = sqlite3.connect(":memory:")
    create_schema(conn)
    conn.execute("INSERT INTO storage_rules VALUES ('stale', 99, '[]', '[]', 1, 's', 'https://x')")
    create_schema(conn)

    rows = conn.execute(
        "SELECT id, words_json, unless_json, opened_days FROM storage_rules ORDER BY position"
    ).fetchall()

    assert [r[0] for r in rows] == [r["id"] for r in storage_rules.load()]
    milk = next(r for r in rows if r[0] == "milk")
    assert json.loads(milk[1]) == ["milch"]
    assert "kokosmilch" in json.loads(milk[2])
    assert milk[3] == 5


def test_freezer_rules_have_sources_and_end_with_the_rule_for_every_dish():
    rules = storage_rules.load_freezer()

    assert rules
    for rule in rules:
        assert rule["frozen_months"] > 0
        assert rule["source_url"].startswith("https://")
    assert all(r["words"] for r in rules[:-1])
    assert rules[-1]["id"] == "cooked-dish"
    assert rules[-1]["words"] == []


def test_create_schema_writes_the_freezer_rules_and_replaces_them():
    conn = sqlite3.connect(":memory:")
    create_schema(conn)
    conn.execute("INSERT INTO freezer_rules VALUES ('stale', 99, '[]', '[]', 1, 's', 'https://x')")
    create_schema(conn)

    rows = conn.execute(
        "SELECT id, words_json, frozen_months FROM freezer_rules ORDER BY position"
    ).fetchall()

    assert [r[0] for r in rows] == [r["id"] for r in storage_rules.load_freezer()]
    pizza = next(r for r in rows if r[0] == "pizza")
    assert json.loads(pizza[1]) == ["pizza"]
    assert pizza[2] == 1
