"""A choice written "A/B", "A bzw. B" or "A (bzw. B)" joins the name as "A oder B".

Since #526 a bracket "(oder B)" is rated like a plain "A oder B" line. The same choice written
with a slash or "bzw." still kept one name ("rahm/milch") the knowledge base could only match
by its parts' words, and "Rahm (bzw. Milch)" dropped the milk as a note. Seasonings a cook
uses together ("Salz/Pfeffer") join with "und" instead, so both are rated and none is offered
as the recipe's own pick. The lines below are written for this test.
"""

from __future__ import annotations

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("200 ml Rahm/Milch", "rahm oder milch"),
        ("2 EL Öl/Butter zum Braten", "öl oder butter"),
        ("Petersilie/Koriander, gehackt", "petersilie oder koriander"),
        ("1 EL Zucker / Honig", "zucker oder honig"),
        ("250 g Joghurt/Quark/Schmand", "joghurt oder quark oder schmand"),
        ("100 g Sahne/Crème fraîche", "sahne oder crème fraîche"),
        ("Butter/Margarine (vegan)", "butter oder margarine"),
        ("200 g Rahm bzw. Milch", "rahm oder milch"),
        ("200 g Rahm (bzw. Milch)", "rahm oder milch"),
        ("200 g Rahm (alternativ Milch)", "rahm oder milch"),
    ],
)
def test_written_choice_joins_the_name(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


def test_same_name_as_the_plain_either_or_line() -> None:
    plain = parse_ingredient("200 ml Rahm oder Milch")
    for line in ("200 ml Rahm/Milch", "200 ml Rahm bzw. Milch", "200 ml Rahm (bzw. Milch)"):
        parsed = parse_ingredient(line)
        assert (parsed.amount, parsed.unit, parsed.name) == (plain.amount, plain.unit, plain.name)


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Salz/Pfeffer", "salz und pfeffer"),
        ("Salz / Pfeffer aus der Mühle", "salz und pfeffer"),
        ("Salz/Pfeffer/Muskat", "salz und pfeffer und muskat"),
    ],
)
def test_seasonings_used_together_join_with_und(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name", "unit"),
    [
        ("1 Zehe/n Knoblauch", "knoblauch", "zehe"),
        ("2 Dose/n Tomaten", "tomate", "dose"),
        ("2 Ei/er", "ei", None),
        ("2 Paprikaschote/n, rot", "paprikaschote", None),
    ],
)
def test_a_plural_ending_is_no_choice(line: str, name: str, unit: str | None) -> None:
    parsed = parse_ingredient(line)
    assert (parsed.name, parsed.unit) == (name, unit)


@pytest.mark.parametrize(
    ("line", "name"),
    [
        # A suspended compound: one word with two heads, left as before.
        ("1 l Gemüse-/Hühnerbrühe", "gemüse-/hühnerbrühe"),
        # One food in two colours or kinds: a part without a noun.
        ("rote/gelbe Paprika", "rote/gelbe paprika"),
        ("Paprikapulver, edelsüß/rosenscharf", "paprikapulver"),
        # A number is an amount, not a food.
        ("Saft von 1/2 Zitrone", "saft von 1/2 zitrone"),
        # A slash inside a note bracket stays in the dropped note.
        ("Gemüsebrühe (Instant/Paste)", "gemüsebrühe"),
        # Two equal parts and more than three parts are no choice of foods.
        ("Milch/Milch", "milch/milch"),
        ("Rahm/Milch/Wasser/Brühe", "rahm/milch/wasser/brühe"),
        # A part that names no single food.
        ("Kräuter/Getrocknet", "kräuter/getrocknet"),
        ("Rahm (bzw. mehr)", "rahm"),
    ],
)
def test_no_single_food_choice_keeps_the_name(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name
