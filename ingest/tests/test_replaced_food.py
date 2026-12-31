"""Tests for lines that name the food they replace (replaced_food.py)."""

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Salami statt Poulet", "salami"),
        ("200 g Tomaten statt Zucchini", "tomate"),
        ("Parmesan statt 100 g Reis, gerieben", "parmesan"),
        ("Butter anstatt der Margarine", "butter"),
        ("Butter anstelle von pflanzlichem Öl", "butter"),
        ("Tomaten und Butter statt Öl", "tomaten und butter"),
        ("Butter statt Öl (weich)", "butter"),
    ],
)
def test_the_replaced_food_is_not_in_the_name(line: str, name: str) -> None:
    parsed = parse_ingredient(line)

    assert parsed.name == name
    assert parsed.raw == line


@pytest.mark.parametrize(
    "line",
    ["Tofu statt Poulet und Butter", "Tofu statt Poulet mit Speck", "Tofu statt Poulet oder Sahne"],
)
def test_a_food_that_joins_behind_it_stays(line: str) -> None:
    assert parse_ingredient(line).name.endswith(line.rsplit(maxsplit=1)[-1].lower())
