"""Steps children can help with, tagged at ingest (docs/plans/kids.md point 5, wish 26b stage 4)."""

from __future__ import annotations

import json
import re
import sqlite3

import pytest

from daolicious_ingest import kids_steps
from daolicious_ingest.write_db import create_schema, upsert_recipe


@pytest.mark.parametrize(
    "step",
    [
        "Salat waschen und trocken schleudern.",
        "Alle Zutaten für das Dressing verrühren.",
        "Mehl, Zucker und Butter zu einem glatten Teig verkneten.",
        "Basilikum zupfen und darüber streuen.",
        "Schnittlauch darüber streuen.",
        "Wash the lettuce.",
        "Mix the flour with the sugar.",
        "Mezclar la harina con el azúcar.",
    ],
)
def test_safe_actions_without_danger_are_tagged(step):
    assert kids_steps.can_help(step)


@pytest.mark.parametrize(
    "step",
    [
        "Zwiebel fein würfeln.",
        "Den Teig 20 Minuten backen.",
        "Öl in einer Pfanne erhitzen und die Zutaten verrühren.",
        "Die Hähnchenbrust waschen und trocken tupfen.",
        "Kartoffeln waschen und schälen.",
        "Den Parmesan reiben und unterrühren.",
        "Alles im Mixer fein pürieren.",
        "Die Butter schmelzen und mit dem Mehl verrühren.",
        "Die Sauce unter Rühren aufkochen.",
        "Wash and chop the herbs.",
        "Stir the sauce over low heat.",
        "Lavar y cortar las verduras.",
        "Den Teig auf das Backblech streichen.",
        "Im Wok unter Rühren 2 Minuten garen.",
        "Milch erwärmen und gut verrühren.",
        "Über dem Wasserbad rühren, bis die Schokolade glatt ist.",
        "Stir the sauce in a saucepan until thick.",
        "Stir in the skillet for 2 minutes.",
        "Mix the batter and spread it on the griddle.",
        "Stir the stew in the casserole.",
        "Gemüse im Dampfgarer dämpfen, dann mischen.",
        "Steam the vegetables, then mix.",
        "Alles in den Thermomix geben und mischen.",
        "Alles in der Küchenmaschine mischen.",
        "Im Bräter verteilen.",
        "Kartoffeln waschen und in die Fritteuse geben.",
        "Gurke mit der Mandoline hobeln und mischen.",
        "Schnittlauch mit der Schere zupfen und darüberstreuen.",
        "Mezclar en el wok.",
        "Mezclar al vapor.",
        "Remover al baño maría.",
        "Mezclar en la cacerola.",
        "Repartir sobre la plancha.",
        "Stir and cook until thickened.",
        "Mix everything and cook until thickened.",
        "Gemüse verteilen und zugedeckt garen.",
        "Alles verrühren und schmoren.",
        "Eier pochieren und auf dem Toast verteilen.",
        "Mix the eggs and poach them.",
        "Brot toasten und mit Käse belegen.",
        "Sear the tofu, then stir in the sauce.",
        "Spread on a tray and broil.",
        "Stir in the cream and reduce by half.",
        "Zest the lemon and mix with the sugar.",
        "Tee aufbrühen und Honig einrühren.",
        "Mezclar y dorar las verduras.",
        "Mezclar el guiso.",
        "Zwiebeln anschwitzen und dabei rühren.",
        "Die Butter zerlassen und mit dem Mehl verrühren.",
        "Rühren, bis die Schokolade zerlaufen ist.",
        "Brown the onions, stirring often.",
        "Deglaze with the wine and stir.",
        "Mit Weisswein ablöschen und rühren.",
        "Crack the eggs into the sizzling butter and stir.",
        "Stir until bubbling.",
        "Mit dem Bunsenbrenner abflämmen und bestreuen.",
        "Die Milch aufschäumen und verrühren.",
        "Stir over a medium flame until thick.",
        "Stir on the hob until it thickens.",
        "Stir over medium-low until smooth.",
        "Alles in den Airfryer geben und mischen.",
        "Teig mischen und ins Waffeleisen geben.",
        "Mix the batter and ladle it onto the waffle iron.",
        "Den Spinat zusammenfallen lassen und rühren.",
        "Stir until wilted.",
    ],
)
def test_any_knife_heat_or_raw_meat_rules_the_step_out(step):
    assert not kids_steps.can_help(step)


@pytest.mark.parametrize(
    "step",
    [
        "Stir and cook for 5 minutes.",
        "Gemüse verteilen und zugedeckt 10 Minuten garen.",
        "Alles verrühren und 2 Stunden ruhen lassen.",
        "Mix the eggs and poach for 4 minutes.",
        "Mezclar durante 10 minutos.",
        "Alles 1 h verrühren.",
        "Den Teig eine Minute kneten.",
    ],
)
def test_a_step_with_a_duration_gets_no_tag(step):
    assert not kids_steps.can_help(step)


def test_steps_without_a_safe_action_get_no_tag():
    assert not kids_steps.can_help("Den Teig 30 Minuten ruhen lassen.")
    assert not kids_steps.can_help("")
    assert not kids_steps.can_help(None)


def test_tags_run_parallel_to_the_steps():
    steps = ["Salat waschen.", "Den Teig ruhen lassen.", "", "Kräuter zupfen."]

    assert kids_steps.tag(steps) == [["kids"], [], [], ["kids"]]


def test_a_cold_recipe_gets_its_safe_steps_tagged():
    steps = ["Beeren waschen.", "Joghurt und Haferflocken verrühren.", "Beeren darüber verteilen."]

    assert kids_steps.tag(steps) == [["kids"], ["kids"], ["kids"]]


@pytest.mark.parametrize(
    "steps",
    [
        ["Bring the stock to the boil.", "Stir the soup and season to taste."],
        [
            "Den Backofen auf 180 °C vorheizen.",
            "Mehl und Zucker mischen.",
            "Mit Puderzucker bestreuen.",
        ],
        ["Preheat the oven to 200 °C.", "Mix the flour."],
        ["Die Pfanne vorheizen.", "Eier aufschlagen und rühren."],
        ["Preheat a large skillet over medium heat.", "Crack the eggs and stir."],
        ["Preheat the grill.", "Mix the marinade."],
        ["Wasser aufsetzen.", "Nudeln hineingeben und umrühren."],
        ["Put the water on.", "Mix the sauce."],
        ["Poner agua en una olla.", "Mezclar la salsa."],
        ["Salat waschen.", "Zwiebel fein würfeln.", "Alles mischen."],
        ["Salat waschen.", "Den Teig 30 Minuten ruhen lassen.", "Kräuter zupfen."],
        ["Kräuter zupfen.", "Den Kuchen 40 Minuten backen."],
    ],
)
def test_one_risky_step_keeps_the_whole_recipe_untagged(steps):
    assert kids_steps.tag(steps) == [[] for _ in steps]


@pytest.mark.parametrize(
    "step",
    ["Stir the soup and season to taste.", "Die Suppe umrühren und abschmecken."],
)
def test_a_step_that_reads_cold_is_tagged_only_in_a_cold_recipe(step):
    assert kids_steps.tag([step]) == [["kids"]]
    assert kids_steps.tag(["Bring the stock to the boil.", step]) == [[], []]


@pytest.mark.parametrize(
    ("steps", "ingredients"),
    [
        (
            [
                "Mett mit den Zwiebeln vermischen.",
                "Auf die Brötchenhälften verteilen und mit Pfeffer bestreuen.",
            ],
            [],
        ),
        (["Das Carpaccio auf Tellern verteilen.", "Mit Rucola und Parmesan bestreuen."], []),
        (["Das Tatar mit Eigelb, Kapern und Senf verrühren.", "Auf Tellern anrichten."], []),
        (["Eier aufschlagen und verquirlen."], []),
        (["Alles in einer Schüssel mischen."], ["1 Gurke, gewürfelt"]),
        (["Alles in einer Schüssel mischen."], [{"raw": "200 g Lachs", "name": "Lachs"}]),
        (["Alles verrühren."], ["2 Eier"]),
    ],
)
def test_raw_meat_fish_eggs_or_knife_work_in_steps_or_ingredients_rule_the_recipe_out(
    steps, ingredients
):
    assert kids_steps.tag(steps, ingredients) == [[] for _ in steps]


@pytest.mark.parametrize(
    "ingredient",
    [
        "200 g Pouletbrust",
        "150 g Crevetten",
        "1 Dose Thon",
        "Kalbsschnitzel",
        "Entenbrust",
        "Truthahnbrust",
        "Trutenbrust",
        "Hirschrücken",
        "Miesmuscheln",
        "langostinos",
        "mejillones",
    ],
)
def test_swiss_and_other_meat_or_fish_words_rule_the_recipe_out(ingredient):
    assert kids_steps.tag(["Alles vermischen."], [ingredient]) == [[]]


def test_cold_plain_ingredients_keep_the_tags():
    steps = [
        "Die Beeren waschen.",
        "Joghurt und Haferflocken verrühren.",
        "Die Beeren darüber verteilen.",
    ]
    ingredients = [
        "100 g Haferflocken",
        {"raw": "150 g Joghurt", "name": "Joghurt"},
        "100 g Beeren",
    ]

    assert kids_steps.tag(steps, ingredients) == [["kids"], ["kids"], ["kids"]]


@pytest.mark.parametrize(
    "step",
    [
        "Salat waschen. Auf Tellern anrichten.",
        "Auf Tellern anrichten.",
        "Mix the dressing, then serve.",
    ],
)
def test_every_sentence_of_a_step_needs_a_safe_action(step):
    assert not kids_steps.can_help(step)


def test_every_pattern_compiles():
    data = json.loads(kids_steps._WORDS.read_text(encoding="utf-8"))
    for key in ("safe", "never", "raw", "heat", "duration"):
        for pattern in data[key]:
            re.compile(pattern)


def test_upsert_stores_the_tags():
    conn = sqlite3.connect(":memory:")
    create_schema(conn)
    recipe = {
        "id": "r",
        "title": "Salat",
        "source_url": "",
        "verdict": 0,
        "has_unfixable_core": False,
        "ingredients": [],
        "flags": [],
        "instructions": ["Salat waschen.", "Dressing verrühren."],
    }

    upsert_recipe(conn, recipe, "2026-12-08T10:00:00Z")

    (stored,) = conn.execute("SELECT step_tags_json FROM recipes WHERE id = 'r'").fetchone()
    assert json.loads(stored) == [["kids"], ["kids"]]
