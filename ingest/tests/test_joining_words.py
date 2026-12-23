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
        ("Öl + 2 EL zum Braten und Rösten", "öl"),
        ("100 g Butter + 20 g (2 EL)", "butter"),
        ("Butter + 1 EL geschmolzen", "butter"),
        ("Butter + 1 EL, für die Form", "butter"),
        ("Butter + 1 EL (für die Form) geschmolzen", "butter"),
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
        ("Butter + 1 EL, geschmolzen + Tomaten", "butter und tomaten"),
        ("Butter + 1 EL, geschmolzen, abgekühlt + Tomaten", "butter und tomaten"),
        ("Olivenöl + 1 EL zum Beträufeln + 2 EL Rotwein", "olivenöl und rotwein"),
        ("Kartoffeln für den Salat + Tomaten", "kartoffeln und tomaten"),
        ("Salz nach Belieben + Pfeffer", "salz und pfeffer"),
        # Words that look like a purpose, but are foods.
        ("Rapsöl + 2 EL zum Braten + Nieren", "rapsöl und nieren"),
        ("Rapsöl + 2 EL zum Braten + Reispfanne", "rapsöl und reispfanne"),
        ("Butter + 1 EL (Rotwein)", "butter und rotwein"),
        ("butter + 1 el (rotwein)", "butter und rotwein"),
        ("Butter + etwas (Rotwein)", "butter und rotwein"),
        ("öl + 2 el (sojasauce)", "öl und sojasauce"),
        ("Butter + 1 EL (Rotwein) für die Form", "butter und rotwein"),
        ("Butter + 1 EL (für die Form) Tomaten", "butter und tomaten"),
        ("Öl + 2 EL zum Braten Tomaten", "öl und tomaten"),
        ("Öl zum Braten und Rotwein + Zucker", "öl und rotwein und zucker"),
        ("Butter für die Form und Tomaten + Salz", "butter und tomaten und salz"),
        # The dropped amount no longer leaves a gap, so a comma must not hide what follows it.
        ("Reis und 100 g Mais, abgetropft und Tomaten", "reis und mais und tomaten"),
        ("Butter + 20 g Mais, Tomaten", "butter und mais und tomaten"),
        ("Nudeln + 1,5 dl Rahm, Tomaten", "nudeln und rahm und tomaten"),
        ("Salz + 20 g gesalzene, geröstete Pistazien", "salz und geröstete pistazien"),
        # Not listed as a state, so it stays and leaves a gap.
        ("Butter + 1 EL, leicht gebräunt", "butter und leicht gebräunt"),
        (
            "Butter + 1 EL zum Braten, in Würfel geschnittene Tomaten",
            "butter und in würfel geschnittene tomaten",
        ),
        (
            "Butter + 1 EL zum Braten, fein gehackte reife Tomaten",
            "butter und fein gehackte reife tomaten",
        ),
        (
            "Öl + 2 EL zum Braten, 200 g fein gehackte Tomaten",
            "öl und fein gehackte tomaten",
        ),
    ],
)
def test_a_food_behind_a_dropped_amount_or_purpose_is_not_lost(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize("joiner", ["und", "&", "+", "sowie"])
@pytest.mark.parametrize(
    ("later", "food"),
    [
        ("1 Glas (350 g, abgetropft) Sauerkraut", "sauerkraut"),
        ("1 Pck. (200 g, gehackt) Spinat", "spinat"),
        ("1 EL (gehäuft, ca. 20 g) Tomatenmark", "tomatenmark"),
        ("1 Glas (200 g, passiert) Tomaten", "tomaten"),
        ("1 Dose (400 g) Mais", "mais"),
        # Tinned and smoked fish have entries of their own.
        ("1 Dose (400 g, abgetropft) Thunfisch", "dose thunfisch"),
        ("1 Dose Lachs", "dose lachs"),
        ("100 g Lachs, geräuchert", "räucherlachs"),
        ("100 g (geräuchert) Lachs", "räucherlachs"),
    ],
)
def test_a_pack_size_in_brackets_does_not_hide_the_food(joiner: str, later: str, food: str) -> None:
    written = joiner if joiner == "&" else "und"
    assert parse_ingredient(f"Reis {joiner} {later}").name == f"reis {written} {food}"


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


@pytest.mark.parametrize("joiner", ["+", "und"])
def test_an_amount_does_not_hide_the_noun_colours_share(joiner: str) -> None:
    line = f"1/2 rote {joiner} 1/2 gelbe Paprika"
    assert parse_ingredient(line).name == "rote paprika und gelbe paprika"


def test_each_joined_food_counts_for_je() -> None:
    assert parse_ingredient("je 1 gelbe + rote Peperoni").amount == 2.0
