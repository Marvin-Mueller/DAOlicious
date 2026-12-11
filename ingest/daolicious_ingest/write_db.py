"""write_db.py -- Writes enriched recipes to SQLite.

Schema reference: iteration-1.md section 6.1.

Design principle (CLAUDE.md):
  - ingested_at is ALWAYS passed as a parameter -- no datetime.now() in the core.
    This keeps the function deterministic and testable.
  - ingredients and flags are stored as JSON strings (pre-computed fields).
  - Runtime queries use the verdict index -- no scoring at runtime.
"""

from __future__ import annotations

import json
import sqlite3
from typing import Any

from daolicious_ingest import (
    departments,
    image_tones,
    kids_steps,
    storage_rules,
    techniques,
    variant_store,
)
from daolicious_ingest.categorize import suggest_tags
from daolicious_ingest.rules_stamp import current_stamp

# ---------------------------------------------------------------------------
# Public API
# ---------------------------------------------------------------------------


# How long a connection waits for another writer (the app or a parallel import) before
# it gives up with "database is locked", in seconds.
BUSY_TIMEOUT_S = 30.0

# Version of the recipes.db schema this ingest writes, stored in ``PRAGMA user_version``.
# The contract (tables, columns, version) is data/recipes-db-contract.json; raise this
# together with it whenever a table or column is added (docs/data-contract.md).
# 0 = a file from before the version existed.
SCHEMA_VERSION = 16


# The rated columns of a product, shared by Open Food Facts rows (``products``) and a
# household's own label photos (``product_labels``, schema 13). A constant, never input.
_RATED_PRODUCT_COLUMNS = """\
            name             TEXT NOT NULL DEFAULT '',
            brand            TEXT NOT NULL DEFAULT '',
            quantity         TEXT NOT NULL DEFAULT '',
            state            TEXT NOT NULL,
            lines_json       TEXT NOT NULL DEFAULT '[]',
            flags_json       TEXT NOT NULL DEFAULT '[]',
            unknown_json     TEXT NOT NULL DEFAULT '[]',
            traces_json      TEXT NOT NULL DEFAULT '[]',
            coverage         REAL,
            lactose_free     INTEGER NOT NULL DEFAULT 0,
            flags_version    INTEGER,
            rules_stamp      TEXT,
"""


def connect(db_path: str) -> sqlite3.Connection:
    """Open the recipe DB for the ingest: write-ahead log and a busy timeout.

    WAL lets the app keep reading while an import or re-rating writes: readers no
    longer wait for the writer. The journal
    mode is stored in the file, so the first ingest run switches an existing DB once;
    the C# side only reads (and deletes single rows) and needs no change.
    """
    conn = sqlite3.connect(db_path, timeout=BUSY_TIMEOUT_S)
    conn.execute("PRAGMA journal_mode=WAL")
    return conn


# Columns added after the first schema, nullable, in the order they came (migrations below).
_NULLABLE_COLUMNS: tuple[tuple[str, str], ...] = (
    # Preparation times; NULL = "time unknown".
    ("prep_time_minutes", "INTEGER"),
    ("cook_time_minutes", "INTEGER"),
    ("rest_time_minutes", "INTEGER"),
    ("total_time_minutes", "INTEGER"),
    ("image_path", "TEXT"),
    # flags_version: 2 = flags_json holds every potentially problematic ingredient
    # (per-person evaluation); 3 = each flag also carries canonical_name (its recipe line);
    # 4 = plus food traits and substitution candidates with their remaining load (ADR 0007).
    # NULL = older row, flags only for the default profile.
    ("flags_version", "INTEGER"),
    # Where the recipe came from (ADR 0011): chefkoch | web | photo | text | social |
    # edited. NULL = older row; refresh then decides by source_url.
    ("origin", "TEXT"),
    # tags_json: suggested category keys (categorize.py, ADR 0012); NULL = older row.
    # first_ingested_at: when the recipe first came in; survives re-evaluation ("Neueste").
    ("tags_json", "TEXT"),
    ("first_ingested_at", "TEXT"),
    # rules_stamp: fingerprint of the rating inputs this row was rated with
    # (rules_stamp.py); NULL = older row. "rerate" re-rates rows whose stamp differs.
    ("rules_stamp", "TEXT"),
    # servings: portions the amounts are for (servings.py); NULL = unknown or a yield in
    # pieces, the app then shows the amounts as written.
    ("servings", "INTEGER"),
    # nutrition_json: nutrient values per ingredient line (ADR 0031, wish 12c), its own axis
    # next to flags_json; NULL = not computed (older row, or no food table at ingest).
    ("nutrition_json", "TEXT"),
    # season_json: month masks per region for seasonal lines and the recipe (ADR 0039,
    # wish 19b); NULL = no seasonal line, or an older row (neutral until re-rated).
    ("season_json", "TEXT"),
    # techniques_json: kitchen techniques per stored German step (docs/features/techniques.md, wish
    # 34b, techniques.py); NULL = older row, not tagged yet; [] = tagged, nothing found.
    ("techniques_json", "TEXT"),
    # step_media_json: picture and video link per step, aligned with instructions_json
    # (docs/features/step-media.md, wish 41b, step_media.py); NULL = none, or an older row.
    ("step_media_json", "TEXT"),
    # step_tags_json: tags per step (docs/plans/kids.md point 5, kids_steps.py); NULL = untagged.
    ("step_tags_json", "TEXT"),
    # source_hash: hash of the recipe's text (title, raw lines, steps; variant_store.source_hash),
    # so the app can say an own version was made from an older text (docs/features/our-version.md
    # point 5) by comparing two stored strings; NULL = older row until the next start backfills it.
    ("source_hash", "TEXT"),
    # source_categories_json: the portal's own categories and keywords as scraped
    # (categorize.source_categories), so re-rating can still settle a generic cut's species
    # from them ("Geflügel", TraitMatcher.SpeciesOfRecipe); NULL = none known, or an older row.
    ("source_categories_json", "TEXT"),
)


def create_schema(conn: sqlite3.Connection) -> None:
    """Create the SQLite schema according to section 6.1.

    Idempotent: IF NOT EXISTS prevents errors when called multiple times.
    Also runs a migration to add ``instructions_json`` to an existing table
    that was created before this column was introduced.

    Parameters
    ----------
    conn:
        Open SQLite connection. Commit is the caller's responsibility.
    """
    conn.execute("""
        CREATE TABLE IF NOT EXISTS recipes (
            id                  TEXT PRIMARY KEY,
            title               TEXT NOT NULL,
            source_url          TEXT NOT NULL,
            verdict             INTEGER NOT NULL,
            has_unfixable_core  INTEGER NOT NULL,
            ingredients_json    TEXT NOT NULL,
            flags_json          TEXT NOT NULL,
            instructions_json   TEXT NOT NULL DEFAULT '[]',
            prep_time_minutes   INTEGER,
            cook_time_minutes   INTEGER,
            rest_time_minutes   INTEGER,
            total_time_minutes  INTEGER,
            image_path          TEXT,
            flags_version       INTEGER,
            origin              TEXT,
            ingested_at         TEXT NOT NULL,
            tags_json           TEXT,
            first_ingested_at   TEXT,
            rules_stamp         TEXT,
            servings            INTEGER,
            nutrition_json      TEXT,
            season_json         TEXT,
            techniques_json     TEXT,
            step_media_json     TEXT,
            step_tags_json      TEXT,
            source_hash         TEXT,
            source_categories_json TEXT
        )
    """)
    conn.execute("CREATE INDEX IF NOT EXISTS ix_recipes_verdict ON recipes(verdict)")

    # Migrations: add columns to tables created before they existed.
    # PRAGMA table_info is safe and idempotent — no-op when the column already exists.
    # Nullable (no NOT NULL/DEFAULT) so existing rows keep NULL = "time unknown".
    existing_columns = {row[1] for row in conn.execute("PRAGMA table_info(recipes)").fetchall()}
    if "instructions_json" not in existing_columns:
        conn.execute("ALTER TABLE recipes ADD COLUMN instructions_json TEXT NOT NULL DEFAULT '[]'")
    for column, column_type in _NULLABLE_COLUMNS:
        if column not in existing_columns:
            # column and column_type are fixed literals from _NULLABLE_COLUMNS, never input.
            conn.execute(f"ALTER TABLE recipes ADD COLUMN {column} {column_type}")
    _backfill_tags(conn)
    _backfill_source_hash(conn)
    image_tones.create_table(conn)  # schema 15: one colour per photo

    # Ingest bookkeeping (key/value), e.g. which rules stamp the translations were
    # last completed for (rerate.py). The app never reads it.
    conn.execute("CREATE TABLE IF NOT EXISTS ingest_meta (key TEXT PRIMARY KEY, value TEXT)")

    # Translations of the recipe's own text (translate_recipes.py, ADR 0008 step 2).
    # One row per recipe and language; ingredients_json lines up with recipes.ingredients_json
    # ([{"text", "item"}]). source_hash = hash of the German text it was made from.
    conn.execute("""
        CREATE TABLE IF NOT EXISTS recipe_translations (
            recipe_id          TEXT NOT NULL,
            lang               TEXT NOT NULL,
            title              TEXT NOT NULL,
            ingredients_json   TEXT NOT NULL,
            instructions_json  TEXT NOT NULL,
            source_hash        TEXT NOT NULL,
            PRIMARY KEY (recipe_id, lang)
        )
    """)

    # Products from Open Food Facts (ADR 0032, product_import.py): one row per barcode,
    # every label line load-bearing. Written only by the ingest, read by the app.
    conn.execute(f"""
        CREATE TABLE IF NOT EXISTS products (
            barcode          TEXT PRIMARY KEY,
{_RATED_PRODUCT_COLUMNS}            source_modified  TEXT,
            fetched_at       TEXT NOT NULL
        )
    """)

    # A household's own label photo of a product Open Food Facts has no German list for
    # (schema 13, scanner-label-photo, ADR 0032 addendum 2026-12-09): the checked text, rated
    # like a products row, one row per household and barcode. Never shared between households:
    # only the household that photographed and checked the label sees its answer.
    conn.execute(f"""
        CREATE TABLE IF NOT EXISTS product_labels (
            household_id     TEXT NOT NULL,
            barcode          TEXT NOT NULL,
{_RATED_PRODUCT_COLUMNS}            saved_at         TEXT NOT NULL,
            PRIMARY KEY (household_id, barcode)
        )
    """)

    # Written variants and own versions (variant_store.py).
    variant_store.create(conn)

    _create_memberships(conn)

    # How long opened foods keep (docs/features/pantry.md point 5, wish 20d): knowledge for the
    # pantry hint, and how long frozen dishes keep (docs/features/meal-prep.md point 4), replaced
    # from storage_rules.json on every run.
    storage_rules.write(conn)

    # Stamp the schema version last, once every migration above has run. Never lower it:
    # a file stamped by a newer ingest keeps its number (the app reports the mismatch).
    (stored,) = conn.execute("PRAGMA user_version").fetchone()
    if stored < SCHEMA_VERSION:
        # SCHEMA_VERSION is a module constant, never input; PRAGMA takes no parameters.
        conn.execute(f"PRAGMA user_version = {SCHEMA_VERSION}")


HOME_HOUSEHOLD = "home"
"""Household one, the existing data folder (ADR 0036); a row without memberships is its."""


def _create_memberships(conn: sqlite3.Connection) -> None:
    """Which household has which recipe (ADR 0036, decision 5, wish 17b part 2).

    The recipe row is stored once; each household that imported it has a row here. Every
    recipe without a membership joins household one on every run: the rows that existed
    when the table was created (additive migration) and rows written later without one (an
    older ingest after a rollback, a re-rating), so household one never loses them once
    another household joins a recipe. The app also counts such a row as household one's.
    """
    conn.execute("""
        CREATE TABLE IF NOT EXISTS recipe_households (
            recipe_id     TEXT NOT NULL,
            household_id  TEXT NOT NULL,
            added_at      TEXT NOT NULL,
            PRIMARY KEY (recipe_id, household_id)
        )
    """)
    conn.execute(
        "INSERT OR IGNORE INTO recipe_households (recipe_id, household_id, added_at)"
        " SELECT id, ?, COALESCE(first_ingested_at, ingested_at) FROM recipes"
        " WHERE id NOT IN (SELECT recipe_id FROM recipe_households)",
        (HOME_HOUSEHOLD,),
    )


def add_membership(
    conn: sqlite3.Connection, recipe_id: str, household_id: str, added_at: str
) -> None:
    """The household now has the recipe (import, own recipe); a second import keeps the date.

    Re-rating does not call this: it changes how a recipe is rated, not who has it.
    """
    if not household_id or not household_id.strip():
        raise ValueError("household_id must not be empty")
    conn.execute(
        "INSERT OR IGNORE INTO recipe_households (recipe_id, household_id, added_at)"
        " VALUES (?, ?, ?)",
        (recipe_id, household_id, added_at),
    )


def upsert_recipe(
    conn: sqlite3.Connection,
    enriched_recipe: dict[str, Any],
    ingested_at: str,
) -> None:
    """Write an enriched recipe to the DB (INSERT OR REPLACE).

    Parameters
    ----------
    conn:
        Open SQLite connection. Commit is the caller's responsibility.
    enriched_recipe:
        The dict returned by score_bridge / IngestProcessor, containing all
        fields from the JSON contract (id, title, source_url, verdict,
        has_unfixable_core, ingredients, flags).
    ingested_at:
        ISO-8601 string of the ingest timestamp.
        MUST be supplied by the caller/pipeline -- no datetime.now() here.
    """
    # Store department per line and substitute (ADR 0024): set here, so import, re-rating
    # and the demo seed all store it, and the rules stamp re-rates old rows on its own.
    departments.annotate(enriched_recipe)
    conn.execute(
        """
        INSERT OR REPLACE INTO recipes (
            id,
            title,
            source_url,
            verdict,
            has_unfixable_core,
            ingredients_json,
            flags_json,
            instructions_json,
            prep_time_minutes,
            cook_time_minutes,
            rest_time_minutes,
            total_time_minutes,
            image_path,
            flags_version,
            origin,
            ingested_at,
            tags_json,
            first_ingested_at,
            rules_stamp,
            servings,
            nutrition_json,
            season_json,
            techniques_json,
            step_media_json,
            step_tags_json,
            source_hash,
            source_categories_json
        ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?,
                  COALESCE((SELECT first_ingested_at FROM recipes WHERE id = ?), ?),
                  ?, ?, ?, ?, ?, ?, ?, ?,
                  COALESCE(?, (SELECT source_categories_json FROM recipes WHERE id = ?)))
        """,
        (
            enriched_recipe["id"],
            enriched_recipe["title"],
            enriched_recipe["source_url"],
            int(enriched_recipe["verdict"]),  # INTEGER (0/1/2)
            1 if enriched_recipe["has_unfixable_core"] else 0,  # BOOLEAN -> INTEGER
            json.dumps(enriched_recipe.get("ingredients", []), ensure_ascii=False),
            json.dumps(enriched_recipe.get("flags", []), ensure_ascii=False),
            json.dumps(enriched_recipe.get("instructions", []), ensure_ascii=False),
            enriched_recipe.get("prep_time_minutes"),
            enriched_recipe.get("cook_time_minutes"),
            enriched_recipe.get("rest_time_minutes"),
            enriched_recipe.get("total_time_minutes"),
            enriched_recipe.get("image_path"),
            enriched_recipe.get("flags_version"),
            enriched_recipe.get("origin"),
            ingested_at,
            json.dumps(_tags(enriched_recipe), ensure_ascii=False),
            enriched_recipe["id"],
            ingested_at,
            enriched_recipe.get("rules_stamp") or current_stamp(),
            enriched_recipe.get("servings"),
            _nutrition(enriched_recipe),
            _json_or_null(enriched_recipe.get("season")),
            # Tagged here from the stored steps, so import, re-rating and the demo seed all
            # store it, and a vocabulary change re-tags old rows through the rules stamp.
            json.dumps(techniques.tag(enriched_recipe.get("instructions", [])), ensure_ascii=False),
            _json_or_null(enriched_recipe.get("step_media")),
            # Steps children can help with (docs/plans/kids.md point 5), tagged the same way; the
            # ingredient lines count too (raw meat, "gehackt").
            json.dumps(
                kids_steps.tag(
                    enriched_recipe.get("instructions", []),
                    enriched_recipe.get("ingredients", []),
                )
            ),
            variant_store.source_hash(enriched_recipe),
            # A path that knows no categories (photo, text, an edit) keeps the stored ones.
            _json_or_null(enriched_recipe.get("source_categories")),
            enriched_recipe["id"],
        ),
    )
    variant_store.drop_stale(conn, enriched_recipe)


def _json_or_null(value: object) -> str | None:
    """A scorer field as JSON text, or NULL when the scorer left it out."""
    return None if value is None else json.dumps(value, ensure_ascii=False)


def _nutrition(enriched_recipe: dict[str, Any]) -> str | None:
    """nutrition_json from the scorer (ADR 0031), or NULL when it computed none."""
    nutrition = enriched_recipe.get("nutrition")
    return None if nutrition is None else json.dumps(nutrition, ensure_ascii=False)


def _tags(enriched_recipe: dict[str, Any]) -> list[str]:
    """Category keys: given by the pipeline, else suggested from title and ingredients."""
    given = enriched_recipe.get("tags")
    if isinstance(given, list):
        return [str(t) for t in given]
    names = [
        str(i.get("canonical_name") or i.get("raw") or "")
        for i in enriched_recipe.get("ingredients", [])
        if isinstance(i, dict)
    ]
    return suggest_tags(
        str(enriched_recipe.get("title", "")),
        names,
        [str(c) for c in enriched_recipe.get("source_categories", []) or []],
    )


def _backfill_source_hash(conn: sqlite3.Connection) -> None:
    """Older rows get the hash of their stored text: "changed since" works without a re-import."""
    rows = conn.execute(
        "SELECT id, title, ingredients_json, instructions_json FROM recipes "
        "WHERE source_hash IS NULL"
    ).fetchall()
    for recipe_id, title, ingredients_json, instructions_json in rows:
        try:
            recipe = {
                "title": title or "",
                "ingredients": json.loads(ingredients_json or "[]"),
                "instructions": json.loads(instructions_json or "[]"),
            }
        except json.JSONDecodeError:
            # Unreadable text: no hash, the app then never says "changed since" for it.
            continue
        conn.execute(
            "UPDATE recipes SET source_hash = ? WHERE id = ?",
            (variant_store.source_hash(recipe), recipe_id),
        )


def _backfill_tags(conn: sqlite3.Connection) -> None:
    """Older rows get suggested tags and their first ingest time, without re-evaluation."""
    conn.execute(
        "UPDATE recipes SET first_ingested_at = ingested_at WHERE first_ingested_at IS NULL"
    )
    rows = conn.execute(
        "SELECT id, title, ingredients_json FROM recipes WHERE tags_json IS NULL"
    ).fetchall()
    for recipe_id, title, ingredients_json in rows:
        try:
            ingredients = json.loads(ingredients_json or "[]")
        except json.JSONDecodeError:
            ingredients = []
        recipe = {"title": title or "", "ingredients": ingredients}
        conn.execute(
            "UPDATE recipes SET tags_json = ? WHERE id = ?",
            (json.dumps(_tags(recipe), ensure_ascii=False), recipe_id),
        )
