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


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Tofu statt sahne ersatzweise Butter", "tofu statt sahne oder butter"),
        ("Tofu statt sahne wahlweise butter", "tofu statt sahne oder butter"),
        ("tofu statt sahne inklusive eier", "tofu statt sahne mit eier"),
        ("salami statt poulet", "salami"),
    ],
)
def test_small_letters_hide_no_joining_word(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "kept"),
    [
        # Only a state in front: the food behind "statt" is meant on both sides.
        ("griechischer statt normaler Joghurt", "joghurt"),
        ("Dunkle statt helle Schokolade", "schokolade"),
        ("gesalzene anstatt ungesalzene Erdnüsse", "erdnüsse"),
        ("getrocknete statt frische Tomaten", "tomate"),
        ("Reifer statt junger Gouda", "gouda"),
        ("rohe anstelle von gekochten Eiern", "eiern"),
        ("Geräucherter statt frischer Lachs", "lachs"),
        # Only a part of a word.
        ("Vollmilch- statt Zartbitterschokolade", "schokolade"),
        ("Vollmilch statt Zartbitterschokolade", "schokolade"),
        ("Hafer- statt Kuhmilch", "milch"),
        ("Cherry- statt Fleischtomaten", "tomate"),
        # Only an amount.
        ("200 g statt 250 g Butter", "butter"),
        ("2 statt 3 Eier", "ei"),
        ("1 EL statt 2 EL Sojasauce", "sojasauce"),
        ("1 Dose statt frische Tomaten", "tomate"),
        ("2 grosse statt 3 kleine Eier", "ei"),
    ],
)
def test_a_line_without_a_food_in_front_keeps_the_one_behind(line: str, kept: str) -> None:
    assert kept in parse_ingredient(line).name
