"""A food behind a purpose is a food of the line: "Pouletbrust zum Anbraten mit Speck"."""

from __future__ import annotations

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Pouletbrust zum Anbraten mit Speck", "pouletbrust mit speck"),
        ("Reis zum Servieren mit Sojasauce", "reis mit sojasauce"),
        ("Butter zum Einfetten und Paniermehl", "butter und paniermehl"),
        ("butter zum einfetten und paniermehl", "butter und paniermehl"),
        ("Öl zum Braten oder Butter", "öl oder butter"),
        ("Öl zum Braten bzw. Butter", "öl oder butter"),
        ("Rindfleisch zum Braten mit 100 g Speck", "rindfleisch und speck"),
        ("Öl zum Braten (Rapsöl) und Butter", "öl und butter"),
        ("Rindfleisch zum Braten in der Pfanne mit Speck", "rindfleisch mit speck"),
        ("Mehl zum Bestäuben der Arbeitsfläche und Butter", "mehl und butter"),
        ("Öl zum Braten und Backen mit Butter", "öl mit butter"),
        (
            "Butter zum Einfetten und Mehl zum Bestäuben und Zucker",
            "butter und mehl und zucker",
        ),
        ("Butter für die Form und Paniermehl", "butter und paniermehl"),
        ("Salz nach Belieben und Speck", "salz und speck"),
        # Behind "ohne" an "und" would go on with what is left out.
        ("Sojasauce ohne Weizen zum Würzen und Butter", "sojasauce ohne weizen mit butter"),
        ("Brot ohne Milch zum Servieren mit 20 g Butter", "brot ohne milch mit butter"),
    ],
)
def test_a_food_behind_a_purpose_stays(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Öl zum Braten und Frittieren", "öl"),
        ("Rindfleisch zum Kochen oder Braten", "rindfleisch"),
        ("Baguette zum Dippen und Tunken", "baguette"),
        ("Butter zum Bestreichen mit dem Pinsel", "butter"),
        ("Butter für die Form und das Blech", "butter"),
        ("Öl zum Braten und für die Form", "öl"),
        ("Öl zum Braten und etwas mehr", "öl"),
        ("Pouletbrust zum Braten mit Haut", "pouletbrust"),
        ("Tomaten zum Teil gehackt und püriert", "tomate"),
    ],
)
def test_what_a_purpose_goes_on_with_is_no_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name
