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
        ("Brot zum Servieren ohne Nüsse mit Butter", "brot mit butter"),
        ("Brot zum Servieren ohne Nüsse samt Butter", "brot mit butter"),
        ("Brot zum Servieren ohne Nüsse und 20 g Butter", "brot und butter"),
        ("Öl zum Braten wie gewohnt und Butter", "öl und butter"),
        ("Öl zum Braten ersatzweise Butter oder Sahne", "öl oder butter oder sahne"),
        ("Reis zum Braten inkl. Speck und Butter", "reis mit speck und butter"),
        ("Rindfleisch zum Anbraten und Voressen", "rindfleisch und voressen"),
        ("Butter für die Form und Blätterteig", "butter und blätterteig"),
        ("Butter für die Form und den Teig und Paniermehl", "butter und paniermehl"),
        ("Rahm zum Schlagen mit 35 % Fett und Zucker", "rahm und zucker"),
        ("Rindfleisch zum Braten mit 5 cm Ingwer", "rindfleisch und ingwer"),
        ("Früchte zum Einlegen mit 40 % Rum", "früchte mit 40 % rum"),
        ("Reis zum Fleisch und Speck", "reis und speck"),
        ("Sauce zum Fleisch oder Fisch und Speck", "sauce und speck"),
        ("Zitrone zum Beträufeln von Avocado und 100 g Lachs", "zitrone und lachs"),
        ("Butter zum Einfetten der Form und Mehl", "butter und mehl"),
        ("Öl zum Braten in der Pfanne und Speck", "öl und speck"),
        ("Margarine zum Backen statt 100 g Butter und 100 g Mehl", "margarine und mehl"),
        ("Tofu zum Braten statt Fleisch mit Speck", "tofu mit speck"),
        ("Öl zum Braten (Rapsöl) oder Backen und Butter", "öl und butter"),
        ("Milch zum Kochen mit 3,5 % Fett und Butter", "milch und butter"),
        ("Käse zum Überbacken mit 45 % Fett i. Tr. und Speck", "käse und speck"),
        ("Mandeln zum Garnieren und geröstete Pinienkerne", "mandeln und geröstete pinienkerne"),
        ("Zitrone zum Filetieren und Fisch", "zitrone und fisch"),
        ("Brot zum Frühstück und Butter", "brot und butter"),
        ("Öl zum Braten (oder Butter) und Speck", "öl oder butter und speck"),
        ("Butter für die Form und zum Bestreichen und Mandeln", "butter und mandeln"),
        ("Butter zum Einfetten einer Form und Mehl", "butter und mehl"),
        ("Öl zum Braten/Backen und Butter", "öl und butter"),
        ("Reis zum Servieren und die Sojasauce", "reis und die sojasauce"),
        ("Öl zum Bestreichen der Brötchen + Butter", "öl und butter"),
        # Minced meat is not the cut.
        ("Rindfleisch zum Braten gewürfelt oder gemahlen", "rindfleisch oder gemahlen"),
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
        ("Mehl zum Ausrollen und Ausstechen", "mehl"),
        ("Petersilie zum Garnieren und Anrichten", "petersilie"),
        ("Öl zum Anbraten und Karamellisieren", "öl"),
        ("Mehl zum Verkneten und Auswallen", "mehl"),
        ("Butter zum Einfetten und Auskleiden", "butter"),
        ("Öl zum Braten und kurz Frittieren", "öl"),
        ("Salz nach Geschmack und Bedarf", "salz"),
        ("Salz nach Belieben oder Geschmack", "salz"),
        ("Butter für die Form und den Teig", "butter"),
        ("Butter für den Teig und den Kuchen", "butter"),
        ("Öl zum Braten mit hohem Rauchpunkt", "öl"),
        ("Rahm zum Schlagen mit 35 % Fett", "rahm"),
        ("200 g Schokolade zum Schmelzen mit 70 % Kakao", "schokolade"),
        ("Öl zum Braten mit 2 cm Höhe", "öl"),
        ("Sauce zum Fleisch oder Fisch", "sauce"),
        ("Zitrone zum Beträufeln von Avocado und Lachs", "zitrone"),
        ("Zitrone zum Beträufeln der Avocado und Lachs", "zitrone"),
        ("Milch zum Bestreichen der Brötchen und Brezeln", "milch"),
        ("Öl zum Anbraten der Zwiebeln und Speck", "öl"),
        ("Sauce zum Poulet oder Fisch", "sauce"),
        ("Sauce zum Spargel und Lachs", "sauce"),
        ("Dip zum Brot und Käse", "dip"),
        ("Sauce zur Pasta oder Lasagne", "sauce"),
        ("Mandeln zum Garnieren gehackt und geröstet", "mandel"),
        ("Kartoffeln zum Braten geschält und gewürfelt", "kartoffel"),
        ("Tomaten zur Hälfte geschält und gewürfelt", "tomate"),
        ("Nüsse zum Bestreuen gehackt oder gemahlen", "nuss"),
        ("Petersilie zum Garnieren gewaschen und gehackt", "petersilie"),
        ("Butter zum Bestreichen weich oder flüssig", "butter"),
        ("Butter für den Teig und die Füllung", "butter"),
        ("Öl zum Braten und als Dressing", "öl"),
        ("Butter zum Einfetten der Form und des Blechs", "butter"),
        ("Mehl zum Bestäuben und Bearbeiten", "mehl"),
        ("Öl zum Braten oder Fritieren", "öl"),
        ("Butter für die Form mit 26 cm Ø", "butter"),
        ("Schokolade zum Schmelzen mit 70 %", "schokolade"),
        ("Käse zum Überbacken mit 45 % F.i.Tr.", "käse"),
        ("Sauce zum Hähnchen oder Fisch", "sauce"),
        ("Sauce zum gegrillten Fleisch und Fisch", "sauce"),
        ("Öl zum Anbraten für Fleisch und Fisch", "öl"),
        ("Eigelb zum Bestreichen eines Zopfs und Croissants", "eigelb"),
        ("Fischfilet zum Braten mit Knochen und Haut", "fischfilet"),
        ("Lachs zum Braten mit und ohne Haut", "lachs"),
        ("Tofu zum Braten mit Fleischgeschmack", "tofu"),
        ("Mehl zum Backen mit hohem Eiweissgehalt", "mehl"),
        ("Mehl zum Backen mit 12 % Eiweiss", "mehl"),
        ("Speck zum Anbraten in Streifen oder Würfeln", "speck"),
        ("Öl zum Braten und in die Pfanne", "öl"),
        ("Zitronen nach Belieben und in Scheiben", "zitrone"),
        ("Brot zum Servieren glutenfrei und laktosefrei", "brot"),
    ],
)
def test_what_a_purpose_goes_on_with_is_no_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        (
            "Fleisch zum Marinieren in Sojasauce und 2 EL Honig",
            "fleisch in sojasauce und honig",
        ),
        ("Pouletbrust zum Braten in Butter mit Speck", "pouletbrust in butter mit speck"),
        ("Sauce zum Dippen aus Joghurt und 1 EL Senf", "sauce aus joghurt und senf"),
        ("Brot zum Servieren neben Käse und 100 g Speck", "brot neben käse und speck"),
        ("Öl zum Braten/Butter und Speck", "öl oder butter und speck"),
        ("Öl zum Braten / Butter mit Speck", "öl oder butter mit speck"),
        ("Butter zum Braten - Sesam und 100 g Speck", "butter und speck und sesam"),
        ("Sauce zum Fleisch: Senf und 100 g Speck", "sauce und speck und senf"),
        ("Öl zum Braten. Butter und 100 g Speck", "öl und speck und butter"),
        ("Kartoffeln zum Braten Butter und 100 g Speck", "kartoffeln und butter und speck"),
        ("Tofu zum Braten nach Belieben Sesam und 20 g Butter", "tofu und sesam und butter"),
        ("Öl zum Bestreichen der Brötchen Butter und 100 g Speck", "öl und butter und speck"),
        ("Öl zum Braten z.B. Erdnussöl und 20 g Butter", "öl z.b. erdnussöl und butter"),
        ("Gemüse zum Grillen wie Sellerie und 100 g Lachs", "gemüse wie sellerie und lachs"),
    ],
)
def test_a_food_in_front_of_the_next_one_stays(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Brot zum Servieren ohne Nüsse und Soja", "brot"),
        ("Öl zum Braten ohne Butter und Milch", "öl"),
        ("Brot zum Toasten ohne Milch und Ei", "brot"),
        ("Margarine zum Backen statt Butter oder Sahne", "margarine"),
        ("Margarine zum Backen anstelle von Butter und Sahne", "margarine"),
        ("Margarine zum Backen statt 100 g Butter oder 50 g Sahne", "margarine"),
        ("Margarine zum Backen statt Butter oder 50 g Sahne", "margarine"),
        ("Haferdrink zum Backen statt 200 ml Milch oder 100 g Joghurt", "haferdrink"),
        ("Tofu zum Braten statt 200 g Speck oder 200 g Schinken", "tofu"),
        ("Tofu zum Braten anstelle von Fleisch mit Knochen", "tofu"),
        ("Sojasahne zum Kochen statt Rahm mit 35 % Fett oder Milch", "sojasahne"),
        ("Margarine zum Backen statt Butter mit 80 % Fett oder Sahne", "margarine"),
        ("Margarine zum Backen statt Butter mit dem Mixer und Sahne", "margarine"),
        ("Gemüse zum Grillen z.B. Zucchini und Sellerie", "gemüse"),
        ("Gemüse zum Grillen zum Beispiel Zucchini und Sellerie", "gemüse"),
        ("Gemüse zum Grillen bspw. Zucchini und Sellerie", "gemüse"),
        ("Gemüse zum Grillen wie Zucchini und Sellerie", "gemüse"),
    ],
)
def test_what_is_left_out_replaced_or_an_example_joins_no_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name
