"""Amounts with their units for the structural role (backlog `role-amount-units`).

The relative amount used to divide raw numbers, so "7 dl Bouillon" counted 7 against
"300 g Reis" and big lines became garnish (accuracy audit). The golden roles
in ``fixtures/golden_roles.json`` are own short recipes modelled on the audit's wrong
lines: names, amounts and roles only.
"""

from __future__ import annotations

import json
from pathlib import Path

import pytest

from daolicious_ingest.amount_and_unit import UNIT_PATTERNS
from daolicious_ingest.amount_units import (
    GRAMS_PER_UNIT,
    PIECE_GRAMS,
    line_grams,
    total_grams,
)
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.recipe_build import build_recipe_dict

_GOLDEN = json.loads((Path(__file__).parent / "fixtures" / "golden_roles.json").read_text("utf-8"))


@pytest.mark.parametrize(
    ("line", "grams"),
    [
        ("300 g Reis", 300.0),
        ("1.5 kg Kartoffeln", 1500.0),
        ("7 dl Bouillon", 700.0),
        ("2 cl Kirsch", 20.0),
        ("250 ml Milch", 250.0),
        ("1 l Gemüsebrühe", 1000.0),
        ("2 EL Olivenöl", 30.0),
        ("1 TL Senf", 5.0),
        ("1 Prise Muskat", 0.5),
        ("2 Zwiebeln", 2 * PIECE_GRAMS),
        ("3 Eier", 180.0),
        ("2 Knoblauchzehen", 10.0),
        ("1 Dose Tomaten", 400.0),
        ("Salz", 0.0),
        ("1 l Wasser", 0.0),
        ("2 dl heißes Wasser", 0.0),
        ("200 ml lauwarmes Wasser", 0.0),
        ("3 Eiweiß", 105.0),
        ("3 Eiweisse", 105.0),
        ("2 Eigelbe", 40.0),
        ("4 Stk. Eier", 240.0),
        ("10 Pfefferkörner", 1.0),
        ("10 schwarze Pfefferkörner", 1.0),
        ("4 Gewürznelken", 0.4),
        ("2 Lorbeerblätter", 0.4),
        ("1 Zimtstange", 3.0),
        ("2 Päckchen Vanillezucker", 20.0),
        ("1 Päckchen Backpulver", 10.0),
        ("1 Päckli Bourbon-Vanillezucker", 10.0),
        ("1 Briefchen Safran", 10.0),
        ("1 Packung Blätterteig", 200.0),
        ("1 Kistchen Erdbeeren", 250.0),
        ("1 Schälchen Himbeeren", 250.0),
        ("2 Stk. Peperoni", 200.0),
    ],
)
def test_line_grams(line: str, grams: float) -> None:
    assert line_grams(parse_ingredient(line)) == pytest.approx(grams)


def test_every_parsed_unit_has_a_weight() -> None:
    """A new unit pattern needs a weight here, else it silently counts as a piece."""
    units = {canonical for _, canonical in UNIT_PATTERNS}
    assert units <= GRAMS_PER_UNIT.keys(), sorted(units - GRAMS_PER_UNIT.keys())


def test_total_grams_never_zero() -> None:
    assert total_grams([parse_ingredient("Salz"), parse_ingredient("Pfeffer")]) == 1.0
    assert (
        total_grams([parse_ingredient("7 dl Bouillon"), parse_ingredient("300 g Reis")]) == 1000.0
    )


@pytest.mark.parametrize("recipe", _GOLDEN["recipes"], ids=lambda r: r["title"])
def test_golden_roles(recipe: dict) -> None:
    built = build_recipe_dict(
        "https://example.org/golden-roles",
        "golden-roles",
        {
            "title": recipe["title"],
            "ingredients": recipe["lines"],
            "instructions": recipe["instructions"],
        },
    )
    roles = {i["canonical_name"]: i["role"] for i in built["ingredients"]}
    for name in recipe["not_garnish"]:
        assert roles[name] != "garnish", (name, roles)
    for name in recipe["garnish"]:
        assert roles[name] == "garnish", (name, roles)
    for name in recipe.get("supporting", []):
        assert roles[name] == "supporting", (name, roles)
    for name in recipe.get("not_defining", []):
        assert roles[name] != "defining", (name, roles)


@pytest.mark.parametrize(
    ("line", "grams"),
    [
        ("1 l Wasser, Salz", 0.0),
        ("3 Eier, Salz", 180.0),
        ("2 Knoblauchzehen, Zwiebel", 10.0),
        ("1 Pck. Vanillezucker, Zimt", 10.0),
        ("1 Zwiebel, Eier", 100.0),
        # "und" shares the amount, so the water does not hide the milk.
        ("2 dl Wasser und Milch", 200.0),
    ],
)
def test_the_amount_belongs_to_the_first_food(line: str, grams: float) -> None:
    assert line_grams(parse_ingredient(line)) == pytest.approx(grams)
