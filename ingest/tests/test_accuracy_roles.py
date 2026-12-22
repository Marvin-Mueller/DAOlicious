"""The accuracy gold set judges the structural roles.

Title, steps and written lines of every recipe in ``accuracy-gold.json`` run through the real
``build_recipe_dict`` without the LLM tie-breaker; the roles it assigns are compared with the
hand-set ones. The generated table ``accuracy-gold.roles.tsv`` holds precision and recall per
role and every line that differs, so a change to the heuristic, the parser or the title and
step matching shows line by line what it gained and lost. Regenerate it with

    DAO_UPDATE_GOLDEN=1 pytest tests/test_accuracy_roles.py

and read the diff: a role that got worse needs a reason in the PR.
"""

from __future__ import annotations

import json
import os
from collections import Counter
from collections.abc import Iterator
from pathlib import Path
from typing import Any, NamedTuple

import pytest

from daolicious_ingest.recipe_build import build_recipe_dict

_GOLDEN = Path(__file__).parent / ".." / ".." / "tests" / "DAOlicious.Ingest.Cli.Tests" / "Golden"
_TABLE = _GOLDEN / "accuracy-gold.roles.tsv"
_RECIPES: list[dict[str, Any]] = json.loads(
    (_GOLDEN / "accuracy-gold.json").read_text(encoding="utf-8")
)["recipes"]
_ROLES = {"d": "defining", "s": "supporting", "g": "garnish"}


class JudgedLine(NamedTuple):
    recipe: str
    written: str
    expected: str
    detected: str
    borderline: bool


class _Tiebreaker:
    """Stands in for the LLM: records what it is asked and leaves the heuristic's role."""

    def __init__(self) -> None:
        self.asked: set[str] = set()

    def classify(self, _recipe: Any, names: Any) -> dict[str, str]:
        self.asked.update(names)
        return {}


def _judge(recipe: dict[str, Any]) -> Iterator[JudgedLine]:
    gold = [line.split("|") for line in recipe["lines"]]
    tiebreaker = _Tiebreaker()
    built = build_recipe_dict(
        "",
        recipe["id"],
        {
            "title": recipe["title"],
            "source_url": "",
            "ingredients": [written for *_, written in gold],
            "instructions": recipe["steps"],
        },
        tiebreaker,
    )
    for (_, role, _, written), line in zip(gold, built["ingredients"], strict=True):
        borderline = line["canonical_name"] in tiebreaker.asked
        yield JudgedLine(recipe["id"], written, _ROLES[role], line["role"], borderline)


@pytest.fixture(scope="module")
def judged() -> list[JudgedLine]:
    return [line for recipe in _RECIPES for line in _judge(recipe)]


def _table(judged: list[JudgedLine]) -> str:
    rows = [
        "# Generated from accuracy-gold.json with build_recipe_dict, without the LLM tie-breaker.",
        "# Per role: precision, recall, right lines / detected lines / expected lines.",
    ]
    expected = Counter(line.expected for line in judged)
    detected = Counter(line.detected for line in judged)
    right = Counter(line.expected for line in judged if line.expected == line.detected)
    rows += [
        f"# {role}\t{right[role] / detected[role]:.3f}\t{right[role] / expected[role]:.3f}"
        f"\t{right[role]}/{detected[role]}/{expected[role]}"
        for role in _ROLES.values()
    ]
    rows.append("# Differences: recipe, line, expected, detected, borderline (the LLM is asked).")
    rows += [
        "\t".join(
            [
                line.recipe,
                line.written,
                line.expected,
                line.detected,
                "borderline" if line.borderline else "",
            ]
        ).rstrip()
        for line in judged
        if line.expected != line.detected
    ]
    return "\n".join(rows) + "\n"


def test_role_table_matches_heuristic(judged: list[JudgedLine]) -> None:
    expected = _table(judged)
    if os.environ.get("DAO_UPDATE_GOLDEN") == "1":
        _TABLE.write_text(expected, encoding="utf-8")
    actual = _TABLE.read_text(encoding="utf-8") if _TABLE.is_file() else ""
    assert actual == expected, (
        f"{_TABLE.name} is stale: run DAO_UPDATE_GOLDEN=1 pytest tests/test_accuracy_roles.py "
        "and read the diff"
    )


def test_a_defining_line_is_never_garnish(judged: list[JudgedLine]) -> None:
    """The worst mistake: a dish rated as if its main ingredient could be left out."""
    assert [
        line for line in judged if line.expected == "defining" and line.detected == "garnish"
    ] == []
