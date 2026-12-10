"""A bracketed alternative "(oder B)" joins the name as "A oder B".

Since #499 the knowledge base rates both alternatives of an "A oder B" line, so neither one
hides a flag. "200 g Rahm (oder Milch)" said the same in brackets, but the bracket was dropped
as a note and only the cream was rated. The lines below are written for this test.
"""

from __future__ import annotations

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient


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
    ],
)
def test_brackets_that_name_no_single_food_stay_a_note(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


def test_two_alternative_brackets_are_left_as_notes() -> None:
    assert parse_ingredient("200 g Rahm (oder Milch) (oder Wasser)").name == "rahm"


def test_a_sentence_in_brackets_is_no_alternative() -> None:
    assert parse_ingredient("1 Zwiebel (oder eine kleine rote Zwiebel)").name == "zwiebel"
