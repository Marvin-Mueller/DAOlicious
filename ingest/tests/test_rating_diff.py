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
        "swaps": {"Poulet"},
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
        ({"contains": set(), "may": {"Fish", "Milk"}, "swaps": set()}, "WEAKER"),
        ({"may": set()}, "WEAKER"),
        ({"swaps": set()}, "SWAP LOST"),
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


def test_histamine_classes_stay_out_of_the_output(tool: ModuleType) -> None:
    found = tool.compare(line(histamine="Avoid"), line(histamine="WellTolerated", gap=[]))
    assert found is not None
    assert not any(name in found[1] for name in tool.HISTAMINE)
