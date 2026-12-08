"""test_basics.py -- lines usually at home, left out of the shopping cost.

See docs/features/budget.md.
"""

from __future__ import annotations

import pytest

from daolicious_ingest.basics import is_basic
from daolicious_ingest.departments import annotate
from daolicious_ingest.parse_ingredients import parse_ingredient


@pytest.mark.parametrize(
    "name",
    [
        "Salz",
        "Meersalz",
        "Pfeffer",
        "Pfefferkörner",
        "Olivenöl",
        "Rapsöl",
        "Wasser",
        "Essig",
        "Balsamico",
        "Zucker",
        "Puderzucker",
        "Mehl",
        "Weizenmehl",
        "Paprikapulver",
        "Kreuzkümmel",
        "Muskatnuss",
        "Lorbeerblätter",
        "Oregano",
        "Garam Masala",
    ],
)
def test_basics(name: str) -> None:
    assert is_basic(name)


@pytest.mark.parametrize(
    "name",
    [
        "Ölsardinen",  # fish, not oil
        "Zuckerschoten",  # peas, not sugar
        "Pfefferminze",  # a herb bought fresh
        "Kokoswasser",  # a drink, "wasser" only as a whole word
        "Mineralwasser",
        "Paprika",  # the vegetable
        "Mehlkochbananen",
        "Mandelmehl",  # bought on purpose, often for an intolerance
        "glutenfreies Mehl",
        "Traubenzucker",
        "Sesamöl",
        "Trüffelöl",
        "Kokosöl",
        "Sahne",
        "Kartoffeln",
        "",
        None,
    ],
)
def test_not_basics(name: str | None) -> None:
    assert not is_basic(name)


def test_fresh_herbs_are_bought() -> None:
    assert not is_basic("Thymian", "1 Bund Thymian")
    assert not is_basic("Rosmarin", "2 Zweige frischer Rosmarin")
    assert is_basic("Thymian", "1 TL getrockneter Thymian")


@pytest.mark.parametrize(
    "raw",
    [
        "1 Rosmarinzweig",
        "3 Stängel Thymian",
        "1 Handvoll Oregano",
        "2 Stiele Rosmarin",
    ],
)
def test_fresh_herb_stems_are_bought(raw: str) -> None:
    assert not is_basic("Rosmarin", raw)


@pytest.mark.parametrize(
    ("name", "raw"),
    [
        ("Pfeffer", "Pfeffer, frisch gemahlen"),
        ("Muskatnuss", "frisch geriebene Muskatnuss"),
        ("Pfeffer", "frisch gemahlener schwarzer Pfeffer"),
    ],
)
def test_freshly_ground_spices_stay_basics(name: str, raw: str) -> None:
    assert is_basic(name, raw)


@pytest.mark.parametrize(
    "raw",
    [
        "2 Zucchini, in Öl angebraten",
        "Lachs mit Salz und Pfeffer",
        "1 red bell pepper",
        "2 red peppers",
    ],
)
def test_raw_fallback_reads_only_the_item(raw: str) -> None:
    assert not is_basic(None, raw)


@pytest.mark.parametrize(
    "raw", ["Salz und Pfeffer", "1 EL Olivenöl", "1 tsp black pepper", "1 TL Senfkörner"]
)
def test_raw_fallback_basics(raw: str) -> None:
    assert is_basic(None, raw)


def test_canonical_name_decides_before_raw_text() -> None:
    # The raw text mentions oil, but what is bought is the fish.
    assert not is_basic("Thunfisch", "1 Dose Thunfisch in Öl")
    assert is_basic(None, "1 Prise Salz")


def _annotated(raw: str) -> bool:
    """Like the ingest: the importer sets the canonical name to the parsed name."""
    line = {"raw": raw, "canonical_name": parse_ingredient(raw).name}
    annotate({"ingredients": [line]})
    return line["basic"]


@pytest.mark.parametrize(
    "raw",
    [
        "Lachs mit Salz und Pfeffer",
        "1 Glas Thunfisch in Öl",
        "200 g getrocknete Tomaten in Öl",
        "4 Sardellen in Öl",
        "1 can chickpeas in water",
        "1 red pepper, diced",
        "1 large green pepper",
        "1 jalapeño pepper",
        "2 chili peppers",
        "Balsamico-Creme",
    ],
)
def test_parsed_lines_are_bought(raw: str) -> None:
    assert not _annotated(raw)


@pytest.mark.parametrize(
    "raw",
    [
        "1 Prise Salz",
        "Salz und Pfeffer",
        "Salt and pepper",
        "1 tsp black pepper",
        "1 TL Cayenne pepper",
        "Pfeffer, frisch gemahlen",
        "2 EL Olivenöl",
        "1 EL Balsamico",
    ],
)
def test_parsed_lines_are_basics(raw: str) -> None:
    assert _annotated(raw)


def test_annotate_stamps_lines_and_is_idempotent() -> None:
    recipe = {
        "ingredients": [
            {"raw": "1 Prise Salz", "canonical_name": "Salz"},
            {"raw": "200 g Sahne", "canonical_name": "Sahne"},
        ]
    }
    annotate(recipe)
    annotate(recipe)
    assert [line["basic"] for line in recipe["ingredients"]] == [True, False]
