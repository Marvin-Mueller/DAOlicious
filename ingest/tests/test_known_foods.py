"""Which words the public knowledge data knows as a food, and lists of two foods that need it."""

from __future__ import annotations

from pathlib import Path

import pytest

from daolicious_ingest.known_foods import DATA_DIR, is_known_food
from daolicious_ingest.parse_ingredients import parse_ingredient

REPO = Path(__file__).parents[2]


@pytest.mark.parametrize(
    "food",
    [
        "Kimchi",
        "Misopaste",
        "Prosciutto",
        "Landjäger",
        "Gorgonzola",
        "Cornichons",
        "Tomatenpüree",
        "Crème fraîche",
    ],
)
def test_knows_the_foods_of_the_knowledge_base(food: str) -> None:
    assert is_known_food(food)


@pytest.mark.parametrize(
    "word",
    [
        "Bintje",
        "Zimmertemperatur",
        "mehligkochend",
        "baumnussgross",
        "goldbraungebraten",
        "Konserve",
        "Fett entfernt",
        "Kochwasser aufheben",
        "",
    ],
)
def test_a_note_is_no_food(word: str) -> None:
    assert not is_known_food(word)


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Reis, Kimchi", "reis und kimchi"),
        ("Reis, 50 g Gorgonzola", "reis und gorgonzola"),
        ("reis, sauerkraut", "reis und sauerkraut"),
        ("Reis; Mandelmus", "reis und mandelmus"),
        ("Reis, oder Kimchi", "reis oder kimchi"),
        # A mince is rated by itself, a cut is the meat in front.
        ("Rindfleisch, Gehacktes", "rindfleisch und gehacktes"),
    ],
)
def test_a_second_food_without_a_department_is_kept(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Kartoffeln, Bintje", "kartoffel"),
        ("Butter, baumnussgross", "butter"),
        ("Joghurt, rahmig", "joghurt"),
        ("joghurt, rahmig", "joghurt"),
        ("Tomaten, Konserve", "tomate"),
        ("Rindfleisch, Tafelspitz", "rindfleisch"),
        ("Rindfleisch, Fett entfernt", "rindfleisch"),
        ("Käse, Rahmstufe", "käse"),
    ],
)
def test_a_note_stays_with_its_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


def test_the_image_carries_the_knowledge_data() -> None:
    folder = DATA_DIR.relative_to(REPO).as_posix()
    assert f"COPY {folder}/ {folder}/" in (REPO / "Dockerfile").read_text(encoding="utf-8")
