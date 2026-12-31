"""Tests for the foods a sentence names and what the ingredient list has for them."""

from __future__ import annotations

import re
from collections import defaultdict

import pytest

from daolicious_ingest.carried_traits import GUARDED, LACTOSE, carried_by
from daolicious_ingest.departments import normalize
from daolicious_ingest.known_foods import read_data
from daolicious_ingest.step_foods import is_unlisted_food, names_food, unlisted_foods


def _asked(sentence: str, listed: str, dish: str = "") -> list[str]:
    return unlisted_foods(sentence, set(normalize(listed).split()), normalize(dish).split())


@pytest.mark.parametrize(
    ("sentence", "listed"),
    [
        ("Crème fraîche unterrühren.", "Creme fraiche"),
        ("Den Hefeteig gehen lassen.", "Mehl Hefe"),
        ("Den Blätterteig ausrollen.", "Blätterteigplatten"),
        ("Die Nudeln abgiessen.", "Spaghetti"),
        ("Den Käse darüberstreuen.", "Parmesan"),
        ("Den Quark verrühren.", "Magerquark"),
        ("Mit Brühe ablöschen.", "Gemüsebouillon"),
        ("Den Fisch anbraten.", "Lachsfilet"),
        ("Das Poulet anbraten.", "Hähnchenbrust"),
        ("Zimt und Mais dazu.", "Zimtstange Maiskörner"),
        ("Den Safranreis anrichten.", "Safran Reis"),
        ("Das Eigelb verquirlen, Eischnee unterheben.", "Eier"),
        ("Die Apfelspalten verteilen.", "4 Äpfel"),
        ("Die Nüsse hacken.", "1 Haselnuss"),
        ("Mit Muskatnuss abschmecken.", "Muskat"),
        ("Die Paprikaschote entkernen.", "1 rote Paprika"),
        ("Die Lasagneblätter einschichten.", "Lasagneplatten"),
        ("Die Lasagneplatten einschichten.", "Lasagneblätter"),
        ("Die Arbeitsfläche mit Mehl bestäuben.", "Weizenmehl Reismehl"),
        ("Die Arbeitsfläche mit Mehl bestäuben.", "Dinkelmehl"),
        ("Die Arbeitsfläche mit Mehl bestäuben.", "Dinkelvollkornmehl"),
        ("Die Nudeln abgiessen.", "Reisnudeln"),
        ("Die Nüsse hacken.", "Erdnüsse"),
        ("Mit Zimt bestäuben, Brühe zugeben.", "Zimtpulver Gemüsebrühpulver"),
        ("Das Kartoffelpüree anrichten.", "Kartoffeln"),
        ("Die Nüsse unterheben.", "Walnüsse"),
        ("Die Nüsse unterheben.", "Haselnusskerne"),
        ("Die Walnüsse hacken.", "Walnusskerne"),
        ("Die Walnüsse hacken.", "Walnusshälften"),
        ("Die Erdnüsse hacken.", "1 Erdnuss"),
        ("Die Apfelspalten und die Äpfel verteilen.", "1 Apfel"),
    ],
)
def test_the_list_has_it_under_another_name(sentence: str, listed: str) -> None:
    assert _asked(sentence, listed) == []


@pytest.mark.parametrize(
    ("sentence", "listed", "asked"),
    [
        ("Die Milch erwärmen.", "Hafermilch", ["Milch"]),
        ("Die Butter schmelzen.", "Erdnussbutter Buttermilch", ["Butter"]),
        ("Die Buttermilch zugeben.", "Butter Milch", ["Buttermilch"]),
        ("Den Käse reiben.", "Leberkäse", ["Käse"]),
        ("Die Arbeitsfläche mit Mehl bestäuben.", "Reismehl", ["Mehl"]),
        ("Die Arbeitsfläche mit Mehl bestäuben.", "Maismehl Mandelmehl", ["Mehl"]),
        ("Die Arbeitsfläche mit Mehl bestäuben.", "Reisvollkornmehl", ["Mehl"]),
        ("Die Arbeitsfläche mit Mehl bestäuben.", "Sorghummehl Bananenmehl", ["Mehl"]),
        ("Die Nüsse unterheben.", "Muskatnuss Kokosnuss Tigernuss Betelnuss", ["Nüsse"]),
        ("Eine Nuss darauflegen.", "Muskatnuss Kokosnüsse Tigernüsse Kokosnuss", ["Nuss"]),
        ("Die Nüsse unterheben.", "Nussöl", ["Nüsse"]),
        ("Eine Nuss darauflegen.", "Nussöl", ["Nuss"]),
        ("Die Erdnüsse hacken.", "Erdnussöl", ["Erdnüsse"]),
        ("Die Haselnüsse hacken.", "Haselnussöl", ["Haselnüsse"]),
        ("Die Walnüsse hacken.", "Walnussöl", ["Walnüsse"]),
        ("Die Äpfel schälen.", "Granatapfel Erdapfel Apfelsaft Apfelmus", ["Äpfel"]),
        ("Den Apfel schälen.", "Granatapfel Erdäpfel Apfelsaft Apfelmus", ["Apfel"]),
        ("Die Würste braten.", "Wurstgewürz", ["Würste"]),
        ("Die Früchte verteilen.", "Fruchtessig", ["Früchte"]),
        ("Das Brot rösten.", "Brötchen", ["Brot"]),
        ("Die Butter schmelzen.", "Heilbutt Heilbuttfilets Hagebutten", ["Butter"]),
        ("Den Käse reiben.", "Fleischkäse Pflanzenkäse", ["Käse"]),
        ("Die Sahne schlagen.", "Pflanzensahne", ["Sahne"]),
        ("Den Quark verrühren.", "Pflanzenquark", ["Quark"]),
        ("Die Milch erwärmen.", "Pflanzenmilch", ["Milch"]),
        ("Die Butter schmelzen.", "Pflanzenbutter", ["Butter"]),
        ("Weizenmehl und Weizen mahlen.", "Buchweizenmehl Buchweizen", ["Weizenmehl", "Weizen"]),
        ("Den Griess einrühren.", "Maisgriess Hirsegriess Reisgriess", ["Griess"]),
        ("Die Arbeitsfläche mit Mehl bestäuben.", "Roggenmehl Gerstenmehl", ["Mehl"]),
        ("Die Eier trennen.", "Eierschwämmli Eierschwämme", ["Eier"]),
        ("Die Nüsse unterheben.", "Nüsslisalat Nüssli Piniennüsse Zedernnüsse", ["Nüsse"]),
        ("Die Nüsse unterheben.", "Pfeffernüsse Kalbsnuss Butternuss", ["Nüsse"]),
        ("Eine Nuss darauflegen.", "Butternuss Kalbsnuss", ["Nuss"]),
        ("Die Mandeln rösten.", "Erdmandeln", ["Mandeln"]),
        ("Mit Vanilleeis und Vanillesauce servieren.", "Vanille", ["Vanilleeis", "Vanillesauce"]),
        ("Mit Haselnusseis servieren.", "Haselnüsse", ["Haselnusseis"]),
        ("Mit Walnusseis servieren.", "Walnüsse", ["Walnusseis"]),
        ("Mit Sojasauce ablöschen.", "Soja", ["Sojasauce"]),
        ("Den Fisch anbraten.", "Tintenfisch", ["Fisch"]),
        ("Die Nudeln abgiessen.", "Spaghettikürbis", ["Nudeln"]),
        ("Den Blätterteig ausrollen.", "Mehl", ["Blätterteig"]),
        ("Den Mürbeteig ausrollen.", "mehligkochende Kartoffeln", ["Mürbeteig"]),
        ("Die Eier trennen.", "Eiernudeln", ["Eier"]),
        ("Crème fraîche unterrühren.", "Creme", ["Crème fraîche"]),
    ],
)
def test_a_food_that_only_sounds_like_one_of_the_list_is_asked(
    sentence: str, listed: str, asked: list[str]
) -> None:
    assert _asked(sentence, listed) == asked


@pytest.mark.parametrize(
    ("food", "made_of_it"),
    [
        ("Oliven", "Olivenöl"),
        ("Pistazien", "Pistazienöl"),
        ("Sojabohnen", "Sojabohnenöl"),
        ("Kürbis", "Kürbiskernöl"),
        ("Orangen", "Orangensaft"),
        ("Apfel", "Apfelsaft"),
        ("Himbeeren", "Himbeeressig"),
        ("Tomaten", "Tomatenmark"),
        ("Kürbis", "Kürbismark"),
        ("Tomaten", "Tomatenpüree"),
        ("Kürbis", "Kürbispüree"),
        ("Oliven", "Olivenpaste"),
        ("Sesam", "Sesampaste"),
        ("Tomaten", "Tomatensauce"),
        ("Soja", "Sojasauce"),
        ("Tomaten", "Tomatenpulver"),
        ("Eiweiss", "Eiweisspulver"),
        ("Maronen", "Maronencreme"),
        ("Kokos", "Kokoscreme"),
        ("Orangen", "Orangensirup"),
        ("Holunder", "Holundersirup"),
        ("Orangen", "Orangenlikör"),
        ("Mandeln", "Mandeldrink"),
        ("Pistazien", "Pistaziendrink"),
        ("Zitronen", "Zitronenessenz"),
        ("Vanille", "Vanilleessenz"),
        ("Mandeln", "Mandelmus"),
        ("Pistazien", "Pistazienaroma"),
        ("Tomaten", "Tomatenextrakt"),
        ("Orangen", "Orangengewürz"),
    ],
)
def test_what_is_made_of_a_food_does_not_say_it_is_there(food: str, made_of_it: str) -> None:
    assert _asked(f"Die {food} zugeben.", made_of_it) == [food]


#: Pairs that are meant to pass although the listed food holds less: noodles of another flour,
#: peanuts for "die Nüsse", a dough made of the flour in the list, and "Eckli", which is a shape.
_ACCEPTED = (
    (r"nudel$", r"nudel$"),
    (r"^n(?:uss|uesse)$", r"^erdn(?:uss|uesse)$"),
    (r"teig", r"(?:mehl|griess)$"),
    (r"^eckli$", r"oeckli$"),
)


def test_no_listed_food_hides_an_allergen_of_a_step() -> None:
    """Every name of the knowledge data against every other: read here from the entry itself, not by
    the matching the code uses."""
    holds, may = _names_with_what_they_hold()
    hidden = [
        (food, other)
        for food, traits in holds.items()
        if traits and names_food(food)
        for other in holds
        if other != food
        # Only names that share their beginning, or hold it, can be taken for each other.
        and (food[:3] in other or food[0] == other[0] or food[:2] in other[-9:])
        and not traits <= holds[other] | may[other]
        and not is_unlisted_food(food, {other})
        and not any(re.search(a, food) and re.search(b, other) for a, b in _ACCEPTED)
    ]
    assert hidden == []


def _names_with_what_they_hold() -> tuple[dict[str, set[str]], dict[str, set[str]]]:
    guarded = GUARDED - {"Honey", "Alcohol", "Insects"}
    holds: dict[str, set[str]] = defaultdict(set)
    may: dict[str, set[str]] = defaultdict(set)
    for entry in read_data("traits.json")["entries"]:
        if entry["match"] in {"part", "word", "name", "suffix"}:
            name = normalize(entry["key"])
            holds[name] |= guarded & set(entry.get("contains", []))
            may[name] |= guarded & set(entry.get("may", []))
            if entry.get("lactose", "None") != "None":
                holds[name].add(LACTOSE)
    entries = set(holds)
    for row in read_data("lactose.json"):
        if row["load"] != "None":
            holds[normalize(row["canonicalName"])].add(LACTOSE)
    for group in read_data("allergen-free.json")["groups"]:
        for food in group["foods"]:
            holds[normalize(food)] |= set()
    for row in read_data("substitutions.json"):
        name = normalize(row["fromCanonical"])
        # Says nothing of what the food holds, so only a name inside it can tell.
        if name not in entries:
            may[name] |= carried_by(name).any
            holds[name] |= set()
    words = [name for name in holds if " " not in name]
    return {name: holds[name] for name in words}, may


def test_what_is_baked_may_be_named_after_the_dish() -> None:
    assert _asked("Die Muffins auskühlen lassen.", "Mehl", "Apfelmuffins") == []
    assert _asked("Mit Brot servieren.", "Linsen", "Linsensuppe") == ["Brot"]


def test_the_dish_of_the_title_is_made_of_the_list() -> None:
    listed = "Apfel Mehl Butter Milch Eier Mandeln"
    assert _asked("Den Apfelstrudel backen.", listed, "Apfelstrudel") == []
    assert _asked("Den Apfelstrudel backen.", "Apfel", "Apfelstrudel") == ["Apfelstrudel"]


#: Names of the knowledge data that a step may use without being asked about, and why.
_NOT_ASKED = {
    "kuchen": "the dish itself",
    "torte": "the dish itself",
    "torten": "the dish itself",
    "teig": "made of the list",
    "boden": "part of the dish, or of the pot",
    "ecke": "a shape",
    "eckchen": "a shape",
    "stange": "a shape",
    "staengel": "part of a herb",
    "fett": "whatever is in the pan",
    "dressing": "made of the list",
    "gemuese": "whatever the list has",
    "gemuese allgemein": "whatever the list has",
    "gemischtes gemuese": "whatever the list has",
    "buntes gemuese": "whatever the list has",
    "frisches gemuese": "whatever the list has",
}


def test_every_food_with_an_allergen_is_asked_when_the_list_has_nothing() -> None:
    silent = {
        normalize(entry["key"])
        for entry in read_data("traits.json")["entries"]
        if entry["match"] != "beforeCut"
        and not entry.get("coating")
        and (
            GUARDED & {*entry.get("contains", []), *entry.get("may", [])}
            or entry.get("lactose", "None") != "None"
        )
        and not _asked(f"Dann {entry['key'].title()} zugeben.", "")
    }
    assert silent == set(_NOT_ASKED)


@pytest.mark.parametrize(
    "food",
    [
        "Topfen",
        "Topfens",
        "Räucherfischstäbchen",
        "Suppengrün",
        "Weizenschrot",
        "Roggenschrot",
        "Dinkelschrot",
        "Loup de mer",
        "Dulce de leche",
        "Süsskartoffelgratin",
        "Fleisch",
        "Knochen",
    ],
)
def test_a_food_that_looks_like_something_else_is_asked(food: str) -> None:
    listed = "Kartoffeln Zwiebel Rapsöl"
    assert _asked(f"Dann {food} zugeben und kurz ziehen lassen.", listed) == [food]


@pytest.mark.parametrize(
    "word",
    ["Topf", "Töpfen", "Kochtopf", "Wasser", "Kochwasser", "Fleischwolf", "Stäbchen", "Stopfen"],
)
def test_equipment_and_water_are_not_asked(word: str) -> None:
    assert _asked(f"Mit {word} weiterarbeiten.", "Kartoffeln") == []


@pytest.mark.parametrize(
    ("sentence", "listed", "asked"),
    [
        ("Das Fleisch anbraten.", "Rindsgulasch", []),
        ("Die Knochen auslösen.", "Pouletschenkel", []),
        ("Das Fleisch anbraten.", "Sojahack", ["Fleisch"]),
        ("Den Braten in den Ofen schieben.", "Kartoffeln", ["Braten"]),
        ("Den Braten in den Ofen schieben.", "Schweinsbraten", []),
        ("Zum Braten Öl erhitzen.", "Kartoffeln", []),
        ("Beim scharfen Braten wenden.", "Kartoffeln", []),
        ("Nach dem Braten ruhen lassen.", "Kartoffeln", []),
        ("Die Kartoffeln braten.", "Kartoffeln", []),
    ],
)
def test_meat_in_general_is_asked_when_the_list_has_none(
    sentence: str, listed: str, asked: list[str]
) -> None:
    assert _asked(sentence, listed) == asked


def test_a_name_of_several_words_is_explained_by_the_list() -> None:
    assert _asked("Den Loup de mer braten.", "Loup de mer") == []
    assert _asked("Den Pizza Teig ausrollen.", "Mehl") == []
    listed = "Mehl Butter Mandeln"
    assert _asked("Die Linzer Torte backen.", listed, "Linzer Torte") == []
    assert _asked("Die Linzer Torte backen.", "Mehl", "Linzer Torte") == ["Linzer Torte"]
