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


@pytest.mark.parametrize(
    "paper", ["blätter reispapier", "reispapierblätter", "reisblätter", "rice paper sheets"]
)
def test_rice_paper_carries_like_a_wrap(paper: str) -> None:
    lines = [DishLine(paper, 120), DishLine("karotte", 900), DishLine("minze", 30)]
    assert paper in _carried(*lines)


def test_a_side_starch_does_not_hide_a_thin_dough() -> None:
    cake = [DishLine("kuchenteig", 250), DishLine("linsen", 300), DishLine("karotte", 900)]
    assert _carried(*cake) == ["kuchenteig"]
    wraps = [DishLine("tortillas", 120), DishLine("reis", 250), DishLine("karotte", 900)]
    assert _carried(*wraps) == ["tortillas"]


@pytest.mark.parametrize("bread", ["naan", "fladenbrote", "chapati", "pita", "tortilla-chips"])
def test_a_flatbread_eaten_alongside_does_not_carry(bread: str) -> None:
    curry = [DishLine("pouletbrust", 500), DishLine("basmatireis", 250), DishLine("tomate", 600)]
    assert _carried(*curry, DishLine(bread, 160)) == ["pouletbrust"]


@pytest.mark.parametrize("wrap", ["weizentortillas", "wraps", "piadina", "yufkateig"])
def test_a_thin_wrap_around_the_filling_carries(wrap: str) -> None:
    filled = [DishLine("pouletbrust", 500), DishLine("tomate", 600), DishLine(wrap, 160)]
    assert _carried(*filled) == ["pouletbrust", wrap]


@pytest.mark.parametrize(
    "beans", ["grüne bohnen", "feine bohnen", "buschbohnen", "stangenbohnen", "dörrbohnen"]
)
def test_green_beans_are_a_side_vegetable(beans: str) -> None:
    roast = [DishLine("lammkeule", 1000), DishLine(beans, 600), DishLine("karotte", 200)]
    assert _carried(*roast) == ["lammkeule"]


def test_a_green_bean_is_known_by_its_written_line() -> None:
    pork = DishLine("schweinshals", 800)
    assert _carried(pork, DishLine("bohne", 600, raw="600 g Bohnen, grün")) == ["schweinshals"]
    assert _carried(pork, DishLine("bohne", 600, raw="600 g Bohnen")) == ["schweinshals", "bohne"]
    white = DishLine("weisse bohnen", 600, raw="600 g weisse Bohnen mit grünem Pfeffer")
    assert _carried(pork, white) == ["schweinshals", "weisse bohnen"]


@pytest.mark.parametrize(
    ("name", "raw"),
    [("feine weisse bohnen", "600 g feine weisse Bohnen"),
     ("borlottibohnen", "600 g Borlottibohnen, mit grünem Pfeffer"),
     ("bohne", "600 g Bohnen, weiss"),
     ("bohne", "600 g Bohnen, mit grünem Pfeffer")],
)  # fmt: skip
def test_a_dried_bean_is_no_pod_because_of_a_colour(name: str, raw: str) -> None:
    assert _carried(DishLine("schweinshals", 800), DishLine(name, 600, raw=raw)) == [
        "schweinshals",
        name,
    ]


def test_yellow_beans_behind_the_name_are_pods() -> None:
    beans = DishLine("bohne", 600, raw="600 g Bohnen (frisch, gelb)")
    assert _carried(DishLine("schweinshals", 800), beans) == ["schweinshals"]


@pytest.mark.parametrize("beans", ["kidneybohnen", "schwarze bohnen", "borlottibohnen"])
def test_dried_beans_are_a_base(beans: str) -> None:
    lines = [DishLine(beans, 400), DishLine("tomate", 600), DishLine("zwiebel", 100)]
    assert _carried(*lines) == [beans]


@pytest.mark.parametrize("flesh", ["kürbisfleisch", "fruchtfleisch"])
def test_the_flesh_of_a_fruit_is_no_meat(flesh: str) -> None:
    lines = [DishLine(flesh, 500), DishLine("reis", 300)]
    assert _carried(*lines) == ["reis"]


def test_without_any_defining_line_less_is_enough() -> None:
    lines = [DishLine("milch", 500), DishLine("haferflocken", 100), DishLine("apfel", 200)]
    assert _carried(*lines) == ["haferflocken"]
    named = [*lines[:2], DishLine("apfel", 200, defining=True)]
    assert _carried(*named) == []


def test_the_milk_around_the_oats_does_not_count() -> None:
    lines = [DishLine("milch", 500), DishLine("haferflocken", 60), DishLine("apfel", 200)]
    assert _carried(*lines) == ["haferflocken"]


def test_last_resort_is_the_heaviest_line() -> None:
    lines = [DishLine("broccoli", 500), DishLine("peperoni", 300), DishLine("ingwer", 20)]
    assert _carried(*lines) == ["broccoli"]


@pytest.mark.parametrize(
    "liquid", ["rapsöl", "frittierfett", "rotwein", "gemüsebouillon", "milch", "kokosmilch"]
)
def test_a_heavier_liquid_or_fat_gives_way_to_a_food(liquid: str) -> None:
    lines = [DishLine(liquid, 900), DishLine("kartoffel", 800), DishLine("salz", 5)]
    assert _carried(*lines) == ["kartoffel"]


def test_a_liquid_carries_when_no_food_is_heavy_enough() -> None:
    lines = [DishLine("olivenöl", 60), DishLine("weinessig", 30), DishLine("senf", 10)]
    assert _carried(*lines) == ["olivenöl"]


def test_many_small_lines_name_no_carrier() -> None:
    assert _carried(*[DishLine(f"zutat {i}", 100) for i in range(5)]) == []


def test_an_optional_line_never_carries() -> None:
    lines = [DishLine("rindfleisch", 600, ruled_out=True), DishLine("broccoli", 500)]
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

BIBIMBAP = {
    "title": "Bibimbap",
    "ingredients": ["200 g Reis", "400 g Rindshackfleisch", "300 g Spinat", "400 g Rüebli"],
    "instructions": [
        "Reis erwärmen.",
        "Rindshackfleisch anbraten.",
        "Rindshackfleisch mit Spinat und Rüebli auf dem Reis anrichten.",
    ],
}


def _role(built: dict[str, Any], name: str) -> str:
    return next(line["role"] for line in built["ingredients"] if name in line["canonical_name"])


def test_the_flour_of_a_flatbread_is_defining() -> None:
    assert _role(build_recipe_dict("", "naan", NAAN), "mehl") == "defining"


def test_a_kept_role_stands() -> None:
    built = build_recipe_dict("", "naan", NAAN, None, {"500 g Weissmehl": ["supporting"]})
    assert _role(built, "mehl") == "supporting"


def test_the_tie_breaker_may_still_disagree_on_a_borderline_line() -> None:
    judge = _Judge()
    assert _role(build_recipe_dict("", "b", BIBIMBAP), "hackfleisch") == "defining"
    assert _role(build_recipe_dict("", "b", BIBIMBAP, judge), "hackfleisch") == "supporting"
    assert "rindshackfleisch" in judge.asked


def test_a_dish_the_tie_breaker_emptied_is_built_on_the_next_food() -> None:
    judge = _Judge()
    built = build_recipe_dict("", "b", BIBIMBAP, judge)
    assert "rüebli" not in judge.asked
    assert _role(built, "hackfleisch") == "supporting"
    assert _role(built, "rüebli") == "defining"


def test_a_judged_food_is_passed_over_on_its_other_lines_too() -> None:
    twice = {
        **BIBIMBAP,
        "ingredients": [
            "400 g Rindshackfleisch", "300 g Spinat", "200 g Rüebli", "350 g Rindshackfleisch",
        ],
    }  # fmt: skip
    built = build_recipe_dict("", "b", twice, _Judge())
    minced = [i["role"] for i in built["ingredients"] if "hackfleisch" in i["canonical_name"]]
    assert "defining" not in minced
