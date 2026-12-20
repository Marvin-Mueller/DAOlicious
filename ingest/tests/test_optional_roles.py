"""Optional lines, broth prefixes and big late lines (Chefkoch audit 2026-12-20).

An optional line never carries the dish, the front of a broth compound does not match a
title that names that food, and 100 g or more is never garnish. The whole-recipe cases
are in ``fixtures/golden_roles.json``.
"""

from __future__ import annotations

import pytest

from daolicious_ingest.structural_role import (
    IngredientSignals,
    assign_role,
    ingredient_matches_title,
    is_borderline,
    is_optional,
)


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


@pytest.mark.parametrize(
    ("name", "title", "expected"),
    [
        ("gemüsebrühe", "Gemüselasagne", False),
        ("hühnerbouillon", "Hühnercurry", False),
        ("rindsfond", "Rindsragout", False),
        ("hühnerbrühe", "Hühnerbrühsuppe", True),
        ("gemüsebrühe", "Gemüsebrühe mit Einlage", True),
        ("erdbeere", "Erdbeer-Holunderblüten-Marmelade", True),
    ],
)
def test_broth_prefix_needs_the_broth_word(name: str, title: str, expected: bool) -> None:
    assert ingredient_matches_title(name, title) is expected
