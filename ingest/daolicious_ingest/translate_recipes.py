"""translate_recipes.py -- Translate a recipe's own text for the multilingual app.

Title, ingredient lines and steps of a stored recipe are translated by Claude
into the app's other languages (ADR 0008, step 2) and stored in the table
``recipe_translations`` of recipes.db. The app only reads that table; it never
translates (CLAUDE.md: ingest expensive, runtime cheap and read-only).

Design constraints:
  - Ingest only. Runs after a recipe is written (``import_url``) and for all
    recipes still missing a translation (``refresh_all`` and the CLI below).
  - Costs stay low: one request per recipe and language, answers cached on disk
    (``llm-translation-cache.sqlite`` next to the DB), and a recipe whose text did
    not change since the stored translation is never sent again.
  - Graceful fallback: without ``ANTHROPIC_API_KEY`` (or with
    ``DAOLICIOUS_TRANSLATE=off``) nothing is translated and the app shows the
    German original. API errors, refusals and malformed answers are reported on
    stderr and retried on a later import; they never abort an import.
  - The verdict never depends on a translation: flags and roles stay German.
  - A recipe page in another language is turned into German (and metric measures)
    before it is rated and stored (``to_german``, ADR 0080), with the same
    translator, cache and budget; the other languages are then made from that text.

Configuration (environment variables):
  ANTHROPIC_API_KEY              Enables translation.
  DAOLICIOUS_TRANSLATE           ``off`` disables it even when a key is present.
  DAOLICIOUS_TRANSLATE_MODEL     Model id (default ``claude-opus-5-5``).
  DAOLICIOUS_TRANSLATE_BUDGET_S  Seconds per process spent waiting for Claude (default 120).
  DAOLICIOUS_TRANSLATE_CACHE     Path of the SQLite cache file.

CLI (backfill all stored recipes)::

    python -m daolicious_ingest.translate_recipes --db data/recipes.db
"""

from __future__ import annotations

import argparse
import json
import sqlite3
from collections.abc import Sequence
from typing import Any

from daolicious_ingest.llm_translate import (
    DEFAULT_MODEL,
    SOURCE_LANGUAGE,
    TARGET_LANGUAGES,
    ClaudeRecipeTranslator,
    RecipeSource,
    RecipeTranslator,
    Translation,
    TranslationCache,
    _to_json,
    _warn,
    build_prompt,
    cache_key,
    default_translator,
    language_code,
    parse_translation,
    resolve,
)

__all__ = [
    "DEFAULT_MODEL",
    "TARGET_LANGUAGES",
    "ClaudeRecipeTranslator",
    "RecipeSource",
    "RecipeTranslator",
    "Translation",
    "TranslationCache",
    "add_later_option",
    "build_prompt",
    "cache_key",
    "default_translator",
    "parse_translation",
    "read_source",
    "resolve",
    "say_later",
    "to_german",
    "translate_after_import",
    "translate_all",
    "translate_recipe",
]

# ─── Pages in other languages ─────────────────────────────────────────────────


def to_german(raw_recipe: dict[str, Any], translator: RecipeTranslator | None) -> dict[str, Any]:
    """The scraped recipe in German with metric measures, when its page is in another language.

    Pages without a language and German pages come back unchanged, so do all pages when
    there is no translator or the answer does not line up (the recipe is then stored in
    its own language, as before). The result names the language in ``translated_from``.
    """
    language = language_code(raw_recipe.get("language"))
    if not language or language == SOURCE_LANGUAGE or translator is None:
        return raw_recipe
    source = RecipeSource(
        title=str(raw_recipe.get("title", "")),
        ingredient_lines=tuple(str(line) for line in raw_recipe.get("ingredients", [])),
        instructions=tuple(str(step) for step in raw_recipe.get("instructions", [])),
        origin=str(raw_recipe.get("source_url") or ""),
    )
    german = translator.translate(source, [SOURCE_LANGUAGE]).get(SOURCE_LANGUAGE)
    if german is None:
        _warn(f"Recipe page in '{language}' stays untranslated (no German text).")
        return raw_recipe
    return {
        **raw_recipe,
        "title": german.title,
        "ingredients": [text for text, _ in german.ingredients],
        "instructions": list(german.instructions),
        "translated_from": language,
    }


# ─── Storage ──────────────────────────────────────────────────────────────────


def read_source(conn: sqlite3.Connection, recipe_id: str) -> RecipeSource | None:
    """The German text of a stored recipe, or None when it does not exist."""
    row = conn.execute(
        "SELECT title, ingredients_json, instructions_json FROM recipes WHERE id = ?",
        (recipe_id,),
    ).fetchone()
    if row is None:
        return None
    ingredients = json.loads(row[1] or "[]")
    steps = json.loads(row[2] or "[]")
    return RecipeSource(
        title=row[0],
        ingredient_lines=tuple(str(i.get("raw", "")) for i in ingredients),
        instructions=tuple(str(s) for s in steps),
    )


def translate_recipe(
    conn: sqlite3.Connection,
    recipe_id: str,
    translator: RecipeTranslator,
    languages: Sequence[str] = TARGET_LANGUAGES,
) -> list[str]:
    """Translate one stored recipe where needed; return the languages written.

    A language whose stored translation was made from the same German text is
    skipped without asking. Commit is the caller's responsibility.
    """
    source = read_source(conn, recipe_id)
    if source is None:
        return []
    source_hash = source.source_hash()
    current = {
        row[0]
        for row in conn.execute(
            "SELECT lang FROM recipe_translations WHERE recipe_id = ? AND source_hash = ?",
            (recipe_id, source_hash),
        )
    }
    needed = [lang for lang in languages if lang not in current]
    if not needed:
        return []

    written: list[str] = []
    for language, translation in translator.translate(source, needed).items():
        data = json.loads(_to_json(translation))
        conn.execute(
            """
            INSERT OR REPLACE INTO recipe_translations
                (recipe_id, lang, title, ingredients_json, instructions_json, source_hash)
            VALUES (?, ?, ?, ?, ?, ?)
            """,
            (
                recipe_id,
                language,
                data["title"],
                json.dumps(data["ingredients"], ensure_ascii=False),
                json.dumps(data["instructions"], ensure_ascii=False),
                source_hash,
            ),
        )
        written.append(language)
    return written


def translate_after_import(
    conn: sqlite3.Connection, recipe_id: str, translator: RecipeTranslator
) -> None:
    """Translate a just-stored recipe and commit; problems are reported, never raised."""
    try:
        translate_recipe(conn, recipe_id, translator)
        conn.commit()
    except (sqlite3.Error, ValueError, TypeError, AttributeError) as exc:
        _warn(f"Translation skipped: {exc}")


def add_later_option(parser: argparse.ArgumentParser) -> None:
    """``--translate-later``, for the web app: it starts this module once nobody waits any more."""
    parser.add_argument(
        "--translate-later",
        action="store_true",
        help="Leave the stored recipe untranslated and say so (Translation: later).",
    )


def say_later(db_path: str) -> None:
    """Tell the web app that a translation is still to be made, if one can be made at all."""
    if default_translator(db_path) is not None:
        print("Translation: later")


def translate_all(
    db_path: str,
    translator: RecipeTranslator,
    languages: Sequence[str] = TARGET_LANGUAGES,
) -> int:
    """Translate every stored recipe that still needs it; return how many got new text."""
    from daolicious_ingest.write_db import connect, create_schema  # noqa: PLC0415 -- avoid import cycle

    conn = connect(db_path)
    try:
        create_schema(conn)
        ids = [row[0] for row in conn.execute("SELECT id FROM recipes ORDER BY ingested_at DESC")]
        count = 0
        for recipe_id in ids:
            if translate_recipe(conn, recipe_id, translator, languages):
                count += 1
                conn.commit()
        return count
    finally:
        conn.close()


def main() -> None:
    """CLI: translate all stored recipes that are still missing a translation."""
    parser = argparse.ArgumentParser(description=__doc__.split("\n", 1)[0])
    parser.add_argument("--db", default="data/recipes.db", help="Path to recipes.db")
    args = parser.parse_args()
    translator = default_translator(args.db)
    if translator is None:
        print("No translation: ANTHROPIC_API_KEY missing or DAOLICIOUS_TRANSLATE=off.")
        return
    print(f"Translated: {translate_all(args.db, translator)} recipes")


if __name__ == "__main__":
    main()
