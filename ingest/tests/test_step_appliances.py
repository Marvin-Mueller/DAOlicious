"""Which steps need the oven (docs/features/one-field.md)."""

import json
import sqlite3

import pytest

from daolicious_ingest import step_appliances
from daolicious_ingest.write_db import create_schema, upsert_recipe


@pytest.mark.parametrize(
    "step",
    [
        "Den Backofen auf 180 Grad vorheizen.",
        "Im Ofen 20 Minuten garen.",
        "Bei 200 °C Ober-/Unterhitze goldbraun werden lassen.",
        "Mit Käse bestreuen und überbacken.",
        "Den Kuchen 45 Minuten backen.",
        "Auf ein Blech mit Backpapier legen.",
        "Bake for 20 minutes until golden.",
        "Preheat the oven to 350F.",
        "Hornear 30 minutos.",
        "Precalentar el horno.",
        "Backrohr auf 180 °C vorheizen.",
        "Ins vorgeheizte Rohr schieben.",
        "Bei 180 °C 20 Minuten garen.",
        "In der Pfanne anbraten und bei 160 Grad fertig garen.",
        "Mit Öl beträufeln und bei 200 °C 20 Minuten garen.",
        "Roast for 20 minutes at 400F.",
        "Im Bachofe bache.",
        "Eine Form mit Fett ausstreichen, Teig einfüllen und 45 Minuten backen.",
        "Unter dem heißen Grill bräunen.",
    ],
)
def test_a_step_in_the_oven_needs_it(step):
    assert step_appliances.needs_oven(step)


@pytest.mark.parametrize(
    "step",
    [
        "Die Zucchini in der Pfanne braten.",
        "Die Pfannkuchen nacheinander in Butter backen.",
        "Den Teig im heißen Öl ausbacken.",
        "Die Waffeln im Waffeleisen backen.",
        "In eine mit Backpapier ausgelegte Form füllen und fest werden lassen.",
        "Mit ofenfrischem Brot servieren.",
        "Mehl und Backpulver mischen.",
        "In der Heißluftfritteuse 12 Minuten garen.",
        "Add the baking powder and stir.",
        "Cook in the air fryer for 10 minutes.",
        "Serve in an ovenproof bowl.",
        "Return the chicken back to the pan.",
        "Im Airfryer 10 Minuten backen.",
        "Im Airfryer bei 180 °C 10 Minuten garen.",
        "Das Öl auf 170 °C erhitzen.",
        "Zucker und Wasser bis 118 °C kochen, Thermometer benutzen.",
        "Mit Rohrzucker bestreuen.",
        "Auf dem Grill backen.",
        "",
        None,
    ],
)
def test_a_step_elsewhere_does_not(step):
    assert not step_appliances.needs_oven(step)


def test_baking_goes_on_in_the_pan_it_began_in():
    steps = ["Teig in der Pfanne 5 Minuten backen.", "Wenden und fertig backen."]
    assert step_appliances.tag(steps) == [[], []]
    assert step_appliances.tag([*steps, "Im Ofen warm halten."])[2] == ["oven"]
    assert step_appliances.tag(["Nüsse in der Pfanne rösten.", "45 Minuten backen."])[1] == ["oven"]


def test_the_tag_stands_beside_the_one_for_children():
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
        "instructions": ["Im Ofen rösten.", "Abkühlen lassen."],
    }

    upsert_recipe(conn, recipe, "2026-12-08T10:00:00Z")

    (stored,) = conn.execute("SELECT step_tags_json FROM recipes WHERE id = 'r'").fetchone()
    assert json.loads(stored) == [["oven"], []]
