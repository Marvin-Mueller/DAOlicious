"""A bracketed alternative "(oder B)" joins the name as "A oder B".

Since #499 the knowledge base rates both alternatives of an "A oder B" line, so neither one
hides a flag. "200 g Rahm (oder Milch)" said the same in brackets, but the bracket was dropped
as a note and only the cream was rated. The lines below are written for this test.
"""

from __future__ import annotations

import pytest

from daolicious_ingest.cooking_context import detect_context
from daolicious_ingest.heat_state import HEATED, detect_heat
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.structural_role import build_ingredient_signals


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("200 g Rahm (oder Milch)", "rahm oder milch"),
        ("1 EL Butter (oder Margarine)", "butter oder margarine"),
        ("100 g Schmand (oder saure Sahne)", "schmand oder saure sahne"),
        ("2 Tomaten (oder Gurken)", "tomate oder gurken"),
        ("Petersilie (oder Koriander), gehackt", "petersilie oder koriander"),
        ("1 dl Rahm ( Oder Milch )", "rahm oder milch"),
    ],
)
def test_bracketed_alternative_joins_the_name(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


def test_same_name_as_the_plain_either_or_line() -> None:
    assert (
        parse_ingredient("200 g Rahm (oder Milch)").name
        == parse_ingredient("200 g Rahm oder Milch").name
    )


def test_the_alternatives_own_amount_is_dropped() -> None:
    parsed = parse_ingredient("1 Zitrone (oder 2 Limetten)")
    assert parsed.name == "zitrone oder limetten"
    assert parsed.amount == 1.0


def test_amount_unit_and_raw_stay_the_first_alternatives() -> None:
    parsed = parse_ingredient("200 g Rahm (oder Milch)")
    assert (parsed.amount, parsed.unit, parsed.raw) == (200.0, "g", "200 g Rahm (oder Milch)")


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("3 Eier (oder mehr)", "ei"),
        ("1 Prise Salz (oder nach Belieben)", "salz"),
        ("Basilikum (oder ähnliches)", "basilikum"),
        ("200 g Mehl (oder Mehl)", "mehl"),
        ("1 dl Weisswein (oder Bouillon oder Wasser)", "weisswein"),
        ("2 EL Öl (Raps- oder Sonnenblumenöl)", "öl"),
        ("2 Zwiebeln (gehackt)", "zwiebel"),
        ("400 g Hackfleisch (oder vegane Alternative)", "hackfleisch"),
        ("200 g Mehl (oder glutenfreie Mischung)", "mehl"),
        ("1 Bund Petersilie (oder getrocknet)", "petersilie"),
        ("300 g Spinat (oder tiefgekühlt)", "spinat"),
        ("300 g Erbsen (oder TK)", "erbse"),
        ("400 g Tomaten (oder aus der Dose)", "tomate"),
        ("Salz (oder 1 Prise mehr)", "salz"),
    ],
)
def test_brackets_that_name_no_single_food_stay_a_note(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


def test_two_alternative_brackets_are_left_as_notes() -> None:
    assert parse_ingredient("200 g Rahm (oder Milch) (oder Wasser)").name == "rahm"


def test_a_sentence_in_brackets_is_no_alternative() -> None:
    assert parse_ingredient("1 Zwiebel (oder eine kleine rote Zwiebel)").name == "zwiebel"


# Role, context and heat look for the food in the title and the steps. The joined name
# "tomate oder peperoni" never appears there, so every alternative counts as a mention.
_SHAKSHUKA_STEPS = [
    "Zwiebeln in Öl andünsten.",
    "Die Tomaten dazugeben und 10 Minuten köcheln lassen.",
    "Eier hineinschlagen und stocken lassen.",
]


def test_any_alternative_counts_as_a_step_mention() -> None:
    parsed = parse_ingredient("800 g Tomaten (oder Peperoni)")
    text = " ".join(_SHAKSHUKA_STEPS).lower()
    signals = build_ingredient_signals(parsed, 1, 4, 1000.0, "Shakshuka", text)
    assert signals.step_mention_ratio > 0


def test_any_alternative_counts_as_a_title_mention() -> None:
    parsed = parse_ingredient("800 g Peperoni (oder Tomaten)")
    signals = build_ingredient_signals(parsed, 1, 4, 1000.0, "Tomatensuppe", "")
    assert signals.in_title


def test_any_alternative_counts_for_heat() -> None:
    parsed = parse_ingredient("800 g Peperoni (oder Tomaten)")
    context = detect_context(parsed.raw, parsed.name, _SHAKSHUKA_STEPS)
    assert detect_heat(parsed.raw, parsed.name, context, _SHAKSHUKA_STEPS) == HEATED


def test_any_alternative_counts_for_the_cooking_context() -> None:
    steps = ["Die Zucchini in Scheiben schneiden und im Ofen backen."]
    parsed = parse_ingredient("2 Peperoni (oder Zucchini)")
    single = detect_context("2 Zucchini", "zucchini", steps)
    assert single != "any"
    assert detect_context(parsed.raw, parsed.name, steps) == single
