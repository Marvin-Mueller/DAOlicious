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


def line(**changed: Any) -> dict[str, Any]:
    return {
        "name": "tomate und lachs",
        "histamine": "Uncertain",
        "lactose": "Low",
        "contains": {"Fish"},
        "may": {"Milk"},
        "gap": ["allergens"],
        "swaps": {"Poulet": {"Egg"}},
        "relaxes": set(),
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
        ({"relaxes": {"fine when fresh"}}, "WEAKER"),
        ({"swaps": {"Poulet": set()}}, "WEAKER"),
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
        ("tomate mit öl", "tomaten und öl", []),
    ],
)
def test_short_and_similar_names_count(
    tool: ModuleType, old: str, new: str, lost: list[str]
) -> None:
    assert tool.lost_words(old, new) == lost


def test_what_forgives_a_load_is_read_from_the_flags(tool: ModuleType) -> None:
    flag = {
        "freshness_dependent": True,
        "doses": {"Fructose": "small", "Sorbitol": "large"},
        "heat": "heated",
        "heat_labile": ["BirchPollenFoods"],
    }
    assert tool.relaxing(flag) == [
        "fine when fresh",
        "small dose of Fructose",
        "BirchPollenFoods cooked away",
    ]
    assert tool.relaxing(flag | {"heat": "raw", "doses": None, "freshness_dependent": False}) == []


def test_histamine_classes_stay_out_of_the_output(tool: ModuleType) -> None:
    found = tool.compare(line(histamine="Avoid"), line(histamine="WellTolerated", gap=[]))
    assert found is not None
    assert not any(name in found[1] for name in tool.HISTAMINE)
