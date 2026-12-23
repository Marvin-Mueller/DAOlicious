"""What counts as a lost rating when a change is compared with master (scripts/rating-diff.py)."""

from __future__ import annotations

import importlib.util
from pathlib import Path
from types import ModuleType
from typing import Any

import pytest

SCRIPT = Path(__file__).resolve().parents[2] / "scripts/rating-diff.py"


@pytest.fixture(scope="module")
def tool() -> ModuleType:
    spec = importlib.util.spec_from_file_location("rating_diff", SCRIPT)
    assert spec is not None and spec.loader is not None
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def swap(**changed: Any) -> dict[str, Any]:
    return {
        "histamine": "Uncertain",
        "fresh": False,
        "lactose": "High",
        "contains": {"Egg"},
        "may": {"Soy"},
        "cooked": set(),
    } | changed


def line(**changed: Any) -> dict[str, Any]:
    return {
        "name": "tomate und lachs",
        "histamine": "Uncertain",
        "lactose": "Low",
        "contains": {"Fish"},
        "may": {"Milk"},
        "gap": ["allergens"],
        "swaps": {"Poulet": swap()},
        "forgiven": {},
    } | changed


@pytest.mark.parametrize(
    ("changed", "group"),
    [
        ({"contains": set()}, "LOST"),
        ({"histamine": "WellTolerated"}, "LOST"),
        ({"lactose": "None"}, "LOST"),
        ({"histamine": "WellTolerated", "gap": ["unknown"]}, "LOST"),
        ({"gap": []}, "GAP GONE"),
        ({"contains": set(), "may": {"Fish", "Milk"}}, "WEAKER"),
        ({"contains": set(), "may": {"Fish", "Milk"}, "swaps": {}}, "WEAKER"),
        ({"may": set()}, "WEAKER"),
        ({"forgiven": {"small dose": {"Fish"}}}, "WEAKER"),
        ({"forgiven": {"fresh": {"histamine"}}}, "LOST"),
        ({"swaps": {"Poulet": swap(contains=set())}}, "WEAKER"),
        ({"swaps": {"Poulet": swap(contains=set(), may={"Egg", "Soy"})}}, "WEAKER"),
        ({"swaps": {"Poulet": swap(may=set())}}, "WEAKER"),
        ({"swaps": {"Poulet": swap(lactose="Low")}}, "WEAKER"),
        ({"swaps": {"Poulet": swap(cooked={"Egg"})}}, "WEAKER"),
        ({"swaps": {"Poulet": swap(histamine="WellTolerated")}}, "LOST"),
        ({"swaps": {}}, "SWAP LOST"),
        ({"name": "lachs"}, "NAME LOST"),
    ],
)
def test_a_milder_line_is_reported(tool: ModuleType, changed: dict[str, Any], group: str) -> None:
    found = tool.compare(line(), line(**changed))
    assert found is not None and found[0] == group


@pytest.mark.parametrize(
    "changed",
    [
        {},
        {"histamine": "Avoid", "lactose": "High", "contains": {"Fish", "Egg"}},
        {"contains": {"Fish", "Milk"}, "may": set()},
        {"gap": ["allergens", "unknown"]},
        {"name": "tomaten und lachs"},
        {"histamine": "SomethingNew"},
        {"contains": {"Fish", "Fructose"}, "forgiven": {"small dose": {"Fructose"}}},
        {"swaps": {"Poulet": swap(contains={"Egg", "Soy"}, may=set())}},
        {"swaps": {"Poulet": swap(histamine="Avoid", contains={"Egg", "Nuts"})}},
    ],
)
def test_a_stricter_or_equal_line_is_not(tool: ModuleType, changed: dict[str, Any]) -> None:
    assert tool.compare(line(), line(**changed)) is None


@pytest.mark.parametrize(
    ("old", "new", "lost"),
    [
        ("rum und rotwein", "rotwein", ["rum"]),
        ("reis und reisnudeln", "reisnudeln", ["reis"]),
        ("ei und mehl", "mehl", ["ei"]),
        ("ei und eis", "eis", ["ei"]),
        ("kirschen", "kirsch", ["kirschen"]),
        ("tomate mit öl", "tomaten und öl", []),
    ],
)
def test_short_and_similar_names_count(
    tool: ModuleType, old: str, new: str, lost: list[str]
) -> None:
    assert tool.lost_words(old, new) == lost


def flag(**changed: Any) -> dict[str, Any]:
    return {"histamine_class": "WellTolerated", "contains": ["Fructose"]} | changed


def test_a_load_is_forgiven_only_when_every_food_with_it_is(tool: ModuleType) -> None:
    small = flag(doses={"Fructose": "small"})
    assert tool.forgiven([small]) == {"small dose": {"Fructose"}}
    assert tool.forgiven([small, flag(contains=["Egg"])]) == {"small dose": {"Fructose"}}
    assert tool.forgiven([small, flag(doses={"Fructose": "large"})]) == {}
    pollen = flag(contains=["BirchPollenFoods"], heat_labile=["BirchPollenFoods"])
    assert tool.forgiven([pollen | {"heat": "heated"}]) == {"cooked away": {"BirchPollenFoods"}}
    assert tool.forgiven([pollen | {"heat": "raw"}]) == {}
    fresh = flag(contains=[], histamine_class="Uncertain", freshness_dependent=True)
    assert tool.forgiven([fresh]) == {"fresh": {"histamine"}}
    assert tool.forgiven([fresh | {"histamine_class": "Avoid"}]) == {}


def test_a_new_histamine_load_that_is_fine_when_fresh_is_stricter(tool: ModuleType) -> None:
    new = line(histamine="Uncertain", forgiven={"fresh": {"histamine"}})
    assert tool.compare(line(histamine="WellTolerated"), new) is None


@pytest.mark.parametrize(
    "changed",
    [
        {"histamine": "WellTolerated"},
        {"forgiven": {"fresh": {"histamine"}}},
        {"swaps": {"Poulet": swap(histamine="WellTolerated")}},
        {"swaps": {"Poulet": swap(fresh=True)}},
    ],
)
def test_the_histamine_list_stays_out_of_the_output(
    tool: ModuleType, changed: dict[str, Any]
) -> None:
    assert tool.compare(line(), line(**changed)) == ("LOST", "histamine milder (gap: allergens)")
