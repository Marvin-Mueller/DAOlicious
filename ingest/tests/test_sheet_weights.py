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
    ],
)
def test_a_thick_piece_keeps_the_weight_of_a_piece(line: str) -> None:
    assert line_grams(parse_ingredient(line)) == pytest.approx(2 * PIECE_GRAMS)


@pytest.mark.parametrize("line", ["4 Kalbsbeinscheiben", "4 Scheiben Kalbshaxe"])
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
