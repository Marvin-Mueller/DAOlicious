"""Re-rating of stored products and label photos after a rule change (ADR 0032 item 7).

Hand-written products in the shape of the Open Food Facts API v2; no network, no scorer.
"""

from __future__ import annotations

import json
import sqlite3
from decimal import ROUND_HALF_UP, Decimal
from pathlib import Path
from typing import Any

import pytest

from daolicious_ingest import product_import, product_rerate
from daolicious_ingest.product_rerate import _serving
from daolicious_ingest.products import LACTOSE_FREE_MARK
from daolicious_ingest.rerate import rerate_stale
from daolicious_ingest.write_db import connect, create_schema

EAN = "4000000000006"
OTHER_EAN = "2000000000015"


class _Rules:
    """A scorer whose answer names the rules it stands for and remembers what it was asked."""

    def __init__(self, name: str, fail_on: str | None = None) -> None:
        self.name = name
        self.fail_on = fail_on
        self.asked: list[dict[str, Any]] = []

    def __call__(self, recipes: list[dict[str, Any]]) -> list[dict[str, Any]]:
        if any(recipe["id"] == self.fail_on for recipe in recipes):
            raise RuntimeError("scorer refused")
        self.asked += recipes
        return [
            {
                "flags": [{"display_name": self.name, "suggested_substitution": "x"}],
                "unknown_ingredients": [],
                "flags_version": 11,
            }
            for _ in recipes
        ]

    def one(self, recipe: dict[str, Any]) -> dict[str, Any]:
        return self([recipe])[0]


@pytest.fixture
def db(tmp_path: Path) -> str:
    return str(tmp_path / "recipes.db")


def _import(db: str, barcode: str = EAN, **product: Any) -> None:
    product = {"product_name_de": "Müsli", "ingredients_text_de": "Hafer 70 %, Honig 3 %"} | product
    body = json.dumps({"status": 1, "product": product}).encode()
    product_import.import_product(
        barcode, db, get=lambda _: (200, body), score=_Rules("old").one, now=lambda: "2026-12-01"
    )


def _change(db: str, sql: str, *values: Any) -> None:
    conn = connect(db)
    conn.execute(sql, values)
    conn.commit()
    conn.close()


def _forget_source(db: str, table: str = "products") -> None:
    """The row as it was written before schema 19."""
    _change(db, f"UPDATE {table} SET source_json = NULL")


def _rerate(db: str, rules: _Rules, stamp: str = "new") -> int:
    conn = connect(db)
    try:
        create_schema(conn)
        return product_rerate.rerate_products(conn, stamp, rules)
    finally:
        conn.close()


def _row(db: str, table: str = "products", barcode: str = EAN) -> dict[str, Any]:
    conn = sqlite3.connect(db)
    conn.row_factory = sqlite3.Row
    try:
        row = dict(conn.execute(f"SELECT * FROM {table} WHERE barcode = ?", (barcode,)).fetchone())
    finally:
        conn.close()
    return {k: json.loads(v) if k.endswith("_json") and v else v for k, v in row.items()}


def test_a_rule_change_rates_the_product_again_and_keeps_its_dates(db: str) -> None:
    _import(db, last_modified_t=1_700_000_000)
    before = _row(db)

    assert _rerate(db, _Rules("new")) == 1

    after = _row(db)
    assert after["flags_json"][0]["display_name"] == "new"
    assert after["flags_json"][0]["suggested_substitution"] is None
    assert after["rules_stamp"] == "new"
    same = set(before) - {"flags_json", "rules_stamp"}
    assert {k: after[k] for k in same} == {k: before[k] for k in same}


def test_nothing_is_rated_twice_under_the_same_rules(db: str) -> None:
    _import(db)
    _rerate(db, _Rules("new"))

    assert _rerate(db, _Rules("again")) == 0
    assert _row(db)["flags_json"][0]["display_name"] == "new"


def test_the_printed_list_is_split_and_its_traces_are_read_again(db: str) -> None:
    text = "Hafer 70 %, Honig 3 %. Kann Spuren von Sellerie enthalten."
    _import(db, ingredients_text_de=text, serving_size="30 g")
    # As if yesterday's rules had read less from the same label.
    _change(db, "UPDATE products SET lines_json = '[]', traces_json = '[]'")
    rules = _Rules("new")

    _rerate(db, rules)

    after = _row(db)
    assert [line["raw"] for line in after["lines_json"]] == ["Hafer", "Honig"]
    assert after["traces_json"] == ["Celery"]
    assert [line["amount"] for line in rules.asked[0]["ingredients"]] == [21.0, 0.9]


def test_only_the_fields_the_rating_reads_are_kept(db: str) -> None:
    _import(db, image_url="https://example.org/x.jpg")

    assert set(_row(db)["source_json"]) == {"product_name_de", "ingredients_text_de"}


def test_an_older_row_is_rated_from_its_lines_without_small_amounts(db: str) -> None:
    _import(db, serving_size="30 g")
    _change(db, "UPDATE products SET lines_json = replace(lines_json, '\"hafer\"', '\"x\"')")
    _forget_source(db)
    rules = _Rules("new")

    assert _rerate(db, rules) == 1

    lines = _row(db)["lines_json"]
    assert [(line["raw"], line["canonical_name"]) for line in lines] == [
        ("Hafer", "hafer"),
        ("Honig", "honig"),
    ]
    assert [line["percent"] for line in lines] == [70.0, 3.0]
    assert [line["amount"] for line in rules.asked[0]["ingredients"]] == [None, None]
    assert rules.asked[0]["full_label"] is True


@pytest.mark.parametrize(
    ("flags", "amounts"),
    [
        ([{"canonical_name": "hafer", "grams": 21.0}], [21.049, 0.902]),
        # Grams of a line without a printed share say nothing certain about the serving.
        ([{"canonical_name": "salz", "grams": 0.9}], [None, None]),
        ([{"canonical_name": "hafer"}], [None, None]),
    ],
)
def test_an_older_row_gets_its_serving_back_from_a_printed_share(
    db: str, flags: list[dict[str, Any]], amounts: list[float | None]
) -> None:
    _import(db, ingredients_text_de="Hafer 70 %, Honig 3 %, Salz")
    _forget_source(db)
    _change(db, "UPDATE products SET flags_json = ?", json.dumps(flags))
    rules = _Rules("new")

    _rerate(db, rules)

    assert [line["amount"] for line in rules.asked[0]["ingredients"]][:2] == amounts


def test_the_serving_of_an_older_row_is_never_below_the_real_one(db: str) -> None:
    _import(db, ingredients_text_de="Wasser, Reis 12 %, Honig, Sellerie 0,5 %", serving_size="28 g")
    _forget_source(db)
    # What the scorer stores for 28 g: one decimal, so celery's 0.14 g became 0.1.
    flags = [
        {"canonical_name": "honig", "grams": 3.4},
        {"canonical_name": "sellerie", "grams": 0.1},
    ]
    _change(db, "UPDATE products SET flags_json = ?", json.dumps(flags))
    rules = _Rules("new")

    _rerate(db, rules)

    honey, celery = (line["amount"] for line in rules.asked[0]["ingredients"][2:])
    assert honey >= 3.36
    assert celery >= 0.14


@pytest.mark.parametrize("serving", [7, 28, 30, 33.3, 125, 250])
@pytest.mark.parametrize("shares", [(70, 3), (12, 0.5), (0.5, 0.3), (33.3, 1.7)])
def test_repeated_updates_do_not_let_the_serving_grow(
    serving: float, shares: tuple[float, float]
) -> None:
    lines = [{"canonical_name": str(share), "percent": share} for share in shares]

    def stored(grams_of: float) -> list[dict[str, Any]]:
        """One decimal, halves up, from the three decimals the scorer gets."""
        amounts = [Decimal(str(round(grams_of * share / 100, 3))) for share in shares]
        return [
            {"canonical_name": str(s), "grams": float(a.quantize(Decimal("0.1"), ROUND_HALF_UP))}
            for s, a in zip(shares, amounts, strict=True)
        ]

    first = _serving(lines, stored(serving))
    if first is None:
        return  # every line rounds to nothing: no serving, so no small amounts
    assert first >= serving - 0.001

    assert _serving(lines, stored(first)) == pytest.approx(first)


def test_an_older_lactose_free_row_reads_the_same_lines(db: str) -> None:
    _import(db, product_name_de="Joghurt laktosefrei", ingredients_text_de="Milch, Zucker")
    before = _row(db)
    _forget_source(db)

    _rerate(db, _Rules("new"))

    after = _row(db)
    assert after["lines_json"] == before["lines_json"]
    assert after["lines_json"][0]["raw"] == "Milch" + LACTOSE_FREE_MARK
    assert after["lactose_free"] == 1


def test_an_older_row_keeps_the_heat_of_its_category_but_not_of_a_name(db: str) -> None:
    _import(db, ingredients_text_de="Tomaten, Basilikum", categories_tags=["en:compotes"])
    _import(db, OTHER_EAN, ingredients_text_de="Tomatenmark, Apfel")
    _forget_source(db)

    _rerate(db, _Rules("new"))

    assert [line["heat"] for line in _row(db)["lines_json"]] == ["heated", "heated"]
    other = _row(db, barcode=OTHER_EAN)["lines_json"]
    assert [line["heat"] for line in other] == ["heated", "unknown"]


@pytest.mark.parametrize(
    ("version", "stored", "expected"),
    [
        (10, ["Gluten", "Wheat"], ["Gluten", "Wheat", "Open"]),
        (None, ["Gluten", "Wheat"], ["Gluten", "Wheat", "Open"]),
        (11, ["Gluten", "Wheat"], ["Gluten", "Wheat"]),
        (10, ["Gluten", "Wheat", "Rye"], ["Gluten", "Wheat", "Rye"]),
        (10, ["Celery"], ["Celery"]),
    ],
)
def test_traces_from_before_rye_stay_open(
    db: str, version: int | None, stored: list[str], expected: list[str]
) -> None:
    _import(db)
    _forget_source(db)
    _change(
        db, "UPDATE products SET flags_version = ?, traces_json = ?", version, json.dumps(stored)
    )

    _rerate(db, _Rules("new"))

    assert _row(db)["traces_json"] == expected
    assert _row(db)["flags_version"] == 11


def test_label_photos_are_rated_again_per_household(db: str, tmp_path: Path) -> None:
    for household, list_ in (("home", "Tomaten"), ("family-2", "Rahm")):
        label = tmp_path / f"{household}.json"
        label.write_text(json.dumps({"name": household, "ingredients": list_}), encoding="utf-8")
        product_import.import_label(
            EAN, str(label), db, household=household, score=_Rules("old").one, now=lambda: "d"
        )

    assert _rerate(db, _Rules("new")) == 2

    conn = sqlite3.connect(db)
    rows = conn.execute(
        "SELECT household_id, name, json_extract(lines_json, '$[0].raw'), "
        "json_extract(flags_json, '$[0].display_name'), saved_at FROM product_labels ORDER BY 1"
    ).fetchall()
    conn.close()
    assert rows == [
        ("family-2", "family-2", "Rahm", "new", "d"),
        ("home", "home", "Tomaten", "new", "d"),
    ]


def test_a_product_nobody_knows_is_left_alone(db: str) -> None:
    product_import.import_product(EAN, db, get=lambda _: (404, b""), score=_Rules("old").one)

    assert _rerate(db, _Rules("new")) == 0
    assert _row(db)["state"] == "not-found"


def test_one_broken_product_keeps_its_answer_and_waits_for_the_next_rules(db: str) -> None:
    _import(db)
    _import(db, OTHER_EAN)
    broken = _Rules("new", fail_on=f"product-{EAN}")

    assert _rerate(db, broken) == 1
    assert _row(db)["flags_json"][0]["display_name"] == "old"
    assert _row(db, barcode=OTHER_EAN)["flags_json"][0]["display_name"] == "new"
    assert _rerate(db, _Rules("new")) == 0
    assert _rerate(db, _Rules("newer"), stamp="newer") == 2


def test_unreadable_lines_do_not_stop_the_others(db: str) -> None:
    _import(db)
    _import(db, OTHER_EAN)
    _forget_source(db)
    _change(db, "UPDATE products SET lines_json = '[{}]' WHERE barcode = ?", EAN)

    assert _rerate(db, _Rules("new")) == 1


def test_the_start_after_an_update_rates_products_too(db: str) -> None:
    _import(db)

    summary = rerate_stale(db, now_fn=lambda: "now", stamp="new", score_many=_Rules("new"))

    assert (summary.rerated, summary.products) == (0, 1)
    assert _row(db)["flags_json"][0]["display_name"] == "new"


def test_a_file_from_before_schema_19_gets_the_column(db: str) -> None:
    conn = connect(db)
    create_schema(conn)
    for table in ("products", "product_labels"):
        conn.execute(f"ALTER TABLE {table} DROP COLUMN source_json")
    create_schema(conn)
    for table in ("products", "product_labels"):
        columns = {row[1] for row in conn.execute(f"PRAGMA table_info({table})")}
        assert "source_json" in columns
    conn.close()
