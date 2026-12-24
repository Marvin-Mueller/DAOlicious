"""test_crescents.py -- "Hörnchen" as pasta or as a pastry, told by the recipe."""

from __future__ import annotations

from typing import Any

import pytest

from daolicious_ingest.departments import annotate
from daolicious_ingest.recipe_build import build_recipe_dict

PASTA = "hörnchennudeln"
PASTRY = "frühstückshörnchen"


def _line(line: str, *steps: str) -> dict[str, Any]:
    recipe = {"title": "Rezept", "ingredients": [line], "instructions": list(steps)}
    built: dict[str, Any] = build_recipe_dict("u", "i", recipe)["ingredients"][0]
    return built


@pytest.mark.parametrize(
    ("line", "step"),
    [
        ("300 g Hörnchen", "Hörnchen in Salzwasser garen."),
        ("300 g Hörnchen", "In Salzwasser Hörnchen garen."),
        ("300 g Hörnchen", "Die Hörnchen al dente kochen und abgiessen."),
        ("300 g Hörnchen", "Die Hörnchen ins kochende Wasser geben und bissfest garen."),
        ("300 g Hörnchen", "Die Hörnchen nach Packungsanweisung kochen."),
        ("300 g Hörnchen", "Die Nudeln (Hörnchen) nach Anweisung garen."),
        ("300 g Hörnchen", "Die al dente gekochten Hörnchen unterheben."),
        # "al dente" is said of no potato.
        ("300 g Hörnchen", "Kartoffeln würfeln. Hörnchen bissfest kochen."),
        ("4 Hörnchen (Nudeln)", "Servieren."),
    ],
)
def test_cooked_crescents_are_pasta(line: str, step: str) -> None:
    assert _line(line, step).get("rated_as") == PASTA


@pytest.mark.parametrize(
    ("line", "step"),
    [
        ("4 Hörnchen", "Mit Marmelade servieren."),
        ("2 Stück Hörnchen", ""),
        ("300 g Hörnchen", "Hörnchen waagerecht aufschneiden."),
        ("4 Hörnchen", "Die Hörnchen zu den Nudeln servieren."),
        ("4 Hörnchen", "Brokkoli in Salzwasser garen und zu den Hörnchen servieren."),
        ("4 Hörnchen", "Brokkoli bissfest garen, mit den warmen Hörnchen servieren."),
        ("4 Hörnchen", "Die Hörnchen mit in Salzwasser gegartem Brokkoli servieren."),
        ("4 Hörnchen", "Hörnchen halbieren und Brokkoli in Salzwasser garen."),
        ("6 Hörnchen", "Die Hörnchen nach Packungsanweisung im Ofen backen."),
    ],
)
def test_counted_or_cut_crescents_are_a_pastry(line: str, step: str) -> None:
    assert _line(line, step).get("rated_as") == PASTRY


@pytest.mark.parametrize(
    ("line", "steps"),
    [
        ("300 g Hörnchen", ["Mit Käse bestreuen."]),
        ("300 g Hörnchen", ["Kartoffeln schälen.", "Hörnchen in Salzwasser garen."]),
        ("8 Hörnchen (Kartoffeln)", ["In Salzwasser garen."]),
        ("4 Hörnchen", ["Hörnchen al dente kochen.", "Hörnchen aufschneiden."]),
        # The piece count and the pot disagree.
        ("4 Hörnchen", ["Hörnchen al dente kochen."]),
        ("20 Hörnchen", ["Hörnchen in kochendem Wasser garen und abgiessen."]),
        ("20 Hörnchen", ["Während die Hörnchen kochen, den Käse reiben."]),
        # Another food is boiled or cut, not the crescents.
        ("300 g Hörnchen", ["Brokkoli in Salzwasser garen."]),
        ("300 g Hörnchen", ["Tomaten aufschneiden und mit den Hörnchen mischen."]),
        ("300 g Hörnchen", ["Die Hörnchen zu den Nudeln servieren."]),
        ("300 g Hörnchen", ["Hörnchen halbieren und Brokkoli in Salzwasser garen."]),
        ("300 g Hörnchen", ["Hörnchen aufwärmen und den Brokkoli in Salzwasser garen."]),
        # Pretzel crescents are boiled in lye.
        ("300 g Hörnchen", ["Hörnchen in kochendes Wasser mit Natron geben und backen."]),
        # Ice cream cones.
        ("4 Hörnchen (Eiswaffeln)", ["Eis in die Hörnchen füllen."]),
        ("4 Hörnchen", ["Je zwei Kugeln Eis in die Hörnchen geben."]),
    ],
)
def test_without_a_clear_sign_nothing_is_settled(line: str, steps: list[str]) -> None:
    assert "rated_as" not in _line(line, *steps)


def test_other_names_are_not_settled() -> None:
    assert "rated_as" not in _line("4 Nusshörnchen", "Nusshörnchen al dente kochen.")


def test_the_name_stays_as_the_recipe_says_it() -> None:
    assert _line("4 Hörnchen", "Mit Marmelade servieren.")["canonical_name"] == "hörnchen"


def test_settled_crescents_stand_on_the_shelf_of_their_kind() -> None:
    recipe = {"ingredients": [_line("300 g Hörnchen", "Hörnchen al dente kochen.")], "flags": []}
    pastry = {"ingredients": [_line("4 Hörnchen", "Mit Marmelade servieren.")], "flags": []}

    assert annotate(recipe)["ingredients"][0]["department"] == "pantry"
    assert annotate(pastry)["ingredients"][0]["department"] == "bakery"
