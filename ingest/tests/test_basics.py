"""test_basics.py -- lines usually at home, left out of the shopping cost (ADR 0044)."""

from __future__ import annotations

import pytest

from daolicious_ingest.basics import is_basic
from daolicious_ingest.departments import annotate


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
