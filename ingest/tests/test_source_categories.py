"""The portal's own categories are stored, so re-rating can settle a cut's species from them."""

from __future__ import annotations

import json
import sqlite3
from pathlib import Path
from typing import Any

from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.write_db import create_schema, upsert_recipe

NOW = "2026-12-11T00:00:00+00:00"


def _recipe(**extra: Any) -> dict[str, Any]:
    return {
        "id": "web-1",
        "title": "Curry mit Reis",
        "source_url": "https://example.org/web-1",
        "verdict": 0,
        "has_unfixable_core": False,
        **extra,
    }


def _stored(conn: sqlite3.Connection) -> str | None:
    row = conn.execute("SELECT source_categories_json FROM recipes WHERE id = 'web-1'").fetchone()
    return row[0]


def test_categories_are_stored_and_kept_by_a_path_that_knows_none(tmp_path: Path) -> None:
    conn = sqlite3.connect(str(tmp_path / "recipes.db"))
    create_schema(conn)

    upsert_recipe(conn, _recipe(source_categories=["Hauptspeise", "Geflügel"]), NOW)
    assert json.loads(_stored(conn) or "null") == ["Hauptspeise", "Geflügel"]

    upsert_recipe(conn, _recipe(), NOW)  # an edit or a photo path: no categories known
    assert json.loads(_stored(conn) or "null") == ["Hauptspeise", "Geflügel"]

    upsert_recipe(conn, _recipe(source_categories=[]), NOW)  # a re-import: the page has none now
    assert json.loads(_stored(conn) or "null") == []


def test_column_is_added_to_an_older_table(tmp_path: Path) -> None:
    conn = sqlite3.connect(str(tmp_path / "old.db"))
    conn.execute(
        "CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL,"
        " verdict INTEGER NOT NULL, has_unfixable_core INTEGER NOT NULL,"
        " ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL, ingested_at TEXT NOT NULL)"
    )
    create_schema(conn)
    upsert_recipe(conn, _recipe(), NOW)
    assert _stored(conn) is None


def test_scorer_input_carries_the_categories() -> None:
    raw = {"title": "Curry", "ingredients": ["400 g Brustfilet"], "source_categories": ["Geflügel"]}
    assert build_recipe_dict("u", "web-1", raw)["source_categories"] == ["Geflügel"]
    assert (
        build_recipe_dict("u", "web-1", {"title": "Curry", "ingredients": []})["source_categories"]
        == []
    )
