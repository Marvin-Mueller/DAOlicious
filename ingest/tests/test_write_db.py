"""test_write_db.py — TDD tests for write_db.py.

All tests run against a temporary SQLite file via tmp_path.
No network, no subprocess, deterministic.
"""

from __future__ import annotations

import json
import sqlite3

import pytest

from daolicious_ingest.variant_base import base_source
from daolicious_ingest.variant_store import source_hash
from daolicious_ingest.write_db import connect, create_schema, upsert_recipe

# ---------------------------------------------------------------------------
# Fixtures
# ---------------------------------------------------------------------------


@pytest.fixture
def db_conn(tmp_path):
    """Return an SQLite connection to a fresh test DB."""
    db_path = tmp_path / "test_recipes.db"
    conn = sqlite3.connect(str(db_path))
    yield conn
    conn.close()


SAMPLE_RECIPE = {
    "id": "chefkoch-12345",
    "title": "Shakshuka",
    "source_url": "https://www.chefkoch.de/shakshuka",
    "verdict": 2,
    "verdict_name": "Red",
    "has_unfixable_core": True,
    "ingredients": [
        {
            "raw": "4 Tomaten",
            "canonical_name": "tomate",
            "amount": 4.0,
            "unit": "Stück",
            "role": "defining",
        }
    ],
    "flags": [
        {
            "display_name": "Tomate",
            "role": "defining",
            "histamine_class": "Avoid",
            "mechanisms": ["HighHistamineContent", "HistamineLiberator"],
            "freshness_dependent": False,
            "lactose": "None",
            "suggested_substitution": None,
        }
    ],
    "instructions": [
        "Zwiebeln glasig dünsten.",
        "Tomaten zugeben und einkochen.",
        "Eier einschlagen und stocken lassen.",
    ],
    "prep_time_minutes": 20,
    "cook_time_minutes": 15,
    "rest_time_minutes": 480,
    "total_time_minutes": 515,
    "image_path": "/recipe-images/chefkoch-12345.jpg",
}

SAMPLE_INGESTED_AT = "2026-06-10T12:00:00"


# ---------------------------------------------------------------------------
# Schema tests
# ---------------------------------------------------------------------------


class TestCreateSchema:
    def test_creates_recipes_table(self, db_conn):
        create_schema(db_conn)
        cursor = db_conn.execute(
            "SELECT name FROM sqlite_master WHERE type='table' AND name='recipes'"
        )
        assert cursor.fetchone() is not None, "table 'recipes' was not created"

    def test_creates_verdict_index(self, db_conn):
        create_schema(db_conn)
        cursor = db_conn.execute(
            "SELECT name FROM sqlite_master WHERE type='index' AND name='ix_recipes_verdict'"
        )
        assert cursor.fetchone() is not None, "index 'ix_recipes_verdict' is missing"

    def test_schema_idempotent(self, db_conn):
        """Calling create_schema twice must not fail."""
        create_schema(db_conn)
        create_schema(db_conn)  # no error expected

    def test_column_names(self, db_conn):
        create_schema(db_conn)
        cursor = db_conn.execute("PRAGMA table_info(recipes)")
        columns = {row[1] for row in cursor.fetchall()}
        expected = {
            "id",
            "title",
            "source_url",
            "verdict",
            "has_unfixable_core",
            "ingredients_json",
            "flags_json",
            "instructions_json",
            "prep_time_minutes",
            "cook_time_minutes",
            "rest_time_minutes",
            "total_time_minutes",
            "image_path",
            "flags_version",
            "origin",
            "ingested_at",
            "tags_json",
            "first_ingested_at",
            "rules_stamp",
            "servings",
            "nutrition_json",
            "season_json",
            "techniques_json",
            "step_media_json",
            "step_tags_json",
            "source_hash",
            "source_categories_json",
            "finds_json",
        }
        assert expected == columns, f"Fehlende/extra Spalten: {columns ^ expected}"

    def test_instructions_json_column_exists(self, db_conn):
        """instructions_json column must be present after create_schema."""
        create_schema(db_conn)
        cursor = db_conn.execute("PRAGMA table_info(recipes)")
        columns = {row[1] for row in cursor.fetchall()}
        assert "instructions_json" in columns

    def test_migration_adds_column_to_legacy_table(self, db_conn):
        """create_schema must add instructions_json to a pre-existing table that lacks it."""
        # Simulate a legacy table without instructions_json
        db_conn.execute("""
            CREATE TABLE IF NOT EXISTS recipes (
                id                  TEXT PRIMARY KEY,
                title               TEXT NOT NULL DEFAULT '',
                source_url          TEXT NOT NULL DEFAULT '',
                verdict             INTEGER NOT NULL DEFAULT 0,
                has_unfixable_core  INTEGER NOT NULL DEFAULT 0,
                ingredients_json    TEXT NOT NULL DEFAULT '[]',
                flags_json          TEXT NOT NULL DEFAULT '[]',
                ingested_at         TEXT NOT NULL DEFAULT ''
            )
        """)
        db_conn.commit()

        # Column must be absent before migration
        cols_before = {row[1] for row in db_conn.execute("PRAGMA table_info(recipes)")}
        assert "instructions_json" not in cols_before

        # Running create_schema triggers the migration
        create_schema(db_conn)

        cols_after = {row[1] for row in db_conn.execute("PRAGMA table_info(recipes)")}
        assert "instructions_json" in cols_after, "Migration must add instructions_json"

    def test_migration_idempotent(self, db_conn):
        """Running create_schema twice on a table that already has the column must not raise."""
        create_schema(db_conn)
        # Second call must be a no-op (idempotent)
        create_schema(db_conn)

    def test_migration_adds_time_columns_to_legacy_table(self, db_conn):
        """create_schema must add the time columns to a table created before they existed."""
        db_conn.execute("""
            CREATE TABLE IF NOT EXISTS recipes (
                id                  TEXT PRIMARY KEY,
                title               TEXT NOT NULL DEFAULT '',
                source_url          TEXT NOT NULL DEFAULT '',
                verdict             INTEGER NOT NULL DEFAULT 0,
                has_unfixable_core  INTEGER NOT NULL DEFAULT 0,
                ingredients_json    TEXT NOT NULL DEFAULT '[]',
                flags_json          TEXT NOT NULL DEFAULT '[]',
                instructions_json   TEXT NOT NULL DEFAULT '[]',
                ingested_at         TEXT NOT NULL DEFAULT ''
            )
        """)
        db_conn.commit()

        create_schema(db_conn)

        cols_after = {row[1] for row in db_conn.execute("PRAGMA table_info(recipes)")}
        for col in (
            "prep_time_minutes",
            "cook_time_minutes",
            "rest_time_minutes",
            "total_time_minutes",
            "image_path",
            "flags_version",
        ):
            assert col in cols_after, f"Migration must add {col}"


# ---------------------------------------------------------------------------
# Upsert tests
# ---------------------------------------------------------------------------


class TestUpsertRecipe:
    def test_insert_single_recipe(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, SAMPLE_RECIPE, SAMPLE_INGESTED_AT)
        db_conn.commit()

        cursor = db_conn.execute("SELECT COUNT(*) FROM recipes")
        assert cursor.fetchone()[0] == 1

    def test_inserted_fields_match(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, SAMPLE_RECIPE, SAMPLE_INGESTED_AT)
        db_conn.commit()

        cursor = db_conn.execute(
            "SELECT id, title, source_url, verdict, has_unfixable_core, ingested_at FROM recipes"
        )
        row = cursor.fetchone()
        assert row is not None
        assert row[0] == "chefkoch-12345"
        assert row[1] == "Shakshuka"
        assert row[2] == "https://www.chefkoch.de/shakshuka"
        assert row[3] == 2  # verdict as INTEGER
        assert row[4] == 1  # has_unfixable_core True -> 1
        assert row[5] == SAMPLE_INGESTED_AT

    def test_verdict_stored_as_integer(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, SAMPLE_RECIPE, SAMPLE_INGESTED_AT)
        db_conn.commit()

        cursor = db_conn.execute("SELECT typeof(verdict) FROM recipes")
        type_name = cursor.fetchone()[0]
        assert type_name == "integer", f"verdict should be INTEGER, but is: {type_name}"

    def test_flags_json_roundtrip(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, SAMPLE_RECIPE, SAMPLE_INGESTED_AT)
        db_conn.commit()

        cursor = db_conn.execute("SELECT flags_json FROM recipes WHERE id = 'chefkoch-12345'")
        flags_str = cursor.fetchone()[0]
        flags = json.loads(flags_str)
        assert len(flags) == 1
        assert flags[0]["display_name"] == "Tomate"
        assert flags[0]["histamine_class"] == "Avoid"
        assert "HistamineLiberator" in flags[0]["mechanisms"]

    def test_ingredients_json_roundtrip(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, SAMPLE_RECIPE, SAMPLE_INGESTED_AT)
        db_conn.commit()

        cursor = db_conn.execute("SELECT ingredients_json FROM recipes WHERE id = 'chefkoch-12345'")
        ing_str = cursor.fetchone()[0]
        ingredients = json.loads(ing_str)
        assert len(ingredients) == 1
        assert ingredients[0]["canonical_name"] == "tomate"
        assert ingredients[0]["role"] == "defining"

    def test_instructions_json_roundtrip(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, SAMPLE_RECIPE, SAMPLE_INGESTED_AT)
        db_conn.commit()

        cursor = db_conn.execute(
            "SELECT instructions_json FROM recipes WHERE id = 'chefkoch-12345'"
        )
        raw = cursor.fetchone()[0]
        steps = json.loads(raw)
        assert len(steps) == 3
        assert steps[0] == "Zwiebeln glasig dünsten."
        assert steps[2] == "Eier einschlagen und stocken lassen."

    def test_instructions_json_default_when_absent(self, db_conn):
        """upsert_recipe must store '[]' when instructions key is missing."""
        create_schema(db_conn)
        recipe_without_instructions = {
            k: v for k, v in SAMPLE_RECIPE.items() if k != "instructions"
        }
        upsert_recipe(db_conn, recipe_without_instructions, SAMPLE_INGESTED_AT)
        db_conn.commit()

        cursor = db_conn.execute(
            "SELECT instructions_json FROM recipes WHERE id = 'chefkoch-12345'"
        )
        raw = cursor.fetchone()[0]
        assert json.loads(raw) == []

    def test_preparation_times_roundtrip(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, SAMPLE_RECIPE, SAMPLE_INGESTED_AT)
        db_conn.commit()

        cursor = db_conn.execute(
            "SELECT prep_time_minutes, cook_time_minutes, rest_time_minutes, total_time_minutes "
            "FROM recipes WHERE id = 'chefkoch-12345'"
        )
        row = cursor.fetchone()
        # total includes the resting time: 20 + 15 + 480 = 515
        assert row == (20, 15, 480, 515)

    def test_flags_version_roundtrip(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, {**SAMPLE_RECIPE, "flags_version": 2}, SAMPLE_INGESTED_AT)
        db_conn.commit()

        cursor = db_conn.execute("SELECT flags_version FROM recipes WHERE id = 'chefkoch-12345'")
        assert cursor.fetchone()[0] == 2

    def test_image_path_roundtrip(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, SAMPLE_RECIPE, SAMPLE_INGESTED_AT)
        db_conn.commit()

        cursor = db_conn.execute("SELECT image_path FROM recipes WHERE id = 'chefkoch-12345'")
        assert cursor.fetchone()[0] == "/recipe-images/chefkoch-12345.jpg"

    def test_image_path_null_when_absent(self, db_conn):
        """Missing image_path must be stored as NULL, not raise."""
        create_schema(db_conn)
        recipe = {k: v for k, v in SAMPLE_RECIPE.items() if k != "image_path"}
        upsert_recipe(db_conn, recipe, SAMPLE_INGESTED_AT)
        db_conn.commit()

        cursor = db_conn.execute("SELECT image_path FROM recipes WHERE id = 'chefkoch-12345'")
        assert cursor.fetchone()[0] is None

    def test_preparation_times_null_when_absent(self, db_conn):
        """Missing time keys must be stored as NULL, not raise."""
        create_schema(db_conn)
        recipe = {
            k: v
            for k, v in SAMPLE_RECIPE.items()
            if k
            not in {
                "prep_time_minutes",
                "cook_time_minutes",
                "rest_time_minutes",
                "total_time_minutes",
            }
        }
        upsert_recipe(db_conn, recipe, SAMPLE_INGESTED_AT)
        db_conn.commit()

        cursor = db_conn.execute(
            "SELECT prep_time_minutes, cook_time_minutes, rest_time_minutes, total_time_minutes "
            "FROM recipes WHERE id = 'chefkoch-12345'"
        )
        assert cursor.fetchone() == (None, None, None, None)

    def test_upsert_overwrites_existing(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, SAMPLE_RECIPE, SAMPLE_INGESTED_AT)
        db_conn.commit()

        updated = {**SAMPLE_RECIPE, "title": "Shakshuka (aktualisiert)", "verdict": 1}
        upsert_recipe(db_conn, updated, "2026-06-11T08:00:00")
        db_conn.commit()

        cursor = db_conn.execute("SELECT COUNT(*) FROM recipes")
        assert cursor.fetchone()[0] == 1, "upsert should not create a second row"

        cursor = db_conn.execute("SELECT title, verdict FROM recipes WHERE id = 'chefkoch-12345'")
        row = cursor.fetchone()
        assert row[0] == "Shakshuka (aktualisiert)"
        assert row[1] == 1

    def test_ingested_at_not_auto_set(self, db_conn):
        """ingested_at is always passed as a parameter — no datetime.now() in the core."""
        create_schema(db_conn)
        fixed_time = "2000-01-01T00:00:00"
        upsert_recipe(db_conn, SAMPLE_RECIPE, fixed_time)
        db_conn.commit()

        cursor = db_conn.execute("SELECT ingested_at FROM recipes")
        stored = cursor.fetchone()[0]
        assert stored == fixed_time, "ingested_at muss exakt den uebergebenen Wert speichern"


def test_origin_column_is_added_to_old_table_and_written(tmp_path):
    conn = sqlite3.connect(str(tmp_path / "old.db"))
    conn.execute(
        "CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL,"
        " verdict INTEGER NOT NULL, has_unfixable_core INTEGER NOT NULL,"
        " ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL, ingested_at TEXT NOT NULL)"
    )
    create_schema(conn)
    upsert_recipe(
        conn,
        {
            "id": "a",
            "title": "T",
            "source_url": "manual",
            "verdict": 0,
            "has_unfixable_core": False,
            "origin": "photo",
        },
        "2026-12-07T00:00:00+00:00",
    )
    assert conn.execute("SELECT origin FROM recipes WHERE id = 'a'").fetchone() == ("photo",)


def test_create_schema_adds_translation_table_to_existing_db():
    """Old DBs get recipe_translations on the next import; existing rows stay."""
    conn = sqlite3.connect(":memory:")
    create_schema(conn)
    create_schema(conn)  # idempotent
    columns = {row[1] for row in conn.execute("PRAGMA table_info(recipe_translations)")}
    assert {
        "recipe_id",
        "lang",
        "title",
        "ingredients_json",
        "instructions_json",
        "source_hash",
    } <= columns


class TestTagsAndFirstIngested:
    def test_tags_suggested_when_absent(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, SAMPLE_RECIPE, SAMPLE_INGESTED_AT)
        row = db_conn.execute("SELECT tags_json FROM recipes").fetchone()
        assert isinstance(json.loads(row[0]), list)

    def test_given_tags_stored_as_is(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, {**SAMPLE_RECIPE, "tags": ["dessert"]}, SAMPLE_INGESTED_AT)
        row = db_conn.execute("SELECT tags_json FROM recipes").fetchone()
        assert json.loads(row[0]) == ["dessert"]

    def test_soup_title_suggests_soup(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, {**SAMPLE_RECIPE, "title": "Kürbissuppe"}, SAMPLE_INGESTED_AT)
        row = db_conn.execute("SELECT tags_json FROM recipes").fetchone()
        assert "suppe" in json.loads(row[0])

    def test_first_ingested_at_kept_on_upsert(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, SAMPLE_RECIPE, SAMPLE_INGESTED_AT)
        upsert_recipe(db_conn, SAMPLE_RECIPE, "2026-07-01T00:00:00")
        row = db_conn.execute("SELECT first_ingested_at, ingested_at FROM recipes").fetchone()
        assert row == (SAMPLE_INGESTED_AT, "2026-07-01T00:00:00")

    def test_migration_adds_tag_columns(self, db_conn):
        db_conn.execute(
            "CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT, verdict INTEGER,"
            " ingredients_json TEXT, ingested_at TEXT)"
        )
        create_schema(db_conn)
        columns = {r[1] for r in db_conn.execute("PRAGMA table_info(recipes)")}
        assert {"tags_json", "first_ingested_at"} <= columns

    def test_backfill_tags_for_older_rows(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, {**SAMPLE_RECIPE, "title": "Kürbissuppe"}, SAMPLE_INGESTED_AT)
        db_conn.execute("UPDATE recipes SET tags_json = NULL, first_ingested_at = NULL")
        create_schema(db_conn)
        row = db_conn.execute("SELECT tags_json, first_ingested_at FROM recipes").fetchone()
        assert "suppe" in json.loads(row[0])
        assert row[1] == SAMPLE_INGESTED_AT


def test_connect_switches_to_wal_and_readers_see_committed_rows_during_a_write(tmp_path) -> None:
    """A reader is never blocked by an open write transaction (sqlite-wal)."""
    db = str(tmp_path / "recipes.db")
    writer = connect(db)
    create_schema(writer)
    writer.commit()
    assert writer.execute("PRAGMA journal_mode").fetchone()[0] == "wal"

    writer.execute("BEGIN EXCLUSIVE")
    writer.execute("INSERT INTO ingest_meta (key, value) VALUES ('k', 'v')")
    # Rollback journal: an exclusive writer locks every reader out ("database is
    # locked"); with WAL the reader gets the last committed state right away.
    reader = sqlite3.connect(db, timeout=0)
    assert reader.execute("SELECT COUNT(*) FROM ingest_meta WHERE key = 'k'").fetchone()[0] == 0
    writer.commit()
    assert reader.execute("SELECT COUNT(*) FROM ingest_meta WHERE key = 'k'").fetchone()[0] == 1
    reader.close()
    writer.close()


class TestNutritionJson:
    """nutrition_json (ADR 0031, wish 12c): stored from the scorer, NULL without, migrated."""

    def _recipe(self, **extra):
        return {
            "id": "n1",
            "title": "T",
            "source_url": "u",
            "verdict": 0,
            "has_unfixable_core": False,
            "ingredients": [],
            "flags": [],
            **extra,
        }

    def test_stored_as_json(self, db_conn):
        create_schema(db_conn)
        nutrition = {
            "v": 1,
            "coverage": 1,
            "lines": [{"i": 0, "g": 100, "n": [1] * 8}],
            "skipped": [],
            "negligible": [],
        }
        upsert_recipe(db_conn, self._recipe(nutrition=nutrition), "2026-12-08T00:00:00Z")
        (stored,) = db_conn.execute("SELECT nutrition_json FROM recipes").fetchone()
        assert json.loads(stored) == nutrition

    def test_null_without_nutrition(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, self._recipe(), "2026-12-08T00:00:00Z")
        (stored,) = db_conn.execute("SELECT nutrition_json FROM recipes").fetchone()
        assert stored is None

    def test_old_table_gets_the_column(self, db_conn):
        db_conn.execute(
            "CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL,"
            " source_url TEXT NOT NULL, verdict INTEGER NOT NULL,"
            " has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL,"
            " flags_json TEXT NOT NULL, ingested_at TEXT NOT NULL)"
        )
        db_conn.execute(
            "INSERT INTO recipes VALUES ('old', 'Alt', 'u', 0, 0, '[]', '[]', '2026-01-01')"
        )
        create_schema(db_conn)
        row = db_conn.execute("SELECT id, nutrition_json FROM recipes").fetchone()
        assert row == ("old", None)


class TestSeasonJson:
    """season_json (ADR 0039, wish 19b): month masks from the scorer, NULL without, migrated."""

    def _recipe(self, **extra):
        return {
            "id": "s1",
            "title": "T",
            "source_url": "u",
            "verdict": 0,
            "has_unfixable_core": False,
            "ingredients": [],
            "flags": [],
            **extra,
        }

    def test_stored_as_json(self, db_conn):
        create_schema(db_conn)
        season = {"CH": {"recipe": 56, "lines": {"0": 56, "3": 4095}}}
        upsert_recipe(db_conn, self._recipe(season=season), "2026-12-08T00:00:00Z")
        (stored,) = db_conn.execute("SELECT season_json FROM recipes").fetchone()
        assert json.loads(stored) == season

    def test_null_without_season(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, self._recipe(), "2026-12-08T00:00:00Z")
        (stored,) = db_conn.execute("SELECT season_json FROM recipes").fetchone()
        assert stored is None

    def test_old_table_gets_the_column(self, db_conn):
        db_conn.execute(
            "CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL,"
            " source_url TEXT NOT NULL, verdict INTEGER NOT NULL,"
            " has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL,"
            " flags_json TEXT NOT NULL, ingested_at TEXT NOT NULL)"
        )
        db_conn.execute(
            "INSERT INTO recipes VALUES ('old', 'Alt', 'u', 0, 0, '[]', '[]', '2026-01-01')"
        )
        create_schema(db_conn)
        row = db_conn.execute("SELECT id, season_json FROM recipes").fetchone()
        assert row == ("old", None)


class TestFindsJson:
    """finds_json (docs/features/hard-to-find.md): hard-to-find lines from the scorer."""

    def _recipe(self, **extra):
        return {
            "id": "f1",
            "title": "T",
            "source_url": "u",
            "verdict": 0,
            "has_unfixable_core": False,
            "ingredients": [],
            "flags": [],
            **extra,
        }

    def test_stored_as_json_and_null_without(self, db_conn):
        create_schema(db_conn)
        finds = [{"line": 1, "key": "mirin", "what": "Süsser Reiswein.", "alternatives": []}]
        upsert_recipe(db_conn, self._recipe(finds=finds), "2026-12-12T00:00:00Z")
        (stored,) = db_conn.execute("SELECT finds_json FROM recipes").fetchone()
        assert json.loads(stored) == finds
        upsert_recipe(db_conn, self._recipe(), "2026-12-12T00:00:00Z")
        (stored,) = db_conn.execute("SELECT finds_json FROM recipes").fetchone()
        assert stored is None


class TestSourceHash:
    """recipes.source_hash: the text's hash, so the app can say "the original was changed since"."""

    def test_upsert_stores_the_hash_own_versions_compare_with(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, dict(SAMPLE_RECIPE), SAMPLE_INGESTED_AT)
        db_conn.row_factory = sqlite3.Row
        row = db_conn.execute("SELECT * FROM recipes WHERE id = 'chefkoch-12345'").fetchone()
        assert row["source_hash"] == source_hash(SAMPLE_RECIPE)
        # The hash an own version stores for the text it was made from (own_version.py).
        assert row["source_hash"] == base_source(dict(row)).source_hash()

    def test_changed_text_changes_the_hash(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, dict(SAMPLE_RECIPE), SAMPLE_INGESTED_AT)
        (before,) = db_conn.execute("SELECT source_hash FROM recipes").fetchone()
        changed = {**SAMPLE_RECIPE, "instructions": ["Alles zusammen kochen."]}
        upsert_recipe(db_conn, changed, SAMPLE_INGESTED_AT)
        (after,) = db_conn.execute("SELECT source_hash FROM recipes").fetchone()
        assert before != after

    def test_older_rows_are_backfilled_from_their_stored_text(self, db_conn):
        create_schema(db_conn)
        upsert_recipe(db_conn, dict(SAMPLE_RECIPE), SAMPLE_INGESTED_AT)
        db_conn.execute("UPDATE recipes SET source_hash = NULL")
        create_schema(db_conn)
        (stored,) = db_conn.execute("SELECT source_hash FROM recipes").fetchone()
        assert stored == source_hash(SAMPLE_RECIPE)
