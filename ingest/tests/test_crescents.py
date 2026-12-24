"""test_crescents.py -- "Hörnchen" as pasta or as a pastry, told by the recipe."""

from __future__ import annotations

import pytest

from daolicious_ingest.recipe_build import build_recipe_dict


def _name(line: str, *steps: str, title: str = "Rezept") -> str:
    recipe = {"title": title, "ingredients": [line], "instructions": list(steps)}
    return str(build_recipe_dict("u", "i", recipe)["ingredients"][0]["canonical_name"])


@pytest.mark.parametrize(
    ("line", "step"),
    [
        ("300 g Hörnchen", "Hörnchen in Salzwasser garen."),
        ("300 g Hörnchen", "Die Hörnchen al dente kochen und abgiessen."),
        ("300 g Hörnchen", "Die Nudeln (Hörnchen) nach Anweisung garen."),
        # "al dente" is said of no potato.
        ("300 g Hörnchen", "Kartoffeln würfeln. Hörnchen bissfest kochen."),
    ],
)
def test_cooked_crescents_are_pasta(line: str, step: str) -> None:
    assert _name(line, step) == "hörnchennudeln"


@pytest.mark.parametrize(
    ("line", "step"),
    [
        ("4 Hörnchen", "Mit Marmelade servieren."),
        ("2 Stück Hörnchen", ""),
        ("300 g Hörnchen", "Hörnchen waagerecht aufschneiden."),
    ],
)
def test_counted_or_cut_crescents_are_a_pastry(line: str, step: str) -> None:
    assert _name(line, step) == "frühstückshörnchen"


@pytest.mark.parametrize(
    ("line", "steps"),
    [
        ("300 g Hörnchen", ["Mit Käse bestreuen."]),
        ("300 g Hörnchen", ["Kartoffeln schälen.", "Hörnchen in Salzwasser garen."]),
        ("8 Hörnchen (Kartoffeln)", ["In Salzwasser garen."]),
        ("4 Hörnchen", ["Hörnchen al dente kochen.", "Hörnchen aufschneiden."]),
        # Another food is boiled, not the crescents.
        ("300 g Hörnchen", ["Brokkoli in Salzwasser garen."]),
    ],
)
def test_without_a_clear_sign_the_name_stays(line: str, steps: list[str]) -> None:
    assert _name(line, *steps) == "hörnchen"


def test_other_names_stay() -> None:
    assert _name("4 Nusshörnchen", "Nusshörnchen al dente kochen.") == "nusshörnchen"
