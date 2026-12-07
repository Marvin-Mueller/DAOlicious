"""test_departments.py -- store department per ingredient line (ADR 0023)."""

from __future__ import annotations

import json
import re
import sqlite3
from pathlib import Path

import pytest

from daolicious_ingest import departments
from daolicious_ingest.departments import OTHER, annotate, department_of
from daolicious_ingest.write_db import create_schema, upsert_recipe


@pytest.mark.parametrize(
    ("name", "expected"),
    [
        ("kartoffel", "produce"),
        ("Kartoffeln", "produce"),
        ("Schlagsahne", "dairy"),
        ("laktosefreie Sahne", "dairy"),
        ("Kokosmilch", "pantry"),  # longer stem beats "milch"
        ("Hafersahne", "chilled"),
        ("Eier", "dairy"),
        ("Lachsfilet", "meat-fish"),
        ("Hähnchenbrustfilet", "meat-fish"),
        ("Paprikaschote", "produce"),
        ("Paprika edelsüß", "spices"),
        ("Tomatenmark", "pantry"),
        ("Crème fraîche", "dairy"),
        ("Rote Bete", "produce"),
        ("Muskatnuss", "spices"),
        ("TK-Erbsen", "frozen"),  # frozen marker wins
        ("Erbsen, tiefgekühlt", "frozen"),
        ("Weißwein", "drinks"),
        ("Baguette", "bakery"),
    ],
)
def test_department_of_known_ingredients(name: str, expected: str) -> None:
    assert department_of(name) == expected


@pytest.mark.parametrize("name", ["", None, "Wasser", "Brei", "123"])
def test_unknown_or_empty_lands_in_other(name: str | None) -> None:
    assert department_of(name) == OTHER


def test_short_stems_match_whole_words_only() -> None:
    # "ei" must not catch every word ending in -ei.
    assert department_of("Ei") == "dairy"
    assert department_of("Polenta-Brei") == "pantry"


def test_order_lists_every_department_once_with_other_last() -> None:
    order = departments.departments()
    assert order[-1] == OTHER
    assert len(order) == len(set(order))
    assert "frozen" in order


def test_annotate_lines_and_substitutes_idempotent() -> None:
    recipe = {
        "ingredients": [
            {"raw": "200 ml Sahne", "canonical_name": "sahne"},
            {"raw": "1 Prise Zauberpulver", "canonical_name": ""},
            {"raw": "2 Zwiebeln", "canonical_name": "unbekannt"},
        ],
        "flags": [
            {
                "display_name": "Sahne",
                "suggested_substitution": {"to_display": "Laktosefreie Sahne"},
                "alternatives": [{"to_display": "Hafersahne"}, {"to_display": ""}],
            },
            {"display_name": "Tomate", "suggested_substitution": None},
        ],
    }
    annotate(recipe)
    once = json.dumps(recipe, sort_keys=True)
    annotate(recipe)
    assert json.dumps(recipe, sort_keys=True) == once

    lines = recipe["ingredients"]
    assert [line["department"] for line in lines] == ["dairy", OTHER, "produce"]  # raw as fallback
    flag = recipe["flags"][0]
    assert flag["suggested_substitution"]["department"] == "dairy"
    assert flag["alternatives"][0]["department"] == "chilled"
    assert "department" not in flag["alternatives"][1]


def test_upsert_stores_department(tmp_path) -> None:
    conn = sqlite3.connect(str(tmp_path / "r.db"))
    create_schema(conn)
    upsert_recipe(
        conn,
        {
            "id": "web-1",
            "title": "Gratin",
            "source_url": "https://example.org/gratin",
            "verdict": 0,
            "has_unfixable_core": False,
            "ingredients": [{"raw": "800 g Kartoffeln", "canonical_name": "kartoffel"}],
            "flags": [],
        },
        ingested_at="2026-12-07T00:00:00Z",
    )
    stored = json.loads(conn.execute("SELECT ingredients_json FROM recipes").fetchone()[0])
    assert stored[0]["department"] == "produce"
    conn.close()


def test_order_matches_the_runtime_list() -> None:
    # The C# runtime sorts by its own copy of the order (ShoppingDepartments.Order).
    source = (
        Path(__file__).resolve().parents[2] / "src" / "DAOlicious.Data" / "ShoppingDepartments.cs"
    ).read_text(encoding="utf-8")
    block = source[source.index("Order { get; } =") :]
    block = block[: block.index("];")]
    keys = re.findall(r'"([a-z-]+)"', block)
    assert (*keys, OTHER) == departments.departments()
