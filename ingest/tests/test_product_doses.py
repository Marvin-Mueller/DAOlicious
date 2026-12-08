"""Grams per serving of product lines from the label order (wish 13d, ADR 0032 item 5).

Hand-written fixtures in the shape of the Open Food Facts API v2; no network, no scorer.
"""

from __future__ import annotations

import pytest

from daolicious_ingest.product_doses import grams_per_serving, serving_grams, share_bounds
from daolicious_ingest.product_import import rate_product
from daolicious_ingest.products import parse_product, split_label

EAN13 = "4006381333931"


def _product(text: str, **extra: object) -> dict[str, object]:
    return {
        "status": 1,
        "code": EAN13,
        "product": {
            "lang": "de",
            "product_name_de": "Riegel",
            "ingredients_text_de": text,
            **extra,
        },
    }


def test_a_bracket_with_only_a_percentage_is_the_share():
    lines = split_label("Haferflocken (70 %), Honig (2,5 %), Kakao (mind. 20 %), Salz")
    assert [(line.raw, line.percent, line.nested) for line in lines] == [
        ("Haferflocken", 70.0, False),
        ("Honig", 2.5, False),
        ("Kakao", None, False),
        ("Salz", None, False),
    ]
    assert share_bounds(lines) == [70.0, 2.5, 2.5, 2.5]


# --- serving size ------------------------------------------------------------


@pytest.mark.parametrize(
    ("product", "expected"),
    [
        ({"serving_quantity": 25, "serving_quantity_unit": "g"}, 25.0),
        ({"serving_quantity": "30", "serving_quantity_unit": "g"}, 30.0),
        ({"serving_size": "1 Riegel (25 g)"}, 25.0),
        ({"serving_size": "2,5 g"}, 2.5),
        # Millilitres are not grams: a drink stays unknown.
        ({"serving_quantity": 250, "serving_quantity_unit": "ml", "serving_size": "250 ml"}, None),
        ({"serving_size": "1 Stück"}, None),
        ({"serving_quantity": 0, "serving_quantity_unit": "g"}, None),
        # A weight per piece is no serving: the bracketed total counts, or nothing.
        ({"serving_size": "2 Riegel à 12,5 g (25 g)"}, 25.0),
        (
            {
                "serving_size": "2 Riegel à 12,5 g",
                "serving_quantity": 12.5,
                "serving_quantity_unit": "g",
            },
            None,
        ),
        ({"serving_size": "3 Scheiben à 10 g"}, None),
        ({"serving_size": "2 x 15 g"}, None),
        ({"serving_size": "je 20 g"}, None),
        # Otherwise the largest gram value: too high is safe, too low is not.
        ({"serving_size": "1 Portion 10 g Pulver + 200 g Wasser"}, 200.0),
        ({}, None),
    ],
)
def test_serving_size_counts_only_in_grams(product, expected):
    assert serving_grams(product) == expected


# --- share bounds ------------------------------------------------------------


def test_an_unprinted_share_is_at_most_the_smallest_printed_one_before_it():
    lines = split_label("Haferflocken 70 %, Honig 3 %, Salz, Zimt")
    assert share_bounds(lines) == [70.0, 3.0, 3.0, 3.0]


def test_lines_under_two_percent_may_come_in_any_order():
    # Reg. (EU) 1169/2011, Annex VII A.2: honey after 0.5 % salt can still weigh up to 2 %.
    lines = split_label("Haferflocken 70 %, Salz 0,5 %, Honig")
    assert share_bounds(lines) == [70.0, 0.5, 2.0]
    assert grams_per_serving(lines, 25.0) == [17.5, 0.125, 0.5]


def test_a_compound_without_a_share_after_a_tiny_one_is_bounded_by_two_percent():
    lines = split_label("Reis 80 %, Salz 1 %, Gewürze (Pfeffer, Muskat)")
    assert share_bounds(lines) == [80.0, 1.0, 2.0, 2.0, 2.0]


def test_a_minimum_or_a_fat_content_at_top_level_is_no_share():
    lines = split_label("Zucker, Haselnüsse mind. 13 %, Vollmilch 3,5 % Fett, Kakao 5 %, Salz")
    assert [line.percent for line in lines] == [None, None, None, 5.0, None]
    assert share_bounds(lines) == [None, None, None, 5.0, 5.0]


def test_a_bare_bracket_percentage_on_dairy_is_its_fat_not_its_share():
    lines = split_label("Joghurt (3,5 %), Erdbeeren 10 %, Zucker")
    assert [(line.raw, line.percent) for line in lines] == [
        ("Joghurt", None),
        ("Erdbeeren", 10.0),
        ("Zucker", None),
    ]
    assert share_bounds(lines) == [None, 10.0, 10.0]


def test_a_bracket_percentage_above_an_earlier_share_is_no_share():
    lines = split_label("Reis 40 %, Erbsen (60 %), Salz")
    assert [line.percent for line in lines] == [40.0, None, None]
    assert share_bounds(lines) == [40.0, 40.0, 40.0]


def test_lines_before_the_first_printed_share_have_no_bound():
    lines = split_label("Zucker, Kakao 20 %, Milchpulver")
    assert share_bounds(lines) == [None, 20.0, 20.0]


def test_a_larger_share_printed_later_does_not_raise_the_bound():
    lines = split_label("Reis 40 %, Erbsen 5 %, Mais 10 %, Salz")
    assert share_bounds(lines) == [40.0, 5.0, 10.0, 5.0]


def test_nested_lines_get_the_compound_share_not_their_own():
    lines = split_label("Haferflocken 60 %, Schokolade 10 % (Zucker, Kakao 50 %), Honig")
    # The 50 % may be a share of the chocolate, so the nested lines take its 10 %.
    assert share_bounds(lines) == [60.0, 10.0, 10.0, 10.0, 10.0]


def test_grams_need_a_serving_size():
    lines = split_label("Haferflocken 70 %, Honig 3 %")
    assert grams_per_serving(lines, None) == [None, None]
    assert grams_per_serving(lines, 25.0) == [17.5, 0.75]


# --- into the scorer -----------------------------------------------------------


def test_rate_product_sends_grams_for_one_serving_to_the_scorer():
    seen: dict[str, object] = {}

    def score(recipe: dict) -> dict:
        seen.update(recipe)
        return {"flags": [], "unknown_ingredients": [], "flags_version": 5}

    parsed = parse_product(
        EAN13, _product("Haferflocken 70 %, Honig 2 %, Salz", serving_size="1 Riegel (25 g)")
    )
    rate_product(parsed, score=score)

    assert seen["servings"] == 1
    lines = seen["ingredients"]
    assert [(line["amount"], line["unit"]) for line in lines] == [
        (17.5, "g"),
        (0.5, "g"),
        (0.5, "g"),
    ]


def test_without_a_serving_size_lines_keep_no_amount():
    seen: dict[str, object] = {}

    def score(recipe: dict) -> dict:
        seen.update(recipe)
        return {"flags": [], "unknown_ingredients": [], "flags_version": 5}

    rate_product(parse_product(EAN13, _product("Honig 3 %, Salz")), score=score)

    assert [(line["amount"], line["unit"]) for line in seen["ingredients"]] == [
        (None, None),
        (None, None),
    ]
