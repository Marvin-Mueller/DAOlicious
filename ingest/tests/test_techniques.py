"""Kitchen techniques tagged on the stored German steps (docs/features/techniques.md, wish 34b)."""

from __future__ import annotations

import json
import sqlite3

from daolicious_ingest import techniques
from daolicious_ingest.write_db import create_schema, upsert_recipe


def test_tags_sweat_with_its_offset():
    steps = ["Zwiebel würfeln.", "Öl erhitzen. Knoblauch kurz anschwitzen, dann Zucchini zugeben."]

    at = steps[1].index("anschwitzen")
    assert techniques.tag(steps) == [{"step": 1, "at": at, "id": "sweat"}]


def test_glasig_duensten_and_al_dente_and_poaching():
    steps = [
        "Zwiebeln darin glasig dünsten.",
        "Die Pasta nach Packungsangabe al dente kochen.",
        "Hähnchen einlegen und bei niedriger Hitze gar ziehen lassen.",
    ]

    assert [t["id"] for t in techniques.tag(steps)] == ["sweat", "al-dente", "poach"]


def test_unless_rules_out_steeping_tea_and_marinating():
    steps = [
        "Den Tee 5 Minuten ziehen lassen.",
        "Das Fleisch über Nacht im Kühlschrank ziehen lassen.",
    ]

    assert techniques.tag(steps) == []


def test_ziehen_lassen_is_poaching_only_in_a_liquid():
    steps = [
        "Die Sauce 10 Minuten ziehen lassen.",
        "Die Gewürze im Öl ziehen lassen.",
        "Die Suppe vom Herd nehmen und ziehen lassen.",
        "Die Klösse ins siedende Salzwasser geben und 15 Minuten ziehen lassen.",
        "Den Fisch in der Gemüsebrühe ziehen lassen.",
    ]

    assert [(t["step"], t["id"]) for t in techniques.tag(steps)] == [(3, "poach"), (4, "poach")]


def test_unless_only_counts_in_the_same_sentence():
    steps = ["Salat waschen. Das Ei im siedenden Wasser 4 Minuten pochieren."]

    assert [t["id"] for t in techniques.tag(steps)] == ["poach"]


def test_word_boundaries_and_case():
    assert techniques.tag(["Anschwitzen lassen."])[0]["at"] == 0
    assert techniques.tag(["Die Pochierflüssigkeit abgießen."]) == []


def test_one_per_technique_and_at_most_three_per_step_in_text_order():
    step = (
        "Zwiebel anschwitzen, mit Wein ablöschen, Spinat blanchieren, "
        "Eischnee unterheben und nochmals anschwitzen."
    )

    tags = techniques.tag([step])

    assert [t["id"] for t in tags] == ["sweat", "deglaze", "blanch"]
    assert tags == sorted(tags, key=lambda t: t["at"])


def test_ignores_empty_and_non_text_steps():
    assert techniques.tag(["", None, 3, "   "]) == []


def test_every_id_is_lowercase_with_hyphens():
    ids = techniques.known_ids()
    assert all(id_.replace("-", "").isalpha() and id_ == id_.lower() for id_ in ids)


def test_upsert_stores_the_tags():
    conn = sqlite3.connect(":memory:")
    create_schema(conn)
    recipe = {
        "id": "r",
        "title": "Pasta",
        "source_url": "",
        "verdict": 0,
        "has_unfixable_core": False,
        "ingredients": [],
        "flags": [],
        "instructions": ["Pasta al dente kochen."],
    }

    upsert_recipe(conn, recipe, "2026-12-08T10:00:00Z")

    (stored,) = conn.execute("SELECT techniques_json FROM recipes WHERE id = 'r'").fetchone()
    assert json.loads(stored) == [{"step": 0, "at": 6, "id": "al-dente"}]


def test_variant_table_gets_the_column_on_an_old_file():
    conn = sqlite3.connect(":memory:")
    create_schema(conn)
    conn.execute("ALTER TABLE recipe_variants DROP COLUMN techniques_json")

    create_schema(conn)

    columns = {row[1] for row in conn.execute("PRAGMA table_info(recipe_variants)")}
    assert "techniques_json" in columns
