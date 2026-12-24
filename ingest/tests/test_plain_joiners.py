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
        # The word says that this is only an offer.
        "Brot wahlweise aus glutenfreiem Mehl",
        "Nudeln alternativ aus glutenfreiem Mehl",
        "Joghurt wahlweise aus laktosefreier Milch",
        "Kuchen wahlweise mit glutenfreiem Mehl",
        "Lasagne wahlweise in veganer Sauce",
        "Joghurt alternativ vom Sojadrink",
        "Nudeln wahlweise aus Reismehl",
        # A state of the first food, with one more food behind it.
        "Eier wahlweise gekocht oder Tofu",
        "Eier wahlweise gekocht/roh",
        "Mehl wahlweise glutenfrei oder Stärke",
        "Butter wahlweise vegan und Milch",
    ],
)
def test_a_word_that_joins_no_two_foods_stays(line: str) -> None:
    assert parse_ingredient(line).name == line.split(",", maxsplit=1)[0].lower()


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("200 g wahlweise Tomaten oder Butter", "wahlweise tomaten oder butter"),
        ("1 EL wahlweise Butter oder Öl", "wahlweise butter oder öl"),
        ("1 Dose wahlweise Tomaten oder Mais", "wahlweise tomaten oder mais"),
        ("1 dose wahlweise tomaten oder mais", "dose wahlweise tomaten oder mais"),
        ("200 g alternativ Tomaten", "alternativ tomaten"),
        ("Reis und 100 g wahlweise Tomaten oder Butter", "reis und wahlweise tomaten oder butter"),
        ("200 g samt Butter", "samt butter"),
        # A pack behind a food is no amount in front of one.
        ("Tomaten in Dosen ersatzweise Butter", "tomaten in dosen oder butter"),
    ],
)
def test_an_amount_is_no_food_in_front(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        # More parts than a slash is read for.
        (
            "Tomaten/Butter/Lachs ersatzweise Sellerie",
            "tomaten oder butter oder lachs oder sellerie",
        ),
        (
            "Tomaten bzw. Spinat bzw. Lachs ersatzweise Butter",
            "tomaten oder spinat oder lachs oder butter",
        ),
        (
            "Tomaten ersatzweise Spinat/Lachs/Butter",
            "tomaten oder spinat oder lachs oder butter",
        ),
        ("Tomaten ersatzweise Spinat/Lachs/Butter/Senf", "tomaten oder spinat/lachs/butter/senf"),
        # A part without a noun.
        ("Tomaten ersatzweise rote/gelbe Paprika", "tomaten oder rote/gelbe paprika"),
        (
            "Tomaten/Butter ersatzweise rote/gelbe Paprika",
            "tomaten oder butter oder rote/gelbe paprika",
        ),
        ("tomaten ersatzweise rote/gelbe paprika", "tomaten oder rote/gelbe paprika"),
        # A part with a number.
        ("Tomaten ersatzweise 1 Paprika/Butter", "tomaten oder paprika oder butter"),
        ("Tomaten/Spinat ersatzweise 2 % Milch", "tomaten oder spinat oder 2 % milch"),
        # Typed without capitals.
        ("tomaten/butter ersatzweise lachs", "tomaten oder butter oder lachs"),
        # Next to a comma or a bracket.
        (
            "Tomaten/Butter ersatzweise Senf (oder Lachs)",
            "tomaten oder butter oder senf oder lachs",
        ),
        ("Salz, Tomaten/Butter ersatzweise Lachs", "salz und tomate und butter und lachs"),
    ],
)
def test_foods_behind_a_slash_stay_split(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name
