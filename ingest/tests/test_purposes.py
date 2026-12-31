"""A food behind a purpose is a food of the line: "Pouletbrust zum Anbraten mit Speck"."""

from __future__ import annotations

import re
import time
from pathlib import Path

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.purposes import _BY_WHOLE_NAME_RE

_TRAITS = Path(__file__).parents[2] / "src/DAOlicious.Knowledge/data/traits.json"


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Pouletbrust zum Anbraten mit Speck", "pouletbrust und speck"),
        ("Reis zum Servieren mit Sojasauce", "reis und sojasauce"),
        ("Butter zum Einfetten und Paniermehl", "butter und paniermehl"),
        ("butter zum einfetten und paniermehl", "butter und paniermehl"),
        ("Öl zum Braten oder Butter", "öl oder butter"),
        ("Öl zum Braten bzw. Butter", "öl oder butter"),
        ("Rindfleisch zum Braten mit 100 g Speck", "rindfleisch und speck"),
        ("Öl zum Braten (Rapsöl) und Butter", "öl und butter"),
        ("Rindfleisch zum Braten in der Pfanne mit Speck", "rindfleisch und speck"),
        ("Mehl zum Bestäuben der Arbeitsfläche und Butter", "mehl und butter"),
        ("Öl zum Braten und Backen mit Butter", "öl und butter"),
        (
            "Butter zum Einfetten und Mehl zum Bestäuben und Zucker",
            "butter und mehl und zucker",
        ),
        ("Butter für die Form und Paniermehl", "butter und paniermehl"),
        ("Salz nach Belieben und Speck", "salz und speck"),
        # Behind "ohne" an "und" would go on with what is left out.
        ("Sojasauce ohne Weizen zum Würzen und Butter", "sojasauce ohne weizen mit butter"),
        ("Brot ohne Milch zum Servieren mit 20 g Butter", "brot ohne milch mit butter"),
        ("Brot zum Servieren ohne Nüsse mit Butter", "brot und butter"),
        ("Brot zum Servieren ohne Nüsse samt Butter", "brot und butter"),
        ("Brot zum Servieren ohne Nüsse und 20 g Butter", "brot und butter"),
        ("Öl zum Braten wie gewohnt und Butter", "öl und butter"),
        ("Öl zum Braten ersatzweise Butter oder Sahne", "öl oder butter oder sahne"),
        ("Reis zum Braten inkl. Speck und Butter", "reis und speck und butter"),
        ("Rindfleisch zum Anbraten und Voressen", "rindfleisch und voressen"),
        ("Butter für die Form und Blätterteig", "butter und blätterteig"),
        ("Butter für die Form und den Teig und Paniermehl", "butter und paniermehl"),
        ("Rahm zum Schlagen mit 35 % Fett und Zucker", "rahm und zucker"),
        ("Rindfleisch zum Braten mit 5 cm Ingwer", "rindfleisch und ingwer"),
        ("Früchte zum Einlegen mit 40 % Rum", "früchte und rum"),
        ("Reis zum Fleisch und Speck", "reis und speck"),
        ("Sauce zum Fleisch oder Fisch und Speck", "sauce und speck"),
        ("Zitrone zum Beträufeln von Avocado und 100 g Lachs", "zitrone und lachs"),
        ("Butter zum Einfetten der Form und Mehl", "butter und mehl"),
        ("Öl zum Braten in der Pfanne und Speck", "öl und speck"),
        ("Margarine zum Backen statt 100 g Butter und 100 g Mehl", "margarine und mehl"),
        ("Tofu zum Braten statt Fleisch mit Speck", "tofu und speck"),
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
        # Foods the traits know only by their whole name keep it next to an "und".
        ("Teig zum Ausrollen mit Butter", "teig und butter"),
        ("200 g Teig zum Ausrollen mit etwas Butter", "teig und etwas butter"),
        ("Wild zum Schmoren mit Rotwein", "wild und rotwein"),
        ("Schnecken zum Überbacken mit Käse", "schnecken und käse"),
        ("Filet zum Braten samt Butter", "filet und butter"),
        ("Gemüse zum Dippen mit Hummus", "gemüse und hummus"),
        ("Sushi zum Servieren auf Reis und 1 EL Sojasauce", "sushi und reis und sojasauce"),
        ("Teig zum Backen mit 40 % Butter", "teig und butter"),
        ("Butter für die Form und den Hefeteig", "butter und den hefeteig"),
        # Servings, a role and "nach Rezept" belong to the purpose, not to the name in front.
        ("Teig zum Backen für 4 Personen und Butter", "teig und butter"),
        ("Teig zum Backen für ca. 6 Portionen mit Käse", "teig und käse"),
        ("Schnecken zum Überbacken für zwei Personen mit Käse", "schnecken und käse"),
        ("Wild zum Schmoren für 4 und Butter", "wild und butter"),
        ("Teig zum Backen fürs Blech mit Käse", "teig und käse"),
        ("Teig zum Backen nach Rezept mit Käse", "teig und käse"),
        ("Teig zum Backen als Beilage und Butter", "teig und butter"),
        ("Wild zum Schmoren je Person und Butter", "wild und butter"),
        ("Teig zum Backen je 100 g und Butter", "teig und butter"),
        ("Öl zum Braten je 100 g Speck und Käse", "öl und speck und käse"),
        ("Schnecken zum Überbacken glutenfrei mit Käse", "schnecken und käse"),
        ("Sojasauce zum Würzen vegan und Butter", "sojasauce und butter"),
        ("Teig zum Backen gefüllt mit Käse", "teig und käse"),
        ("Wild zum Schmoren gehackt und Butter", "wild und gehackt und butter"),
        ("Rindfleisch zum Schmoren gemahlen und Butter", "rindfleisch gemahlen und butter"),
        ("Teig zum Auswallen mit dem Wallholz und Mehl", "teig und mehl"),
        ("Fisch zum Servieren auf dem Teller und 20 g Butter", "fisch und butter"),
        ("Fisch zum Garen im Slow Cooker und 20 g Butter", "fisch und butter"),
        # The food behind a joiner may stand behind a state, a shape or another purpose.
        ("Öl zum Braten und weich gekochte Eier", "öl und gekochte eier"),
        ("Öl zum Braten und Scheiben Speck", "öl und speck"),
        ("Öl zum Braten und nach Belieben Speck", "öl und speck"),
        ("Öl zum Braten und zum Servieren Butter", "öl und butter"),
        ("Öl zum Braten und für den Teig 100 g Butter", "öl und butter"),
        ("Öl zum Braten und als Beilage Brot", "öl und brot"),
        ("Öl zum Braten und für 4 Personen Speck", "öl und speck"),
        ("Öl zum Braten im Ofen und 100 g Speck", "öl und speck"),
        ("Öl zum Braten im Wok und 100 g Speck", "öl und speck"),
        ("Fisch zum Garen 10-15 Minuten im Dampf und 20 g Butter", "fisch und butter"),
        ("Fisch zum Garen im Backofen bei 180 °C und 20 g Butter", "fisch und butter"),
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
        ("Öl zum Braten und Backen gut geeignet", "öl"),
        ("Öl zum Braten und in die Pfanne geben", "öl"),
        ("Petersilie zum Garnieren und Bestreuen grob gehackt", "petersilie"),
        ("Teig zum Auswallen mit dem Nudelholz", "teig"),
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
        ("Sauce zum Dippen aus Joghurt und 1 EL Senf", "sauce und joghurt und senf"),
        ("Brot zum Servieren neben Käse und 100 g Speck", "brot und käse und speck"),
        (
            "Fleisch zum Marinieren 2 Stunden in Sojasauce und 1 EL Honig",
            "fleisch in sojasauce und honig",
        ),
        (
            "Reis zum Servieren die Erdnusssauce und 100 g Speck",
            "reis und die erdnusssauce und speck",
        ),
        (
            "Lachs zum Einwickeln den Blätterteig und 1 EL Senf",
            "lachs und den blätterteig und senf",
        ),
        ("Reis zum Servieren dazu Paniermehl und 50 g Speck", "reis und paniermehl und speck"),
        ("Brot zum Servieren dazu und 50 g Käse", "brot und käse"),
        ("Reis zum Fleisch + Crevetten", "reis und crevetten"),
        ("Tofu zum Schmoren bei 160 °C. Sesam und 1 EL Honig", "tofu und sesam und honig"),
        ("Rippchen zum Grillen an Senf und 1 EL Honig", "rippchen und senf und honig"),
        ("Öl zum Braten/Butter und Speck", "öl oder butter und speck"),
        ("Öl zum Braten / Butter mit Speck", "öl oder butter mit speck"),
        ("Butter zum Braten - Sesam und 100 g Speck", "butter und speck und sesam"),
        ("Sauce zum Fleisch: Senf und 100 g Speck", "sauce und speck und senf"),
        ("Öl zum Braten. Butter und 100 g Speck", "öl und speck und butter"),
        ("Kartoffeln zum Braten Butter und 100 g Speck", "kartoffeln und butter und speck"),
        ("Tofu zum Braten nach Belieben Sesam und 20 g Butter", "tofu und sesam und butter"),
        ("Öl zum Bestreichen der Brötchen Butter und 100 g Speck", "öl und butter und speck"),
        ("Öl zum Braten z.B. Erdnussöl und 20 g Butter", "öl und erdnussöl und butter"),
        ("Gemüse zum Grillen wie Sellerie und 100 g Lachs", "gemüse und sellerie und lachs"),
    ],
)
def test_a_food_in_front_of_the_next_one_stays(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Brot zum Servieren ohne Nüsse und Soja", "brot"),
        ("Öl zum Braten ohne Butter und Milch", "öl"),
        ("Brot zum Servieren ohne Nüsse und ohne Soja", "brot"),
        ("Zitrone zum Beträufeln von Avocado und frischem Lachs", "zitrone"),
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


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Öl zum Braten und/oder Butter", "öl oder butter"),
        ("Öl zum Braten und / oder 20 g Butter", "öl oder butter"),
        ("Öl zum Braten und/oder Backen und Speck", "öl und speck"),
        ("Öl zum Braten und/oder Backen", "öl"),
        ("Brot zum Servieren ohne Nüsse und/oder Soja", "brot"),
        ("Öl zum Braten und Scheiben vom Speck", "öl und scheiben vom speck"),
        ("Butter zum Einfetten und Backen und Scheiben von Käse", "butter und scheiben von käse"),
        ("Öl zum Braten und Backen gut geeignet", "öl"),
    ],
)
def test_and_or_and_a_shape_join_a_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize("food", ["Teig", "Wild", "Schnecken", "Lachs"])
@pytest.mark.parametrize(
    "without",
    [
        "zum Backen mit und ohne Hefe",
        "zum Servieren mit oder ohne Nüsse",
        "zum Servieren mit und/oder ohne Nüsse",
        "zum Servieren mit oder auch ohne Hefe",
        "für die Form mit und ohne Butter",
        "zum Braten und ohne Butter",
        "zum Braten mit und/oder ohne Haut",
        "zum Braten mit Haut und ohne Knochen",
    ],
)
def test_what_may_be_missing_joins_no_food(food: str, without: str) -> None:
    assert parse_ingredient(f"{food} {without}").name == food.lower()
    assert parse_ingredient(f"{food} {without} und 20 g Speck").name == f"{food.lower()} und speck"
    assert parse_ingredient(f"{food} {without} mit Speck").name == f"{food.lower()} und speck"


@pytest.mark.parametrize(
    ("line", "name"),
    [
        (
            "Lachs zum Braten gehackt Butter und 20 g Mehl",
            "lachs gehackt und butter und mehl",
        ),
        (
            "Lachs zum Braten gemahlen 20 g Butter und Mehl",
            "lachs gemahlen und butter und mehl",
        ),
        (
            "Lachs zum Braten fein gehackt etwas Butter und 1 EL Mehl",
            "lachs fein gehackt und etwas butter und mehl",
        ),
        (
            "Speck zum Braten und Grillen frisch gehackt 20 g Butter",
            "speck frisch gehackt und butter",
        ),
        (
            "Lachs zum Braten gehackt gewaschen Butter und 20 g Mehl",
            "lachs gehackt gewaschen und butter und mehl",
        ),
        ("Lachs zum Braten gehackt und Butter", "lachs gehackt und butter"),
        ("Tomaten zum Braten fein gehackt Butter und 20 g Mehl", "tomaten und butter und mehl"),
        ("Spinat zum Kochen gehackt und Butter", "spinat und butter"),
    ],
)
def test_a_food_right_behind_minced_is_not_part_of_the_state(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Kartoffeln zum Braten in Streifen und Scheiben von 1 cm", "kartoffel"),
        ("Karotten zum Dünsten und Scheiben von ca. 2 cm", "karotte"),
        ("Lachs zum Braten und Scheiben von 2 cm Dicke", "lachs"),
        ("Lachs zum Braten und Stücke von je 100 g", "lachs"),
        ("Karotten zum Dünsten in Scheiben von 1-2 cm Dicke und 20 g Mehl", "karotten und mehl"),
        ("Öl zum Braten und Scheiben von 100 g Speck", "öl und scheiben von 100 g speck"),
        (
            "Lachs zum Braten in Streifen vom Speck und 1 EL Senf",
            "lachs und speck und senf",
        ),
        ("Lachs zum Braten in Streifen von 2 cm und Butter", "lachs und butter"),
        ("Lachs zum Braten und Scheiben von 1 cm und Butter und Mehl", "lachs und butter und mehl"),
        ("Teig zum Belegen in dünnen Streifen vom Speck und 1 EL Senf", "teig und speck und senf"),
        ("Öl zum Braten und in Scheiben vom Speck", "öl und in scheiben vom speck"),
        ("Zwiebeln zum Braten in Scheiben von Hand und 20 g Butter", "zwiebeln und butter"),
    ],
)
def test_a_size_belongs_to_its_shape(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


_NO_FOOD_OPENS_A_LIST = [
    "von Hand",
    "mit der Hand",
    "mit der Gabel",
    "von beiden Seiten",
    "von oben",
    "vom Vortag",
    "von gestern",
    "vom Metzger",
    "des Tages",
    "etwa eine Stunde",
    "für später",
    "für die Gäste",
    "für den nächsten Tag",
    "von Formen",
    "für das Backpapier",
    "der Teigränder",
    "ohne Haut",
    "mit oder ohne Haut",
    "ohne Rühren",
]


@pytest.mark.parametrize("words", _NO_FOOD_OPENS_A_LIST)
def test_a_food_behind_a_bare_und_stays_when_another_one_follows(words: str) -> None:
    line = f"Lachs zum Braten {words} und Butter"

    assert parse_ingredient(f"{line} und 20 g Senf").name == "lachs und butter und senf"
    assert parse_ingredient(f"{line} mit Senf").name == "lachs und butter mit senf"


@pytest.mark.parametrize(
    ("line", "name"),
    [
        (
            "Crevetten zum Servieren für Kinder oder Gäste mit Butter",
            "crevetten und gäste mit butter",
        ),
        ("Lachs zum Braten von oben oder unten mit Butter", "lachs und unten mit butter"),
        (
            "Crevetten zum Braten als Vorspeise oder Hauptgang mit Butter",
            "crevetten und hauptgang mit butter",
        ),
        (
            "Crevetten zum Braten in der Pfanne oder Auflaufschale mit Butter",
            "crevetten und auflaufschale mit butter",
        ),
        (
            "Crevetten zum Braten 5 Minuten oder länger mit Butter",
            "crevetten und länger mit butter",
        ),
        ("Crevetten zum Servieren für 4 oder 6 Personen mit Butter", "crevetten und butter"),
        ("Teig zum Backen für 4 oder 20 g Butter", "teig oder butter"),
        ("Crevetten zum Braten oder Barbecue in Butter", "crevetten in butter"),
        ("Teig zum Servieren im Glas oder Becher und Butter", "teig und butter"),
        ("Teig zum Servieren im Glas oder Becher und 20 g Butter", "teig und butter"),
        ("Teig oder Becher und Butter", "teig und butter"),
        ("Teig zum Kneten auf der Arbeitsfläche oder 20 g Butter", "teig oder butter"),
        ("Öl zum Braten oder Barbecuesauce", "öl oder barbecuesauce"),
        # More than one word may start with no food at all, so nothing is offered for the oil.
        ("Öl zum Braten oder Barbecue Sauce", "öl und barbecue sauce"),
        ("Lachs zum Braten oder Zubereiten von Reis", "lachs und zubereiten von reis"),
        ("Crevetten zum Kochen oder Zubereiten von Reis", "crevetten und zubereiten von reis"),
        ("Eier zum Kochen oder Herstellen von Reis", "eier und herstellen von reis"),
        ("Weizenmehl zum Binden oder Zubereiten von Reis", "weizenmehl und zubereiten von reis"),
        ("Eier zum Backen oder Zubereiten von Nudeln", "eier und zubereiten von nudeln"),
        ("Butter zum Braten oder Confieren von Fleisch", "butter und confieren von fleisch"),
        ("Lachs zum Braten oder Zubereiten der Nudeln", "lachs und zubereiten der nudeln"),
        ("Lachs zum Braten oder Smoken Reis", "lachs und smoken reis"),
        ("Lachs nach Belieben oder Snack für Reis", "lachs und snack für reis"),
        ("Lachs zum Braten oder 5 Minuten Garen von Reis", "lachs und 5 minuten garen von reis"),
        ("Lachs zum Braten oder 180 °C Backen von Reis", "lachs und 180 °c backen von reis"),
        ("Öl zum Braten oder flüssige Butter", "öl oder flüssige butter"),
        ("Öl zum Braten oder etwa 20 g Butter", "öl oder butter"),
        ("Öl zum Braten oder Butter (weich)", "öl oder butter"),
        ("Öl zum Braten oder Butter - weich", "öl oder butter - weich"),
        (
            "Crevetten zum Braten vom Metzger oder Fischhändler und 20 g Butter",
            "crevetten und fischhändler und butter",
        ),
        ("Lachs zum Belegen von Brot oder Reis mit Butter", "lachs und reis mit butter"),
        ("Lachs zum Belegen von Brot oder Reis und 20 g Butter", "lachs und reis und butter"),
        (
            "Lachs zum Belegen von Brot oder Reis oder Nudeln und 20 g Butter",
            "lachs und reis und nudeln und butter",
        ),
        (
            "Lachs zum Bestreuen von Nudeln oder Kartoffeln mit Butter",
            "lachs und kartoffeln mit butter",
        ),
        ("Lachs zum Servieren der Brötchen oder Brote mit Butter", "lachs und brote mit butter"),
        (
            "Lachs zum Braten ohne Salz oder Pfeffer und 20 g Butter",
            "lachs und pfeffer und butter",
        ),
        (
            "Lachs zum Braten für Kinder und/oder Gäste und 20 g Butter",
            "lachs und gäste und butter",
        ),
        (
            "Lachs zum Braten in Butter für Kinder oder Gäste mit Senf",
            "lachs in butter für kinder und gäste mit senf",
        ),
        (
            "Lachs zum Belegen von Brot oder Reis und 20 g Butter oder Margarine",
            "lachs und reis und butter oder margarine",
        ),
    ],
)
def test_a_choice_within_the_purpose_is_none_for_the_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("200 g Teig zum Backen bzw. Butter oder Margarine", "teig oder butter oder margarine"),
        ("Teig zum Backen beziehungsweise Butter oder Reis", "teig oder butter oder reis"),
        ("200 g Lachs zum Braten bzw. Forelle oder Reis", "lachs oder forelle oder reis"),
        ("Schnecken zum Überbacken bzw. Käse oder Butter", "schnecken oder käse oder butter"),
        ("Teig zum Braten der Reihe nach mit Butter", "teig und butter"),
        ("Teig zum Braten der Reihe nach und Butter", "teig und butter"),
        ("Lachs zum Braten ohne Fett und mit Butter", "lachs und butter"),
        ("Lachs zum Braten ohne Fett oder mit Butter", "lachs und butter"),
        ("Lachs zum Braten mit Haut und mit Knochen", "lachs"),
        ("Lachs zum Braten und mit oder ohne Nüsse", "lachs"),
        ("Öl zum Braten und Würfel von 1 cm und Butter", "öl und butter"),
        ("Öl zum Braten und Würfel vom Speck", "öl und würfel vom speck"),
        ("Butter fürs Blech und Paniermehl", "butter und paniermehl"),
        (
            "Zitrone zum Beträufeln von Avocado und Lachs und 100 g Reis",
            "zitrone und lachs und reis",
        ),
        ("Margarine zum Backen statt Butter und Sahne und 20 g Mehl", "margarine und mehl"),
        ("Lachs zum Braten vom Metzger und Butter und zum Servieren Senf", "lachs und senf"),
        (
            "Lachs und Butter und zum Servieren Senf und 20 g Reis",
            "lachs und butter und senf und reis",
        ),
        ("Lachs und Butter und zum Servieren mit Senf", "lachs und butter und senf"),
        ("Lachs und Butter und für die Form und 20 g Senf", "lachs und butter und senf"),
    ],
)
def test_words_that_join_a_food_are_read_once(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize("words", ["kräftig ", "abgetropft glutenfrei ", "und/oder halbiert "])
def test_many_states_are_read_quickly(words: str) -> None:
    line = "Öl zum Braten und Backen " + words * 2_000 + "Speck"
    start = time.perf_counter()

    assert "speck" in parse_ingredient(line).name

    assert time.perf_counter() - start < 20


def test_foods_known_by_their_whole_name_keep_a_state_out_of_it() -> None:
    keys = re.findall(r'"key": "([^"]+)",\s*"match": "name"', _TRAITS.read_text(encoding="utf-8"))
    foods = [key for key in keys if not re.search(r" (?:in|im|mit|aus) | allgemein$", key)]

    assert "wild" in foods
    assert [food for food in foods if not _BY_WHOLE_NAME_RE.search(food)] == []


@pytest.mark.parametrize(
    "part", ["Teil", "grössten Teil", "grossen Teil", "kleinen Teil", "Grossteil"]
)
def test_a_part_is_no_purpose(part: str) -> None:
    name = parse_ingredient(f"Müsli, zum {part} ohne Zucker plus Haselnüsse").name

    assert "mit haseln" in name


@pytest.mark.parametrize(
    "line",
    [
        "Müsli, zum grössten Teil ohne raffinierten Zucker plus Haselnüsse",
        "Reis, zum grossen Teil ohne Zucker und Salz plus Haselnüsse",
        "Nudeln, zum grössten Teil ohne Zucker und Salz plus 20 g Haselnüsse",
        "Reis, zum größten Teil ohne viel Zucker plus etwas Haselnüsse",
    ],
)
def test_a_part_is_no_purpose_with_several_words_left_out(line: str) -> None:
    assert "haseln" in parse_ingredient(line).name


def test_a_free_from_food_behind_what_a_part_leaves_out_stays_in_the_name() -> None:
    name = parse_ingredient("Nudeln, zum Grossteil ohne Ei glutenfreies Rührei plus Pfeffer").name

    assert "rührei" in name


@pytest.mark.parametrize("part", ["grössten Teil", "grossen Teil", "kleinen Teil", "Grossteil"])
def test_both_foods_behind_a_part_stay_in_the_name(part: str) -> None:
    name = parse_ingredient(f"Reis, zum {part} Salami und Butter").name

    assert "salami" in name
    assert "butter" in name
