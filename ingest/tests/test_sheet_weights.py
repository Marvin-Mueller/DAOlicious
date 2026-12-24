"""Counted sheets, slices and leaves weigh what they are, not 100 g each."""

from __future__ import annotations

import pytest

from daolicious_ingest.amount_units import PIECE_GRAMS, line_grams
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.recipe_build import build_recipe_dict


@pytest.mark.parametrize(
    ("line", "grams"),
    [
        ("12 Lasagneplatten", 204.0),
        ("12 Lasagneblätter", 204.0),
        ("12 Blätter Lasagne", 204.0),
        ("12 Blatt Lasagne", 204.0),
        ("2 Stk. Lasagneblätter", 34.0),
        ("12 lasagne sheets", 204.0),
        ("8 Reispapierblätter", 80.0),
        ("4 Blätter Filoteig", 76.0),
        ("4 Nori-Blätter", 8.0),
        ("10 Basilikumblätter", 20.0),
        ("4 frische Blätter Basilikum", 8.0),
        ("2 Lorbeerblätter", 0.4),
        ("4 Wirsingblätter", 92.0),
        ("4 Blatt Wirsing", 92.0),
        ("30 Rosenkohlblätter", 60.0),
        ("4 grosse Salatblätter", 32.0),
        ("8 Mangoldblätter", 384.0),
        ("8 Specktranchen", 200.0),
        ("4 Zitronenscheiben", 100.0),
        ("6 slices bacon", 150.0),
        ("4 Blätter Filoteig aus dem Kühlregal", 76.0),
        ("4 Blatt Strudelteig TK", 76.0),
        ("12 Blätter Reispapier rund", 120.0),
        ("4 Strudelblätter", 76.0),
        ("4 Cannelloniblätter", 68.0),
        ("2 Kataifiblätter", 38.0),
        ("4 Dumplingblätter", 40.0),
        ("4 sheets phyllo dough", 76.0),
        ("4 sheets filo pastry", 76.0),
        ("4 phyllo dough sheets", 76.0),
        ("4 Blätter vom Wirsing", 92.0),
        ("10 fresh basil leaves", 20.0),
        ("8 romaine lettuce leaves", 64.0),
        ("20 Weinblätter", 60.0),
    ],
)
def test_a_thin_piece_weighs_what_it_is(line: str, grams: float) -> None:
    assert line_grams(parse_ingredient(line)) == pytest.approx(grams)


@pytest.mark.parametrize(
    "line",
    [
        "2 Zwiebeln in Scheiben",
        "2 Zwiebeln, in Scheiben geschnitten",
        "2 Kohlrabi mit Blättern",
        "2 Lachstranchen",
        "2 Auberginenscheiben",
        "2 Leberkäsescheiben",
        "2 Rehblatt",
        "2 Kalbsschulterblatt",
        "2 Blätterteigplatten",
        "2 Blatt Blätterteig",
        "2 Scheiben Fleischkäse",
    ],
)
def test_a_thick_piece_keeps_the_weight_of_a_piece(line: str) -> None:
    assert line_grams(parse_ingredient(line)) == pytest.approx(2 * PIECE_GRAMS)


@pytest.mark.parametrize(
    "line",
    [
        "1 Rindsschaufelblatt",
        "1 Bugblatt",
        "1 Gitziblatt",
        "1 Kaninchenblatt",
        "1 Schweinblatt",
        "1 Kuchenteigblatt",
    ],
)
def test_a_leaf_of_an_unknown_food_keeps_the_weight_of_a_piece(line: str) -> None:
    assert line_grams(parse_ingredient(line)) == pytest.approx(PIECE_GRAMS)


@pytest.mark.parametrize(
    "line",
    [
        "1 Staudensellerie inkl. Blätter",
        "2 Staudensellerie inkl. Blätter",
        "2 Sellerie samt Blätter",
        "2 Sellerie/Blätter",
        "2 celery stalks and leaves",
        "1 cabbage leaves separated",
        "2 cabbage leaves separated",
        "1 red leaf lettuce",
        "2 loose leaf lettuce",
        "2 heads red leaf lettuce",
    ],
)
def test_a_whole_vegetable_with_its_leaves_is_no_leaf(line: str) -> None:
    parsed = parse_ingredient(line)
    assert line_grams(parsed) == pytest.approx((parsed.amount or 0) * PIECE_GRAMS)


@pytest.mark.parametrize(
    "line",
    [
        "6 cups baby spinach leaves",
        "1 cup basil leaves",
        "2 bunches cilantro leaves",
        "1 Schachtel Lasagneblätter",
        "2 Pkg. Lasagneblätter",
        "1 Paket Lasagneplatten",
    ],
)
def test_an_unknown_measure_is_not_counted_as_leaves(line: str) -> None:
    parsed = parse_ingredient(line)
    assert line_grams(parsed) == pytest.approx((parsed.amount or 0) * PIECE_GRAMS)


@pytest.mark.parametrize(
    "line",
    [
        "4 Kalbsbeinscheiben",
        "4 Scheiben Kalbshaxe",
        "4 Scheiben Kalbshaxe à 250 g",
        "4 Scheiben Beinscheibe",
        "4 Scheiben Osso Buco",
    ],
)
def test_a_shank_slice_is_a_whole_portion_of_meat(line: str) -> None:
    assert line_grams(parse_ingredient(line)) == pytest.approx(1200.0)


def test_the_sheets_do_not_outweigh_the_sauce() -> None:
    built = build_recipe_dict(
        "https://example.org/auflauf",
        "auflauf",
        {
            "title": "Nudelauflauf aus dem Ofen",
            "ingredients": ["12 Lasagneblätter", "400 g Rindshackfleisch", "400 g Pelati", "Salz"],
            "instructions": "Fleisch anbraten. Pelati dazugeben. Einschichten. Backen.",
        },
    )
    roles = {i["canonical_name"]: i["role"] for i in built["ingredients"]}
    assert roles["rindshackfleisch"] == "defining", roles
    assert roles["lasagneblätter"] == "supporting", roles


def test_a_salad_stands_on_its_cups_of_leaves() -> None:
    built = build_recipe_dict(
        "https://example.org/salat",
        "salat",
        {
            "title": "Sommerlicher Teller",
            "ingredients": ["6 cups baby spinach leaves", "1 Gurke", "150 g Feta"],
            "instructions": "Alles mischen.",
        },
    )
    assert built["ingredients"][0]["role"] == "defining", built["ingredients"]


def test_a_shoulder_cut_stays_part_of_the_braise() -> None:
    built = build_recipe_dict(
        "https://example.org/braten",
        "braten",
        {
            "title": "Schmorgericht",
            "ingredients": [
                "1 Rindsschaufelblatt", "2 Zwiebeln", "4 Karotten", "3 dl Rotwein", "Salz",
            ],
            "instructions": "Fleisch anbraten. Schmoren.",
        },
    )  # fmt: skip
    assert built["ingredients"][0]["role"] != "garnish", built["ingredients"]
