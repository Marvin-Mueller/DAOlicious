"""Tests for names joined by "samt", "ersatzweise" and their like (plain_joiners.py)."""

from __future__ import annotations

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient


@pytest.mark.parametrize(
    "word",
    ["samt", "mitsamt", "nebst", "inkl.", "inkl", "inklusive", "einschliesslich", "zzgl."],
)
def test_words_that_add_a_food_read_as_mit(word: str) -> None:
    assert parse_ingredient(f"200 g Tomaten {word} Butter").name == "tomaten mit butter"


@pytest.mark.parametrize(
    "word",
    [
        "ersatzweise",
        "alternativ",
        "alternativ:",
        "wahlweise",
        "wahlweise auch",
        "notfalls",
        "resp.",
    ],
)
def test_words_that_offer_another_food_read_as_oder(word: str) -> None:
    assert parse_ingredient(f"200 g Tomaten {word} Butter").name == "tomaten oder butter"


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("tomaten samt butter", "tomaten mit butter"),
        ("1,5 kg Tomaten (gehackt) samt Butter", "tomaten mit butter"),
        # The second food loses its own amount.
        ("200 g Tomaten samt 100 g Butter", "tomaten und butter"),
        ("200 g Tomaten ersatzweise 100 g Butter", "tomaten oder butter"),
        # A strength is no amount.
        ("Schokolade inkl. 70 % Kakao", "schokolade mit 70 % kakao"),
        # What is behind a comma would read as a note on the first food.
        ("Zitrone, gehackt samt Sahne", "zitrone und sahne"),
        ("Kartoffeln, geschält ersatzweise Tomaten", "kartoffel und tomate"),
        # An "ohne" ends where a food is added.
        ("Brot ohne Hefe samt 100 g Lachs", "brot ohne hefe mit 100 g lachs"),
        ("Reis (oder Tomaten samt Butter)", "reis oder tomaten mit butter"),
        ("Tomaten bzw. Butter ersatzweise Öl", "tomate oder butter oder öl"),
        ("Brot wahlweise Garnelen/Öl", "brot oder garnele oder öl"),
    ],
)
def test_every_food_stays_in_the_name(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Tomaten wahlweise mit Butter", "tomaten mit butter"),
        ("Tomaten ersatzweise aus der Dose", "tomaten aus der dose"),
        ("Tomaten wahlweise in Scheiben", "tomate"),
    ],
)
def test_a_choice_of_how_the_food_is_reads_as_done(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    "line",
    [
        "Butter wahlweise vegan",
        "Butter wahlweise vegan, gewürfelt",
        "Lachs wahlweise frisch oder geräuchert",
        "Käse wahlweise ohne Speck",
        "Petersilie ersatzweise TK",
        "Eier wahlweise Grösse M",
        "Tomaten oder alternativ Butter",
        "Alternativ Butter",
        "Tomaten ersatzweise",
    ],
)
def test_a_word_that_joins_no_two_foods_stays(line: str) -> None:
    assert parse_ingredient(line).name == line.split(",", maxsplit=1)[0].lower()
