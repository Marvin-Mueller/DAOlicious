"""Foods joined by "+", "sowie", "plus" or "u." are read like an "und" line.

Joined that way, a line was one unknown name rated by its last word alone, so the tomatoes of
"Tomaten + Kartoffeln" went missing. The lines below are written for this test.
"""

from __future__ import annotations

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Fett + Paniermehl für die Form", "fett und paniermehl"),
        ("Fett und Paniermehl für die Form", "fett und paniermehl"),
        ("Tomaten sowie Kartoffeln", "tomaten und kartoffeln"),
        ("Salz u. Pfeffer", "salz und pfeffer"),
        ("Salz u.Pfeffer", "salz und pfeffer"),
        ("Salz u Pfeffer", "salz und pfeffer"),
        ("Salz+Pfeffer", "salz und pfeffer"),
        ("Öl plus Butter", "öl und butter"),
        ("Milch (laktosefrei) sowie Butter", "milch und butter"),
        ("Pfeffer gem. + Salz", "pfeffer gem. und salz"),
        ("Tomaten + 2 (kleine) Kartoffeln", "tomaten und 2 kartoffeln"),
        ("Butter + 20 g Zucker", "butter und zucker"),
        ("Butter und 20 g Zucker", "butter und zucker"),
        ("Butter + 1 EL Olivenöl", "butter und olivenöl"),
        ("Mehl + 1 gestr. EL Zucker", "mehl und zucker"),
        ("Tomaten + Mozzarella oder Feta", "tomaten und mozzarella oder feta"),
        # The rules for "und" now see these lines too.
        ("Tomaten gewaschen u. gehackt", "tomate"),
        ("gelbe + rote Peperoni", "gelbe peperoni und rote peperoni"),
    ],
)
def test_every_joining_word_reads_as_und(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Butter + 1 TL für die Form", "butter"),
        ("Butter und 1 TL für die Form", "butter"),
        ("1 EL Butter plus etwas mehr für die Form", "butter"),
        ("Mehl plus etwas zum Bestäuben", "mehl"),
        ("100 g Butter + 20 g", "butter"),
        ("Eier + 1 zum Bestreichen", "ei"),
        ("Butter + 1 TL fürs Blech", "butter"),
        ("Butter + 1 TL (für die Form)", "butter"),
        ("Butter + 1 EL (geschmolzen)", "butter"),
        ("Butter + 1 EL, geschmolzen", "butter"),
        ("Butter + 1–2 EL für die Form", "butter"),  # noqa: RUF001
        ("Lachs + 100 g, geräuchert", "räucherlachs"),
        ("Butter und 1 TL für Form und Blech", "butter"),
        ("Öl + 2 EL zum Braten und Frittieren", "öl"),
        ("Mehl für den Teig + Arbeitsfläche", "mehl"),
    ],
)
def test_more_of_the_same_food_is_no_second_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Rapsöl + 2 EL zum Braten + Tomaten", "rapsöl und tomaten"),
        ("Butter + 1 TL für die Form + Tomaten", "butter und tomaten"),
        ("Butter und 1 TL für die Form und Tomaten", "butter und tomaten"),
        ("Butter + 1 TL für die Form, Tomaten", "butter und tomaten"),
        ("butter + 1 tl für die form, tomaten", "butter und tomaten"),
        ("Butter + 1 EL, geschmolzen + Tomaten", "butter geschmolzen und tomaten"),
        ("Olivenöl + 1 EL zum Beträufeln + 2 EL Rotwein", "olivenöl und rotwein"),
        ("Kartoffeln für den Salat + Tomaten", "kartoffeln und tomaten"),
        ("Salz nach Belieben + Pfeffer", "salz und pfeffer"),
        # Words that look like a purpose, but are foods.
        ("Rapsöl + 2 EL zum Braten + Nieren", "rapsöl und nieren"),
        ("Rapsöl + 2 EL zum Braten + Reispfanne", "rapsöl und reispfanne"),
        ("Butter + 1 EL (Rotwein)", "butter und rotwein"),
    ],
)
def test_a_food_behind_a_dropped_amount_or_purpose_is_not_lost(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Salz und etwas (frischer) Pfeffer", "salz und etwas pfeffer"),
        ("Tomaten plus extra Käse zum Bestreuen", "tomaten und extra käse"),
        ("Mehl sowie etwas Butter für die Form", "mehl und etwas butter"),
        ("Eier und 1 Eigelb", "eier und 1 eigelb"),
        ("Butter und 3 Tomaten", "butter und 3 tomaten"),
        ("Butter und 3 Gurken für den Salat", "butter und 3 gurken"),
    ],
)
def test_a_second_food_behind_an_amount_stays(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Kräuter u. a. Basilikum", "kräuter u. a. basilikum"),
        ("Kräuter u.a.", "kräuter u.a."),
        ("Gemüse u. U. tiefgekühlt", "gemüse u. u. tiefgekühlt"),
        ("Vitamin B12+D3", "vitamin b12+d3"),
        ("Margarine Plus", "margarine plus"),
        ("Becel Plus Margarine", "becel plus margarine"),
        ("Saft + Schale von 1 Zitrone", "saft + schale von 1 zitrone"),
        ("Gemüse (Karotten + Lauch)", "gemüse"),
    ],
)
def test_other_uses_of_the_words_stay(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


def test_each_joined_food_counts_for_je() -> None:
    assert parse_ingredient("je 1 gelbe + rote Peperoni").amount == 2.0
