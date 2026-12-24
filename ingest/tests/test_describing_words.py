"""Words that say how a food is are no food of their own, and a beer named by its colour is one."""

from __future__ import annotations

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("2 säuerliche, feste Äpfel", "feste äpfel"),
        ("säuerliche, reife kirschen, mehl", "reife kirschen und mehl"),
        ("entrindetes, gewürfeltes Toastbrot", "gewürfeltes toastbrot"),
        ("altbackenes, gewürfeltes Brot", "gewürfeltes brot"),
        ("butter, zimmertemperatur, mehl", "butter und mehl"),
        ("Butter, Zimmertemperatur, Mehl", "butter und mehl"),
        ("butter, raumtemperatur, eier", "butter und ei"),
        ("brot, altbacken, milch", "brot und milch"),
        ("knoblauch, durchgepresst, butter", "knoblauch und butter"),
        ("zwiebeln, geachtelt, speck", "zwiebel und speck"),
        # Typed small, the comma rule would name the line after its adjective.
        ("säuerliche, feste äpfel", "feste äpfel"),
        ("reife, eingelegte gurken", "eingelegte gurken"),
        # Dried tomatoes are an entry of their own, whoever dried them.
        ("tomaten, sonnengetrocknet, mehl", "getrocknete tomaten und mehl"),
        ("Tomaten, sonnengetrocknet", "getrocknete tomaten"),
        ("Rindfleisch, sonnengetrocknet, Salz", "getrocknetes rindfleisch und salz"),
        # "-es" without a noun can be meat.
        ("Gehacktes, Zwiebeln", "gehacktes und zwiebel"),
    ],
)
def test_describing_words_are_no_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "word"),
    [
        ("rindfleisch, sonnengetrocknet, salz", "sonnengetrocknet"),
        ("sonnengetrocknete, zarte fische, salz", "sonnengetrocknete"),
        ("geräucherte, feine forelle", "geräucherte"),
        ("kleine, feste gurken, eingelegt in essig", "kleine"),
    ],
)
def test_a_way_of_keeping_food_never_goes_silently(line: str, word: str) -> None:
    assert word in parse_ingredient(line).name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("1 Flasche Helles", "helles bier"),
        ("1 Flasche Helles, Zwiebeln", "helles bier und zwiebel"),
        ("1 flasche helles, zwiebeln", "helles bier und zwiebel"),
        ("Zwiebeln, 1 Flasche Dunkles", "zwiebel und dunkles bier"),
        ("Zwiebeln und 5 dl Helles", "zwiebeln und helles bier"),
        ("3 dl Helles oder Bouillon", "helles bier oder bouillon"),
        ("Helles zum Ablöschen", "helles bier"),
        ("Münchner Helles", "münchner helles bier"),
        ("Brot, 1 Flasche Helles, Butter", "brot und helles bier und butter"),
        ("1 Flasche helles Bier", "helles bier"),
    ],
)
def test_a_beer_named_by_its_colour_is_a_beer(line: str, name: str) -> None:
    parsed = parse_ingredient(line)
    assert parsed.name == name
    assert parsed.raw == line


@pytest.mark.parametrize(
    "line",
    [
        "Mehl, helles",
        "Mehl, Helles",
        "mehl type 550, helles, salz",
        "Helles, feines Mehl",
        "Helles oder dunkles Mehl",
        "helles, dunkles Brot",
        "Sesammus (helles)",
        "1 Glas helles, cremiges Sesammus",
        "2 EL helles Sesammus",
    ],
)
def test_a_colour_of_another_food_is_no_beer(line: str) -> None:
    assert "bier" not in parse_ingredient(line).name
