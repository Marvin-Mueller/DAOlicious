"""The verdict golden set runs through the real Python ingest.

The C# golden test (VerdictGoldenTests) rates the ingredient lines stored in
verdicts-golden.json. For every golden recipe that has its source (``title``, ``lines``,
``instructions``, ``servings``), this test checks that those stored lines are exactly what
the ingest builds from the source today: parsing, canonical name, structural role and
cooking context (``recipe_build.build_recipe_dict`` without the optional LLM tie-breaker).
Together the two tests cover the whole path from a recipe text to the traffic light.

A diff is a changed rating for real recipes: check it by hand, then regenerate with

    DAO_UPDATE_GOLDEN=1 pytest tests/test_golden_verdicts.py

and run the C# golden test afterwards, which may now expect other verdicts.
"""

from __future__ import annotations

import json
import os
from pathlib import Path
from typing import Any

from daolicious_ingest.recipe_build import build_recipe_dict

_GOLDEN = (
    Path(__file__).parent
    / ".."
    / ".."
    / "tests"
    / "DAOlicious.Ingest.Cli.Tests"
    / "Golden"
    / "verdicts-golden.json"
)


def _number(value: Any) -> Any:
    """Whole amounts as integers, as the C# side writes them (800, not 800.0)."""
    return int(value) if isinstance(value, float) and value.is_integer() else value


def _ingest(recipe: dict[str, Any]) -> list[dict[str, Any]]:
    built = build_recipe_dict(
        "https://example.org/golden",
        recipe["id"],
        {
            "title": recipe["title"],
            "ingredients": recipe["lines"],
            "instructions": recipe["instructions"],
            "servings": recipe.get("servings"),
        },
    )
    return [{**line, "amount": _number(line["amount"])} for line in built["ingredients"]]


def _sourced(golden: dict[str, Any]) -> list[dict[str, Any]]:
    return [r for r in golden["recipes"] if "lines" in r]


def test_golden_set_has_recipes_with_their_source() -> None:
    golden = json.loads(_GOLDEN.read_text(encoding="utf-8"))
    assert len(_sourced(golden)) >= 30


def test_stored_lines_match_the_ingest() -> None:
    golden = json.loads(_GOLDEN.read_text(encoding="utf-8"))
    differences = []
    for recipe in _sourced(golden):
        built = _ingest(recipe)
        if built != recipe.get("ingredients"):
            differences.append(recipe["id"])
            recipe["ingredients"] = built

    if differences and os.environ.get("DAO_UPDATE_GOLDEN") == "1":
        text = json.dumps(golden, ensure_ascii=False, indent=2)
        _GOLDEN.write_text(text + "\n", encoding="utf-8")
        return

    assert not differences, (
        "verdicts-golden.json no longer matches the ingest for: "
        + ", ".join(differences)
        + ". Check by hand, then run DAO_UPDATE_GOLDEN=1 pytest tests/test_golden_verdicts.py"
    )
