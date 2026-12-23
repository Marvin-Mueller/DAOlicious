"""Tests for split_point.py (ADR 0076, plan split-portion stage 1)."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

import pytest

from daolicious_ingest import basics, departments, split_point

_GOLDEN = Path(__file__).parent / "fixtures" / "golden_splits.json"
_SAMPLES = Path(__file__).parent.parent / "sample_recipes"


def _golden() -> list[dict[str, Any]]:
    return json.loads(_GOLDEN.read_text(encoding="utf-8"))["recipes"]


def _splits(lines: list[dict[str, Any]], instructions: list[str]) -> dict[str, Any]:
    for line in lines:
        basics.annotate_line(line)
    return {
        line["canonical_name"]: split_point.split_point(line, lines, instructions) for line in lines
    }


@pytest.mark.parametrize("recipe", _golden(), ids=lambda r: r["title"])
def test_golden_recipe_has_no_wrong_split(recipe: dict[str, Any]) -> None:
    found = _splits(recipe["lines"], recipe["instructions"])
    for name, expected in recipe["splits"].items():
        if found[name] is not None:
            assert found[name] == expected, f"{name}: wrong split {found[name]}"


def test_golden_precision_and_recall() -> None:
    """Precision must be perfect (a wrong split changes a portion); recall is reported."""
    true_positive = false_positive = expected_count = 0
    for recipe in _golden():
        found = _splits(recipe["lines"], recipe["instructions"])
        for name, expected in recipe["splits"].items():
            expected_count += expected is not None
            if found[name] is None:
                continue
            if found[name] == expected:
                true_positive += 1
            else:
                false_positive += 1
    precision = true_positive / max(1, true_positive + false_positive)
    recall = true_positive / max(1, expected_count)
    print(f"split golden: precision={precision:.2f} recall={recall:.2f}")
    assert precision == 1.0
    assert recall >= 0.8


def _line(name: str, role: str = "Supporting", raw: str | None = None) -> dict[str, Any]:
    return {"raw": raw or name, "canonical_name": name, "role": role}


def test_defining_line_never_splits() -> None:
    lines = [_line("sahne", role="Defining")]
    steps = ["Zwiebel in Öl andünsten.", "Sahne einrühren."]
    assert split_point.split_point(lines[0], lines, steps) is None


def test_stirred_in_without_heated_base_is_no_pot_split() -> None:
    lines = [_line("sahne"), _line("quark")]
    steps = ["Quark in eine Schüssel geben.", "Sahne unterrühren."]
    assert split_point.split_point(lines[0], lines, steps) is None


def test_garnish_on_the_plate_is_a_serve_split() -> None:
    lines = [_line("schnittlauch", role="Garnish"), _line("kartoffel", role="Defining")]
    steps = ["Kartoffeln 20 Minuten kochen.", "Mit Schnittlauch garnieren."]
    assert split_point.split_point(lines[0], lines, steps) == {"step": 2, "at": "serve"}


def test_sprinkled_on_before_baking_is_a_dish_split() -> None:
    lines = [_line("mozzarella"), _line("zucchetti")]
    steps = [
        "Zucchetti in Scheiben schneiden und in die Form legen.",
        "Mozzarella darauf verteilen.",
        "20 Minuten backen.",
    ]
    assert split_point.split_point(lines[0], lines, steps) == {"step": 2, "at": "dish"}


def test_after_baking_is_not_a_dish_split() -> None:
    lines = [_line("puderzucker", role="Garnish"), _line("mehl", role="Defining")]
    steps = [
        "Mehl zu einem Teig kneten und 30 Minuten backen.",
        "Nach dem Backen mit Puderzucker bestreuen.",
    ]
    assert split_point.split_point(lines[0], lines, steps) == {"step": 2, "at": "serve"}


def test_step_index_counts_stored_steps_not_sentences() -> None:
    lines = [_line("crème fraîche"), _line("zwiebel")]
    steps = ["Zwiebel hacken. Zwiebel in Öl andünsten.", "", "Crème fraîche einrühren."]
    assert split_point.split_point(lines[0], lines, steps) == {"step": 3, "at": "pot"}


def test_basic_lines_named_late_do_not_block() -> None:
    lines = [_line("sahne"), _line("zwiebel"), _line("salz", raw="Salz")]
    steps = ["Zwiebel in Öl andünsten.", "Sahne einrühren.", "Mit Salz abschmecken."]
    assert _splits(lines, steps)["sahne"] == {"step": 2, "at": "pot"}


def test_annotate_stamps_and_clears() -> None:
    recipe = json.loads((_SAMPLES / "yellow_pasta_cremefraiche.json").read_text(encoding="utf-8"))
    departments.annotate(recipe)
    by_name = {line["canonical_name"]: line for line in recipe["ingredients"]}
    assert by_name["crème fraîche"]["split"] == {"step": 4, "at": "pot"}
    assert "split" not in by_name["teigwaren"]
    departments.annotate(recipe, split=False)
    assert all("split" not in line for line in recipe["ingredients"])


def test_annotate_is_idempotent() -> None:
    recipe = json.loads((_SAMPLES / "yellow_kartoffelstock.json").read_text(encoding="utf-8"))
    departments.annotate(recipe)
    first = json.dumps(recipe, sort_keys=True)
    departments.annotate(recipe)
    assert json.dumps(recipe, sort_keys=True) == first


@pytest.mark.parametrize("name", ["sahne und dill und petersilie", "dill und sahne und petersilie"])
def test_a_line_goes_in_with_the_first_of_its_foods(name: str) -> None:
    line = {"canonical_name": name, "raw": "", "role": "garnish"}
    whole, compound = split_point._patterns(line)
    steps = [["zwiebeln anbraten"], ["sahne einrühren"], ["mit petersilie bestreuen"]]
    found = split_point._adding_step(steps, whole, compound)
    assert found is not None
    assert found[0] == 1
