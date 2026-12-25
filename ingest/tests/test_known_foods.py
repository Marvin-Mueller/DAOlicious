"""Which words the public knowledge data knows as a food, and lists of two foods that need it."""

from __future__ import annotations

import re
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
        "Walnussgrösse",
        "Baumnussgrosse Stücke",
        "Kakaoanteil",
        "Fischtheke",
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
        # Behind its meat a mince says how that is, next to a third food too.
        ("Reis, Gehacktes", "reis und gehacktes"),
        ("Zwiebeln, Rindfleisch und Gehacktes", "zwiebel und rindfleisch und gehacktes"),
        ("Rindfleisch, Gehacktes, Kimchi", "gehacktes rindfleisch und kimchi"),
        ("Rindfleisch, Geräuchertes, Kimchi", "geräuchertes rindfleisch und kimchi"),
        # The listed "mariniertes fleisch" would hide the mince.
        ("Fleisch, mariniert, Gehacktes, Speck", "mariniertes fleisch und gehacktes und speck"),
        ("Rindfleisch, Gehacktes und Kimchi", "gehacktes rindfleisch und kimchi"),
        (
            "Rindfleisch, mariniert, Gehacktes, Zwiebeln",
            "mariniertes gehacktes rindfleisch und zwiebel",
        ),
        ("Rindfleisch, mariniert, 200 g Gehacktes", "mariniertes rindfleisch und gehacktes"),
        # Additives are weak department stems, but still foods to rate.
        ("Reis, Glutamat", "reis und glutamat"),
        # Only the plain meat can have its cut behind it: no stock, bone, organ, mince or other cut.
        (
            "1.5 l Rindsbouillon, 1 kg Tafelspitz, 2 Karotten",
            "rindsbouillon und tafelspitz und karotte",
        ),
        ("Kalbsfond, Entrecôte, Butter", "kalbsfond und entrecôte und butter"),
        (
            "Rindsmarkknochen, Tafelspitz, Karotten",
            "rindsmarkknochen und tafelspitz und karotte",
        ),
        ("Rindfleisch Suppe, Tafelspitz, Lauch", "rindfleisch suppe und tafelspitz und lauch"),
        ("Fleischtomaten, Braten, Zwiebeln", "fleischtomaten und braten und zwiebel"),
        ("Flammkuchenteig, Braten, Zwiebeln", "flammkuchenteig und braten und zwiebel"),
        ("Hackfleisch, Braten, Zwiebeln", "hackfleisch und braten und zwiebel"),
        ("Rehrücken, Braten, Lauch", "rehrücken und braten und lauch"),
        ("Kalbsleber, Kotelett, Zwiebeln", "kalbsleber und kotelett und zwiebel"),
        # An amount of its own makes the cut a second food.
        ("500 g Rindfleisch, 300 g Braten, Zwiebeln", "rindfleisch und braten und zwiebel"),
        ("500 g Rindfleisch, einige Rouladen, Zwiebeln", "rindfleisch und rouladen und zwiebel"),
        # So does a word that keeps the meat or adds to it.
        (
            "Schweinefleisch, geräuchertes Kotelett, Kartoffeln",
            "schweinefleisch und geräuchertes kotelett und kartoffel",
        ),
        (
            "Kalbfleisch, Kotelett geräuchert, Kartoffeln",
            "kalbfleisch und kotelett geräuchert und kartoffel",
        ),
        (
            "Rindfleisch, gepökelter Braten, Zwiebeln",
            "rindfleisch und gepökelter braten und zwiebel",
        ),
        (
            "Rindfleisch, Entrecôte mariniert, Butter",
            "rindfleisch und entrecôte mariniert und butter",
        ),
        (
            "rindfleisch, getrocknetes entrecôte, kartoffeln",
            "rindfleisch und getrocknetes entrecôte und kartoffel",
        ),
        (
            "Rindfleisch, gefüllte Rouladen, Zwiebeln",
            "rindfleisch und gefüllte rouladen und zwiebel",
        ),
        (
            "Rindfleisch, Kotelett, geräuchert, Kartoffeln",
            "rindfleisch und kotelett und kartoffel",
        ),
        ("Rindfleisch, Braten, fermentiert", "rindfleisch und braten"),
        ("Rindfleisch, Rouladen gefüllt", "rindfleisch und rouladen gefüllt"),
        (
            "Rindfleisch, panierte Koteletts, Zwiebeln",
            "rindfleisch und panierte koteletts und zwiebel",
        ),
        ("Kartoffeln, Speckwürfel", "kartoffel und speckwürfel"),
        ("Reis, Butterflöckchen", "reis und butterflöckchen"),
        ("Tomatensauce, Ochsenherz", "tomatensauce und ochsenherz"),
        ("Zwiebeln, Tomaten Kerne entfernt", "zwiebel und tomaten kerne entfernt"),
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
        ("Rindfleisch, Rouladen", "rindfleisch"),
        ("Schweinefleisch, Koteletts", "schweinefleisch"),
        ("Rindfleisch, Entrecôtes", "rindfleisch"),
        ("Rindfleisch, Schmorbraten", "rindfleisch"),
        ("Rindfleisch, Ribeye", "rindfleisch"),
        (
            "500 g mageres Rindfleisch vom Weiderind, Tafelspitz",
            "mageres rindfleisch vom weiderind",
        ),
        ("Rindfleisch, magerer Tafelspitz am Stück", "rindfleisch"),
        ("rindfleisch, frisches kotelett", "rindfleisch"),
        # Minced meat is an entry of its own, which neither word alone finds.
        ("Rindfleisch, Gehacktes", "gehacktes rindfleisch"),
        ("500 g rindfleisch, gehacktes", "gehacktes rindfleisch"),
        ("Kalbfleisch, fein Gehacktes", "gehacktes kalbfleisch"),
        ("Rindfleisch, Gehacktes, mager", "gehacktes rindfleisch"),
        ("Rindfleisch, Gehacktes (mager)", "gehacktes rindfleisch"),
        ("Schweinefleisch, Gehacktes", "gehacktes schweinefleisch"),
        ("Rindfleisch, Gehacktes, geräuchert", "gehacktes geräuchertes rindfleisch"),
        ("Rindfleisch, geräuchert, Gehacktes, mager", "geräuchertes gehacktes rindfleisch"),
        ("Hirschfleisch, Gehacktes, mariniert", "gehacktes mariniertes hirschfleisch"),
        ("Butter, Butterflöckchen", "butter"),
        ("Butter, Flöckchen", "butter"),
        ("Butter, Butterwürfel", "butter"),
        ("Fisch, Fischhändler", "fisch"),
        ("Rindfleisch, Fett entfernt", "rindfleisch"),
        ("Poulet, Hühnerhaut entfernt", "poulet"),
        ("Speck, Speckschwarte entfernt", "speck"),
        ("Ingwer, Walnussgrösse", "ingwer"),
        ("Ingwer, Baumnussgrosse Stücke", "ingwer"),
        ("Butter, Haselnussgröße", "butter"),
        ("Schokolade, Kakaoanteil mind. 70 %", "schokolade"),
        ("Lachs, Fischtheke", "lachs"),
        ("Tomaten, Fischmarkt", "tomate"),
        ("Tomaten, Ochsenherz", "tomate"),
        ("Kohl, Ochsenherz", "kohl"),
        ("schinken oder sauerkraut, gerne auch beides", "schinken oder sauerkraut"),
        ("Käse, Rahmstufe", "käse"),
        ("Käse, Käsesorte nach Wahl", "käse"),
        ("Butter, Buttersorte nach Wahl", "butter"),
        ("Mehl, Mehlsorte nach Wahl", "mehl"),
        ("Käse, Käserei", "käse"),
        ("Käse, Käseabteilung", "käse"),
        ("Brot, Bäckerei", "brot"),
    ],
)
def test_a_note_stays_with_its_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    "line",
    [
        # Something is said of the cut, somewhere in the line.
        "Rindfleisch, magerer Braten, geräuchert, Lauch",
        "Rindfleisch, magere Rouladen (gefüllt), Lauch",
        "Rindfleisch, Braten am Stück (geräuchert), Zwiebeln",
        "Rindfleisch, Braten, gewürfelt, geräuchert, Kartoffeln",
        "Rindfleisch, gewürfelt, Braten, geräuchert, Lauch",
        "Rindfleisch, Braten (geräuchert, gewürfelt), Zwiebeln",
        "Schweinefleisch, mageres Kotelett, geräuchert, Kartoffeln",
        "Rindfleisch, Braten, gut gepökelt, Zwiebeln",
        "Rindfleisch, Braten (über Nacht mariniert), Zwiebeln",
        "Rindfleisch, Braten, aus dem Rauch, Kartoffeln",
        "Rindfleisch, Braten Dose, Kartoffeln",
        "Rindfleisch, Braten (aus der Dose)",
        "Rindfleisch, Rouladen, mit Käse, Kartoffeln",
        "Rindfleisch, Rouladen (gefüllt mit Speck)",
        # An amount of its own.
        "Rindfleisch, Braten (300 g), Zwiebeln",
        "Rindfleisch, Rouladen (4 Stück)",
        # A joiner or a semicolon names a second food.
        "Rindfleisch; Rouladen",
        "Zwiebeln, Rindfleisch und Rouladen",
        "Zwiebeln, Rindfleisch + Braten",
        "Zwiebeln, Rindfleisch sowie Braten",
        "Zwiebeln, Rindfleisch oder Braten",
        "Rindfleisch, gewürfelt und Braten, Zwiebeln",
        # More foods than the meat.
        "Rindfleisch, Tafelspitz, Lauch",
        "Zwiebeln und Rindfleisch, Tafelspitz",
    ],
)
def test_a_cut_is_only_a_note_when_the_line_holds_nothing_else(line: str) -> None:
    assert re.search("braten|roulade|kotelett|tafelspitz", parse_ingredient(line).name)


def test_the_image_carries_the_knowledge_data() -> None:
    folder = DATA_DIR.relative_to(REPO).as_posix()
    assert f"COPY {folder}/ {folder}/" in (REPO / "Dockerfile").read_text(encoding="utf-8")
