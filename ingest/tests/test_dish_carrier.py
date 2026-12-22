"""The food a dish is built on is 'defining' by kind and weight (dish_carrier.py)."""

from __future__ import annotations

from typing import Any

import pytest

from daolicious_ingest.dish_carrier import DishLine, carriers
from daolicious_ingest.recipe_build import build_recipe_dict


def _carried(*lines: DishLine) -> list[str]:
    return [lines[i].name for i in sorted(carriers(lines))]


@pytest.mark.parametrize(
    "protein",
    ["schweineschulter", "lammhackfleisch", "seeteufel", "crevetten", "tofu", "kalbshaxen",
     "rindsfilet am stück", "pouletbrüste"],
)  # fmt: skip
def test_the_main_protein_carries_the_dish(protein: str) -> None:
    lines = [DishLine(protein, 200), DishLine("tomate", 600), DishLine("zwiebel", 200)]
    assert _carried(*lines) == [protein]


def test_only_the_heaviest_protein_carries() -> None:
    lines = [DishLine("rindfleisch", 600), DishLine("crevetten", 200), DishLine("karotte", 100)]
    assert _carried(*lines) == ["rindfleisch"]


def test_two_equal_proteins_carry_together() -> None:
    lines = [DishLine("rotbarben", 400), DishLine("seeteufel", 400), DishLine("fenchel", 300)]
    assert _carried(*lines) == ["rotbarben", "seeteufel"]


@pytest.mark.parametrize("cured", ["speckwürfel", "rohschinken", "sardellenfilets"])
def test_cured_meat_and_anchovies_season_only(cured: str) -> None:
    lines = [DishLine(cured, 200), DishLine("spaghetti", 400)]
    assert _carried(*lines) == ["spaghetti"]


def test_a_small_share_of_a_side_starch_does_not_carry() -> None:
    side = [DishLine("rindfleisch", 800), DishLine("reis", 200), DishLine("karotte", 200)]
    assert _carried(*side) == ["rindfleisch"]


def test_a_thin_dough_carries() -> None:
    lines = [DishLine("ausgewallter kuchenteig", 100), DishLine("äpfel", 900, defining=True)]
    assert _carried(*lines) == ["ausgewallter kuchenteig"]


def test_without_any_defining_line_less_is_enough() -> None:
    lines = [DishLine("milch", 500), DishLine("haferflocken", 100), DishLine("apfel", 200)]
    assert _carried(*lines) == ["haferflocken"]
    named = [*lines[:2], DishLine("apfel", 200, defining=True)]
    assert _carried(*named) == []


def test_last_resort_is_the_heaviest_line() -> None:
    lines = [DishLine("broccoli", 500), DishLine("peperoni", 300), DishLine("ingwer", 20)]
    assert _carried(*lines) == ["broccoli"]


def test_many_small_lines_name_no_carrier() -> None:
    assert _carried(*[DishLine(f"zutat {i}", 100) for i in range(5)]) == []


def test_an_optional_line_never_carries() -> None:
    lines = [DishLine("rindfleisch", 600, optional=True), DishLine("broccoli", 500)]
    assert _carried(*lines) == ["broccoli"]


def test_no_amounts_no_carrier() -> None:
    assert _carried(DishLine("rindfleisch", 0), DishLine("reis", 0)) == []


class _Judge:
    """Tie-breaker that calls every line it is asked about 'supporting'."""

    def __init__(self) -> None:
        self.asked: list[str] = []

    def classify(self, _recipe: Any, names: Any) -> dict[str, str]:
        self.asked.extend(names)
        return dict.fromkeys(names, "supporting")


NAAN = {
    "title": "Naan",
    "ingredients": ["500 g Weissmehl", "150 g Joghurt", "1 TL Salz"],
    "instructions": ["Mehl, Joghurt und Salz zu einem Teig kneten.", "Fladen backen."],
}


def _role(built: dict[str, Any], name: str) -> str:
    return next(line["role"] for line in built["ingredients"] if name in line["canonical_name"])


def test_the_flour_of_a_flatbread_is_defining() -> None:
    assert _role(build_recipe_dict("", "naan", NAAN), "mehl") == "defining"


def test_a_kept_role_stands() -> None:
    built = build_recipe_dict("", "naan", NAAN, None, {"500 g Weissmehl": ["supporting"]})
    assert _role(built, "mehl") == "supporting"


def test_the_tie_breaker_may_still_disagree_on_a_borderline_line() -> None:
    raw = {
        "title": "Bibimbap",
        "ingredients": ["200 g Reis", "400 g Rindshackfleisch", "300 g Spinat", "200 g Rüebli"],
        "instructions": [
            "Reis erwärmen.",
            "Rindshackfleisch anbraten.",
            "Rindshackfleisch mit Spinat und Rüebli auf dem Reis anrichten.",
        ],
    }
    judge = _Judge()
    assert _role(build_recipe_dict("", "b", raw), "hackfleisch") == "defining"
    assert _role(build_recipe_dict("", "b", raw, judge), "hackfleisch") == "supporting"
    assert "rindshackfleisch" in judge.asked
