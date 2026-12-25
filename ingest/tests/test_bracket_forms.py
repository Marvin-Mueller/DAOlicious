"""How a food is kept, written in brackets, names the food like the same words behind a comma."""

import re
import time
from pathlib import Path

import pytest

from daolicious_ingest.kept_fish import FISH_ENDINGS
from daolicious_ingest.parse_ingredients import parse_ingredient


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("200 g Lachs (geräuchert)", "räucherlachs"),
        ("200 g Lachs [geräuchert]", "räucherlachs"),
        ("2 Forellen (geraeuchert)", "räucherforelle"),
        ("200 g Lachs (kalt geräuchert), in Scheiben", "räucherlachs"),
        ("200 g Lachs (Bio, geräuchert)", "räucherlachs"),
        ("200 g Lachs (gehäutet und geräuchert)", "räucherlachs"),
        ("1 Forelle (z. B. geräuchert)", "räucherforelle"),
        ("200 g Lachs (gebeizt)", "gebeizter lachs"),
        ("4 Saiblingsfilets (heiß geräuchert)", "geräucherter saibling"),
        ("200 g Lachs (gesalzen)", "gesalzener lachs"),
        ("200 g Lachs (gesalzen, nicht gewürzt)", "gesalzener lachs"),
        ("1 Lachsforelle (warm geräuchert)", "geräucherte lachsforelle"),
        ("1 Seeteufel (geräuchert)", "geräucherter seeteufel"),
        ("200 g Skrei (gesalzen)", "gesalzener skrei"),
        ("200 g Pollack (geräuchert)", "geräucherter pollack"),
        ("200 g Tilapiafilet (geräuchert)", "geräucherter tilapia"),
        ("2 Flundern (geräuchert)", "geräucherte flunder"),
        ("1 Goldbrasse (gesalzen)", "gesalzene goldbrasse"),
        ("4 Heringe (gesalzen)", "gesalzener hering"),
        ("200 g Fisch (gesalzen)", "gesalzene fische"),
        ("200 g Kabeljau (Bio, gesalzen)", "gesalzener kabeljau"),
        ("200 g Kabeljau (aus Norwegen, gesalzen)", "gesalzener kabeljau"),
        ("200 g Kabeljau (getrocknet und gesalzen)", "getrockneter kabeljau"),
        ("200 g Lachs (gesalzen, ohne Pfeffer)", "gesalzener lachs"),
        ("200 g Lachs (geräuchert, mit Pfeffer)", "räucherlachs"),
        ("200 g Lachs (geräuchert, ersatzweise Tofu)", "räucherlachs"),
        ("200 g Tomaten (getrocknet, in Öl)", "getrocknete tomaten"),
        ("200 g Rindfleisch (mariniert)", "mariniertes rindfleisch"),
        ("200 g Lachs (geräuchert) und 1 Gurke", "räucherlachs und 1 gurke"),
        ("1 Gurke und Lachs (geräuchert)", "gurke und räucherlachs"),
        ("1 Tomate, Lachs (geräuchert)", "tomate und räucherlachs"),
        ("1 Tomate, Makrelenfilet (geräuchert)", "tomate und makrelenfilet geräuchert"),
        ("1 Tomate, Rindfleisch (geräuchert)", "tomate und geräuchertes rindfleisch"),
        ("1 Köhler (geräuchert)", "geräucherter seelachs"),
        ("2 Köhlerfilets (gesalzen)", "gesalzener seelachs"),
        ("200 g LACHS (GESALZEN)", "gesalzener lachs"),
        ("KABELJAU (NORWEGISCHER WILDFANG, GESALZEN)", "gesalzener kabeljau"),
        ("200 g Kabeljau (gesalzen, gewässert)", "gesalzener kabeljau"),
        ("200 g Kabeljau (gesalzen, gewässert, paniert)", "gesalzener kabeljau"),
        ("200 g Lachs (gesalzen, nicht gebraten)", "gesalzener lachs"),
        ("Vegane Butter und Lachs (geräuchert)", "vegane butter und räucherlachs"),
        ("Lachs (geräuchert), vegane Butter", "räucherlachs und vegane butter"),
    ],
)
def test_form_in_brackets_names_the_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("200 g Lachs (nicht geräuchert)", "lachs"),
        ("200 g Lachs (frisch oder geräuchert)", "lachs"),
        ("200 g Lachs (vegan, geräuchert)", "lachs"),
        ("200 g Lachs (geräuchert, vegan)", "lachs"),
        ("200 g Lachs (gesalzen und gepfeffert)", "lachs"),
        ("200 g Lachs (gepfeffert und gesalzen)", "lachs"),
        ("200 g Lachs (gewürzt, gesalzen)", "lachs"),
        ("200 g Lachs (gesalzen und mit Pfeffer gewürzt)", "lachs"),
        ("200 g Lachs (gesalzen, gehäutet, kräftig gewürzt)", "lachs"),
        ("200 g Kabeljau (gewürzt und gesalzen)", "kabeljau"),
        ("200 g Lachs, gepfeffert und gesalzen", "lachs"),
        ("200 g Lachs, gesalzen und gepfeffert", "lachs"),
        ("200 g Lachs, gesalzen und mit Pfeffer gewürzt", "lachs"),
        ("200 g Lachs (gesalzen und mit Pfeffer bestreut)", "lachs"),
        ("200 g Lachs (mit Pfeffer, gesalzen)", "lachs"),
        ("200 g Lachs (gesalzen, Pfeffer)", "lachs"),
        ("200 g Lachs, gesalzen, mit Pfeffer", "lachs"),
        ("200 g Lachs (gewaschen, gesalzen)", "lachs"),
        ("200 g Fischfilet (gesäubert, gesäuert, gesalzen)", "fischfilet"),
        ("200 g Fischfilet (mit Zitrone beträufelt, gesalzen)", "fischfilet"),
        ("200 g Kabeljau (gewaschen, trocken getupft, gesalzen)", "kabeljau"),
        ("200 g Kabeljau (frisch, gesalzen)", "kabeljau"),
        ("200 g Lachs (leicht gesalzen)", "lachs"),
        ("200 g Lachs (mild gesalzen)", "lachs"),
        ("200 g Lachs (in Streifen)", "lachs"),
        ("200 g Tintenfisch (geräuchert)", "tintenfisch"),
        ("200 g Tofu (geräuchert)", "tofu"),
        ("200 g Räucherlachs (geräuchert)", "räucherlachs"),
        ("50 g Butter (gesalzen)", "butter"),
        ("200 g Veganer Lachs (geräuchert)", "veganer lachs"),
        ("200 g Veganer Bio Lachs (geräuchert)", "veganer bio lachs"),
        ("200 g Lachs (geräuchert), vegan", "lachs"),
        ("200 g Soja-Lachs (geräuchert)", "soja-lachs"),
        ("200 g LACHS (GESALZEN UND GEPFEFFERT)", "lachs"),
        ("200 g LACHS (GEWASCHEN, GESALZEN)", "lachs"),
        ("200 g Lachs (gesalzen, in Mehl gewendet)", "lachs"),
        ("200 g Lachs (gesalzen, mit Zitrone beträufelt)", "lachs"),
        ("200 g Lachs, gesalzen und gebraten", "lachs"),
        ("4 Forellen, gesalzen und mehliert", "forellen"),
    ],
)
def test_other_notes_leave_the_food_as_it_is(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("100 g Speck (alternativ Tofu, geräuchert)", "speck oder tofu"),
        ("200 g Lachs (alternativ Forelle, geräuchert)", "lachs oder räucherforelle"),
        ("200 g Rindfleisch (alternativ Tofu, mariniert)", "rindfleisch oder tofu"),
        ("200 g Gurken (alternativ Sellerie, eingelegt)", "gurken oder eingelegter sellerie"),
        ("200 g Gurken (oder Sellerie, sauer eingelegt)", "gurken oder eingelegter sellerie"),
        (
            "200 g Zwiebeln, eingelegt (oder Sellerie, eingelegt)",
            "eingelegte zwiebeln oder eingelegter sellerie",
        ),
        (
            "200 g Gurken (oder Sellerie, eingelegt), Tomaten",
            "gurken und eingelegter sellerie und tomate",
        ),
        ("100 g Speck (ersatzweise Tofu, geräuchert)", "speck oder tofu"),
        ("100 g Speck (wahlweise Tofu, geräuchert)", "speck oder tofu"),
        ("100 g Speck (alternativ: Tofu, geräuchert)", "speck oder tofu"),
        ("100 g Speck (Alternative: Tofu, geräuchert)", "speck"),
    ],
)
def test_the_form_of_another_food_in_the_bracket_stays_with_it(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("200 g Zwiebeln (rot, sauer eingelegt)", "eingelegte zwiebeln"),
        ("200 g Gurken (eingelegt in Essig)", "essiggurke"),
        ("200 g Gurken (eingelegt in Milch)", "gurken"),
        ("200 g Gurken (eingelegt in Milch kalt)", "gurken"),
        ("200 g Gurken (klein, eingelegt in Buttermilch)", "gurken"),
        ("200 g Gurken (eingelegt in Wasser)", "gurken"),
        ("200 g Gurken (oder Sellerie), eingelegt", "eingelegte gurken und eingelegter sellerie"),
        ("200 g Gurken (und Sellerie, eingelegt)", "eingelegte gurken und eingelegter sellerie"),
        ("200 g Gurken (& Sellerie, eingelegt)", "eingelegte gurken und eingelegter sellerie"),
    ],
)
def test_pickled_vegetables_in_a_bracket(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    "note",
    [
        "eingelegt in Milch und Sojasauce",
        "eingelegt in Milch, mit Sojasauce mariniert",
        "eingelegt in Milch und mit Sojasauce gexyzt",
        "eingelegt in Milch mit Parmesan",
        "eingelegt in Joghurt und Tomatenmark",
        "eingelegt in Buttermilch und Rotwein",
        "klein, eingelegt in Milch und Sojasauce",
        *(
            f"{joining} {food}, eingelegt in Milch"
            for joining in ("und", "/", "mit")
            for food in ("Sauerkraut", "Thunfisch", "Lachs", "Tofu")
        ),
        "mit Sellerie, eingelegt in Milch",
        "mit Zwiebeln, eingelegt in Milch",
    ],
)
def test_a_soaked_vegetable_stays_strict_next_to_a_food_nobody_reads(note: str) -> None:
    assert parse_ingredient(f"200 g Gurken ({note})").name == "essiggurke"
    assert "essiggurke" in parse_ingredient(f"Salz, Gurken ({note}), Tomaten").name


def test_a_soaked_vegetable_stays_strict_in_front_of_a_step_nobody_reads() -> None:
    line = "200 g Gurken (eingelegt in Milch), mit Sojasauce mariniert"
    assert parse_ingredient(line).name == "essiggurke"
    assert parse_ingredient("200 g Gurken (eingelegt in Milch), abgetropft").name == "gurken"


def test_a_food_between_the_vegetable_and_its_milk_keeps_the_gap() -> None:
    name = parse_ingredient("200 g Gurken, mit Sojasauce, eingelegt in Milch").name
    assert "eingelegt" in name


def test_salted_and_smoked_fish_behind_a_comma() -> None:
    assert parse_ingredient("200 g Kabeljau, gesalzen").name == "gesalzener kabeljau"
    assert parse_ingredient("1 Lachsforelle, warm geräuchert").name == "geräucherte lachsforelle"
    assert parse_ingredient("1 Heilbutt, geräuchert").name == "geräucherter heilbutt"


def _is_fish_with_a_word_in_front(name: str) -> bool:
    """Whether an entry of ``traits.json`` still reads the fish behind "geräucherter"."""
    fish = name.translate(str.maketrans({"ä": "ae", "ö": "oe", "ü": "ue", "ß": "ss"}))
    return any(
        {
            "part": key in fish,
            "suffix": fish.endswith(key),
            "prefix": fish.startswith(key),
            "word": fish == key,
            "cuts": fish == key,
        }.get(match, False)
        for key, match in _FISH_ENTRIES
    )


_TRAITS = Path(__file__).parents[2] / "src" / "DAOlicious.Knowledge" / "data" / "traits.json"
_FISH_ENTRIES = re.findall(
    r'"key": "([^"]+)",\s*"match": "(\w+)",\s*"contains": \["Fish"',
    _TRAITS.read_text(encoding="utf-8"),
)


@pytest.mark.parametrize("fish", [fish for fish, _ in FISH_ENDINGS] + ["köhler"])
@pytest.mark.parametrize("form", ["geräuchert", "gesalzen", "gebeizt"])
def test_every_kept_fish_still_counts_as_fish(fish: str, form: str) -> None:
    name = parse_ingredient(f"1 {fish.capitalize()} ({form})").name
    assert name != fish
    assert any(_is_fish_with_a_word_in_front(word) for word in name.split())


def test_a_long_line_in_capitals_is_read_at_once() -> None:
    line = "KABELJAU (NORWEGISCHER WILDFANG MSCQABCDEFGHIJKLMNOPQRSTUVWXYZ 1%, GESALZEN)"
    start = time.perf_counter()
    assert parse_ingredient(line).name == "kabeljau"
    assert time.perf_counter() - start < 1
