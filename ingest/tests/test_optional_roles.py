"""Optional lines, broth prefixes and big late lines (Chefkoch audit 2026-12-20).

An optional line never carries the dish, the front of a broth compound does not match a
title that names that food, and a measured 100 g or more is never garnish. The whole-recipe cases
are in ``fixtures/golden_roles.json``.
"""

from __future__ import annotations

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.structural_role import (
    IngredientSignals,
    assign_role,
    build_ingredient_signals,
    clamp_role,
    ingredient_matches_title,
    is_borderline,
    is_optional,
)
from daolicious_ingest.title_match import is_soup_base


@pytest.mark.parametrize(
    "line",
    [
        "evtl. Senf (oder Salatkräuter)",
        "Eventuell 1 Prise Zucker",
        "nach Belieben Chiliflocken",
        "n. B. Petersilie",
        "Kresse (optional)",
        "100 g Speck, nach Belieben",
        "Schnittlauch, optional",
        "Optional: 50 g Pinienkerne",
        "wer mag, Knoblauch",
        "Chili nach Belieben",
        "Salz und Pfeffer nach Belieben",
        "Speck (wer mag)",
        "1 Prise Chili, wer mag",
    ],
)
def test_optional_lines(line: str) -> None:
    assert is_optional(line)


@pytest.mark.parametrize(
    "line",
    ["200 g Käse, gerieben", "Salz und Pfeffer", "1 Beliebige Sorte Nudeln", "2 Eventualitäten"],
)
def test_plain_lines_are_not_optional(line: str) -> None:
    assert not is_optional(line)


def _signals(**kw: object) -> IngredientSignals:
    base: dict[str, object] = {
        "position_index": 0,
        "total_ingredients": 6,
        "relative_amount": 0.6,
        "in_title": False,
        "step_mention_ratio": 0.8,
    }
    return IngredientSignals(**(base | kw))  # type: ignore[arg-type]


def test_optional_line_is_at_most_supporting() -> None:
    assert assign_role(_signals()) == "defining"
    assert assign_role(_signals(optional=True)) == "supporting"
    assert assign_role(_signals(optional=True, in_title=True)) == "supporting"
    assert assign_role(_signals(optional=True, soup_base=True)) == "supporting"


def test_optional_line_is_never_borderline() -> None:
    near = _signals(relative_amount=0.3, step_mention_ratio=0.6)
    assert is_borderline(near)
    assert not is_borderline(_signals(relative_amount=0.3, step_mention_ratio=0.6, optional=True))


def test_big_late_line_is_never_garnish() -> None:
    late = {"position_index": 5, "relative_amount": 0.08, "step_mention_ratio": 0.0}
    assert assign_role(_signals(**late, grams=99.0)) == "garnish"
    assert assign_role(_signals(**late, grams=100.0)) == "supporting"
    assert assign_role(_signals(**late, grams=100.0, optional=True)) == "garnish"


def test_llm_answer_keeps_the_floor() -> None:
    measured = _signals(grams=200.0)
    assert clamp_role("garnish", measured) == "supporting"
    assert clamp_role("defining", measured) == "defining"
    assert clamp_role("garnish", _signals(grams=200.0, optional=True)) == "garnish"
    assert clamp_role("garnish", _signals(grams=50.0)) == "garnish"


@pytest.mark.parametrize("line", ["1 Zitrone", "1 Kistchen Kresse", "1 Glas Kapern"])
def test_counted_lines_get_no_floor(line: str) -> None:
    parsed = parse_ingredient(line)
    signals = build_ingredient_signals(parsed, 9, 10, 2000.0, "Gemüselasagne", "", [parsed.name])
    assert signals.grams == 0.0
    assert assign_role(signals) == "garnish"


@pytest.mark.parametrize(
    ("name", "title", "expected"),
    [
        ("gemüsebrühe", "Gemüselasagne", False),
        ("hühnerbouillon", "Hühnercurry", False),
        ("rindsfond", "Rindsragout", False),
        ("gemüsebrühpulver", "Gemüselasagne", False),
        ("hühnerbrühwürfel", "Hühnercurry", False),
        ("hühnerbrühe", "Hühnerbrühsuppe", True),
        ("gemüsebrühe", "Gemüsebrühe mit Einlage", True),
        ("erdbeere", "Erdbeer-Holunderblüten-Marmelade", True),
        ("schokoladenfondant", "Schokoladenkuchen", True),
        ("käsefondue", "Käsefondue-Brot", True),
    ],
)
def test_broth_prefix_needs_the_broth_word(name: str, title: str, expected: bool) -> None:
    assert ingredient_matches_title(name, title) is expected


@pytest.mark.parametrize(
    ("name", "title", "expected"),
    [
        ("hühnerbrühwürfel", "Hühnersuppe", True),
        ("gemüsebrühpulver", "Gemüsesuppe", True),
        ("gemüsebrühe", "Linseneintopf", True),
        ("gemüsebrühpulver", "Gemüselasagne", False),
        ("schokoladenfondant", "Schokoladensuppe", False),
    ],
)
def test_broth_powder_and_cubes_carry_a_soup(name: str, title: str, expected: bool) -> None:
    assert is_soup_base(name, title) is expected


@pytest.mark.parametrize("fruit", ["Klementinen", "Clementinen", "Mandarinen"])
@pytest.mark.parametrize("dish", ["kuchen", "marmelade", "-Tiramisu"])
def test_citrus_in_the_title_carries_the_dish(fruit: str, dish: str) -> None:
    lines = ["250 g Mehl", "200 g Zucker", "3 Eier", f"4 {fruit}"]
    parsed = [parse_ingredient(line) for line in lines]
    signals = build_ingredient_signals(
        parsed[3], 3, 4, 450.0, fruit + dish, f"{fruit} schälen und unterheben."
    )
    assert signals.in_title
    assert assign_role(signals) == "defining"
