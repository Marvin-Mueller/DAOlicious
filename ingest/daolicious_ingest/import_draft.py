"""import_draft.py -- Rate and store a reviewed recipe draft; re-rate stored recipes.

A draft comes from ``extract_draft`` (photo, PDF, text, social post) after the
person checked it, or from editing an existing recipe. It runs through the same
parse -> role -> score -> write path as a scraped recipe (ADR 0011).

Draft contract (JSON)::

    {"title": str, "ingredients": [str], "instructions": [str],
     "prep_time_minutes": int|null, "cook_time_minutes": int|null,
     "total_time_minutes": int|null, "servings": int|null,
     "source_kind": "photo"|"text"|"social"|"edited"|"generated"|"own",
     "source_url": str, "image_url": str|null, "id": str (optional)}

``source_kind: own`` (with ``id``) is an edit of a recipe from elsewhere that the household
keeps as its own version: it goes to ``own_version.save`` and the recipe row stays.

With ``id`` the existing row is replaced and keeps its image unless the draft
brings a new one. Without ``id`` it is derived: social posts from their URL,
everything else from the draft folder name.

CLI (web app)::

    python -m daolicious_ingest.import_draft <draft.json> --db <db>

Prints the same ``OK <id> verdict=<name> <url>`` line as ``import_recipes``.
"""

from __future__ import annotations

import argparse
import json
import re
import sqlite3
import sys
from collections.abc import Callable
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from daolicious_ingest import translate_recipes as translation
from daolicious_ingest.households import refuse_shared
from daolicious_ingest.llm_role import RoleClassifier, default_role_classifier
from daolicious_ingest.recipe_build import KeptRoles, build_recipe_dict, stored_roles
from daolicious_ingest.recipe_images import _IMAGE_DIR_NAME, download_recipe_image
from daolicious_ingest.recipe_sketch import print_found
from daolicious_ingest.score_bridge import score_recipe
from daolicious_ingest.scrape_web import social_recipe_id
from daolicious_ingest.servings import parse_servings
from daolicious_ingest.trash import deleted_recipe_ids
from daolicious_ingest.write_db import (
    HOME_HOUSEHOLD,
    add_membership,
    connect,
    create_schema,
    upsert_recipe,
)

#: Origins whose recipes are fetched again by "refresh all"; all others are re-rated
#: from their stored lines.
WEB_ORIGINS = frozenset({"chefkoch", "web"})
DRAFT_ORIGINS = frozenset({"photo", "text", "social", "edited", "generated"})

_ID_RE = re.compile(r"^[A-Za-z0-9_-]{1,80}$")
_TIME_KEYS = ("prep_time_minutes", "cook_time_minutes", "rest_time_minutes", "total_time_minutes")


def draft_recipe_id(draft: dict[str, Any], draft_name: str) -> str:
    """Stable ID: given ``id``, ``social-<hash>`` for posts, else ``eigen-<folder>``."""
    given = str(draft.get("id") or "").strip()
    if given:
        if not _ID_RE.match(given):
            raise ValueError(f"Invalid recipe id: {given!r}")
        return given
    if draft.get("source_kind") == "social" and draft.get("source_url"):
        return social_recipe_id(str(draft["source_url"]))
    name = re.sub(r"[^A-Za-z0-9]", "", draft_name).lower()[:16]
    if not name:
        raise ValueError("Draft folder name gives no id.")
    return f"eigen-{name}"


def _lines(value: Any) -> list[str]:  # noqa: ANN401 -- JSON value
    return [str(v).strip() for v in value if str(v).strip()] if isinstance(value, list) else []


_STORED_QUERIES = {
    "image_path": "SELECT image_path FROM recipes WHERE id = ?",
    "ingredients_json": "SELECT ingredients_json FROM recipes WHERE id = ?",
    "source_categories_json": "SELECT source_categories_json FROM recipes WHERE id = ?",
}


def _stored(db_path: str, recipe_id: str, column: str) -> str | None:
    """One column of the stored row (a key of ``_STORED_QUERIES``), None if absent."""
    if not Path(db_path).exists():
        return None
    conn = connect(db_path)
    try:
        row = conn.execute(_STORED_QUERIES[column], (recipe_id,)).fetchone()
    except sqlite3.OperationalError:
        return None
    finally:
        conn.close()
    return str(row[0]) if row and row[0] else None


def _kept_roles(db_path: str, recipe_id: str) -> KeptRoles:
    """Roles of the stored lines, so an edit keeps them for lines it did not change."""
    return stored_roles(_stored(db_path, recipe_id, "ingredients_json"))


def _source_categories(draft: dict[str, Any], db_path: str, recipe_id: str) -> list[str]:
    """The portal's categories: the draft's own, else the stored row's, so an edit of a web
    recipe is rated with the same categories as its import (TraitMatcher.SpeciesOfRecipe)."""
    given = draft.get("source_categories")
    if given:
        return [str(c) for c in given]
    try:
        stored = json.loads(_stored(db_path, recipe_id, "source_categories_json") or "[]")
    except json.JSONDecodeError:
        return []
    return [str(c) for c in stored] if isinstance(stored, list) else []


def import_draft(  # noqa: PLR0913 -- all parameters are injection points
    draft: dict[str, Any],
    *,
    db_path: str,
    ingested_at: str,
    household: str | None = HOME_HOUSEHOLD,
    draft_name: str,
    score_fn: Callable[[dict[str, Any]], dict[str, Any]] | None = None,
    image_fetch_fn: Callable[[str], bytes] | None = None,
    role_classifier: RoleClassifier | None = None,
    translator: translation.RecipeTranslator | None = None,
    translate: bool = True,
    keep_roles: bool = False,
) -> dict[str, Any]:
    """Rate *draft* like a scraped recipe and store it. Returns the enriched dict.

    *household* joins the recipe (ADR 0036); None only re-stores it ("refresh all"). A recipe
    another household has too is refused (``SharedRecipeError``), not rewritten for both.

    Like a link import, the stored recipe is translated right away (ADR 0008 step 2)
    unless *translate* is false ("refresh all" translates everything afterwards).

    With *keep_roles* (an edit from the web app) unchanged lines of the stored row keep their
    structural role (``recipe_build``); "refresh all" leaves it off so new role rules apply.
    """
    title = str(draft.get("title") or "").strip()
    ingredients = _lines(draft.get("ingredients"))
    if not title or not ingredients:
        raise ValueError("A recipe needs a title and at least one ingredient.")
    origin = str(draft.get("source_kind") or "text")
    if origin not in DRAFT_ORIGINS:
        raise ValueError(f"Unknown source_kind: {origin!r}")

    recipe_id = draft_recipe_id(draft, draft_name)
    source_url = str(draft.get("source_url") or "").strip() or "manual"
    raw = {
        "title": title,
        "source_url": source_url,
        "ingredients": ingredients,
        "instructions": _lines(draft.get("instructions")),
        **{key: draft.get(key) for key in _TIME_KEYS},
        # Portions the amounts are for: the scorer needs them for the dose per serving (ADR 0028).
        "servings": parse_servings(draft.get("servings")),
        # The portal's categories settle a generic cut's species, like on the first import.
        "source_categories": _source_categories(draft, db_path, recipe_id),
    }
    classifier = (
        role_classifier if role_classifier is not None else default_role_classifier(db_path)
    )
    kept = _kept_roles(db_path, recipe_id) if keep_roles else None
    recipe = build_recipe_dict(source_url, recipe_id, raw, classifier, kept)
    enriched = (score_fn if score_fn is not None else score_recipe)(recipe)
    enriched["id"] = recipe_id
    enriched["origin"] = origin
    enriched["servings"] = parse_servings(draft.get("servings"))
    enriched.setdefault("instructions", recipe["instructions"])
    enriched.setdefault("source_categories", recipe["source_categories"])
    for key in _TIME_KEYS:
        enriched.setdefault(key, recipe.get(key))

    image_url = draft.get("image_url")
    new_image = (
        download_recipe_image(
            str(image_url),
            str(Path(db_path).parent / _IMAGE_DIR_NAME),
            recipe_id,
            fetch_fn=image_fetch_fn,
        )
        if image_url
        else None
    )
    enriched["image_path"] = new_image or _stored(db_path, recipe_id, "image_path")

    conn = connect(db_path)
    try:
        create_schema(conn)
        if household is not None:
            refuse_shared(conn, recipe_id, household)
        upsert_recipe(conn, enriched, ingested_at)
        if household is not None:
            add_membership(conn, recipe_id, household, ingested_at)
        conn.commit()
        effective_translator = translation.resolve(translator, db_path) if translate else None
        if effective_translator is not None:
            translation.translate_after_import(conn, recipe_id, effective_translator)
    finally:
        conn.close()
    return enriched


def stored_drafts(db_path: str) -> list[tuple[str, dict[str, Any]]]:
    """Rows that "refresh all" re-rates from their stored lines instead of fetching.

    Covers every origin in ``DRAFT_ORIGINS`` (photo, text, social, edited, generated).
    Older rows without origin are left
    to the URL logic of ``refresh.refresh_all``.
    """
    if not Path(db_path).exists():
        return []
    conn = connect(db_path)
    try:
        create_schema(conn)
        origins = sorted(DRAFT_ORIGINS)
        marks = ", ".join("?" for _ in origins)
        rows = conn.execute(
            "SELECT id, title, source_url, ingredients_json, instructions_json, origin,"
            " servings, prep_time_minutes, cook_time_minutes, rest_time_minutes, total_time_minutes"
            f" FROM recipes WHERE origin IN ({marks})",
            origins,
        ).fetchall()
    finally:
        conn.close()
    deleted = deleted_recipe_ids(db_path)  # trash is not re-rated (ADR 0013)
    drafts = []
    for rid, title, url, ingredients_json, instructions_json, origin, servings, *times in rows:
        if rid in deleted:
            continue
        lines = [str(i.get("raw", "")) for i in json.loads(ingredients_json or "[]")]
        drafts.append(
            (
                str(url),
                {
                    "id": rid,
                    "title": title,
                    "ingredients": lines,
                    "instructions": json.loads(instructions_json or "[]"),
                    "source_kind": origin,
                    "source_url": "" if url == "manual" else url,
                    "servings": servings,
                    **dict(zip(_TIME_KEYS, times, strict=True)),
                },
            )
        )
    return drafts


OWN_VERSION_KIND = "own"
"""``source_kind`` of an edit the household keeps as its own version."""


def _save_own_version(draft: dict[str, Any], db_path: str, household: str) -> int:
    """Store *draft* as *household*'s own version (``own_version.save``); the recipe row stays."""
    # Imported here: own_version builds on write_variant, which a plain draft import never needs.
    from daolicious_ingest import own_version  # noqa: PLC0415

    enriched = own_version.save(
        draft,
        db_path=db_path,
        household=household,
        written_at=datetime.now(UTC).replace(microsecond=0).isoformat(),
    )
    print(f"  OK      {draft.get('id')}  verdict={enriched.get('verdict_name', '')}  own-version")
    print("\nSummary: 1 refreshed, 0 skipped, 0 failed.")
    return 0


def main(argv: list[str] | None = None) -> int:
    """CLI entry point; returns the exit code."""
    parser = argparse.ArgumentParser(prog="python -m daolicious_ingest.import_draft")
    parser.add_argument("draft", help="Path of the reviewed draft.json")
    parser.add_argument("--db", default="data/recipes.db")
    parser.add_argument(
        "--household", default=HOME_HOUSEHOLD, help="Household that gets the recipe (ADR 0036)"
    )
    translation.add_later_option(parser)
    args = parser.parse_args(argv)
    path = Path(args.draft)
    try:
        draft = json.loads(path.read_text(encoding="utf-8"))
        if draft.get("source_kind") == OWN_VERSION_KIND:
            return _save_own_version(draft, args.db, args.household)
        print_found(draft)
        enriched = import_draft(
            draft,
            db_path=args.db,
            ingested_at=datetime.now(UTC).replace(microsecond=0).isoformat(),
            draft_name=path.parent.name,
            household=args.household,
            keep_roles=True,
            translate=not args.translate_later,
        )
    except (OSError, ValueError) as exc:
        print(f"  ERR     {path}  -- {exc}")
        print("Error-Code: invalid_draft")
        return 1
    print(f"  OK      {enriched['id']}  verdict={enriched.get('verdict_name', '')}  draft")
    print("\nSummary: 1 refreshed, 0 skipped, 0 failed.")
    if args.translate_later:
        translation.say_later(args.db)
    return 0


if __name__ == "__main__":
    sys.exit(main())
