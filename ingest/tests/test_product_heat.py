"""Scanned products heated when they are made (ADR 0032 with ADR 0071, idea from #527).

A product whose Open Food Facts category is heated when made (compote, canned tomato products)
heats every line, so "cooked is fine" works in the scan answer; a line that names such a food
("Tomatenmark") is heated in any product. No network, no scorer.
"""

from __future__ import annotations

from daolicious_ingest import product_import
from daolicious_ingest.heat_state import HEATED, UNKNOWN, is_heated_category
from daolicious_ingest.products import parse_product

EAN13 = "4006381333931"


def _product(**fields: object):
    return parse_product(EAN13, {"status": 1, "code": EAN13, "product": {"lang": "de", **fields}})


def test_heated_categories_match_parents_and_ignore_case():
    assert is_heated_category(["en:desserts", "en:compotes", "en:applesauces"])
    assert is_heated_category(["en:canned-tomato-products", "en:strained-tomatoes"])
    assert is_heated_category([" EN:Compotes "])


def test_other_or_missing_categories_are_not_heated():
    assert not is_heated_category([])
    assert not is_heated_category(["en:jams", "en:tomato-sauces", "en:fresh-fruits"])
    assert not is_heated_category([None, 3])


def test_a_compote_heats_every_line():
    product = _product(
        product_name_de="Apfelmus",
        ingredients_text_de="Äpfel 90 %, Zucker, Antioxidationsmittel: Ascorbinsäure",
        categories_tags=["en:desserts", "en:compotes", "en:applesauces"],
    )
    assert product.lines
    assert {line.heat for line in product.lines} == {HEATED}


def test_passata_heats_its_tomatoes():
    product = _product(
        product_name_de="Passata",
        ingredients_text_de="Tomaten, Salz",
        categories_tags=["en:canned-tomato-products", "en:strained-tomatoes"],
    )
    assert [line.heat for line in product.lines] == [HEATED, HEATED]


def test_a_line_naming_a_heated_food_is_heated_in_any_product():
    product = _product(
        product_name_de="Ketchup",
        ingredients_text_de="Tomatenmark, Zucker, Branntweinessig, Salz",
        categories_tags=["en:condiments", "en:ketchup"],
    )
    heat = {line.canonical_name: line.heat for line in product.lines}
    assert heat["tomatenmark"] == HEATED
    assert heat["zucker"] == UNKNOWN


def test_fresh_and_uncategorised_products_stay_unknown():
    fresh = _product(ingredients_text_de="Äpfel", categories_tags=["en:fresh-fruits"])
    bare = _product(ingredients_text_de="Tomaten, Basilikum")
    assert {line.heat for line in fresh.lines + bare.lines} == {UNKNOWN}


def test_the_scorer_and_the_stored_lines_get_the_heat_state():
    seen: list[dict] = []

    def score(recipe: dict) -> dict:
        seen.extend(recipe["ingredients"])
        return {"flags": [], "unknown_ingredients": [], "flags_version": 8}

    parsed = _product(
        ingredients_text_de="Tomaten, Salz", categories_tags=["en:canned-tomato-products"]
    )
    row = product_import.rate_product(parsed, score=score)
    assert [line["heat"] for line in seen] == [HEATED, HEATED]
    assert [line["heat"] for line in row["lines"]] == [HEATED, HEATED]


def test_the_api_call_asks_for_the_categories():
    assert "categories_tags" in product_import.FIELDS.split(",")
