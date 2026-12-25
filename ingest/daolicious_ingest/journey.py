"""journey.py -- Store the culinary journey's recipes (docs/features/journey.md).

``journey.json`` holds one dish per country, written for DAOlicious. They are ordinary rows
of ``recipes`` (rated, re-rated and translated like any other) that belong to the reserved
household ``journey``, so no real household sees them in its list until it takes one, which
adds its own membership (ADR 0036 decision 5).

``rerate`` calls :func:`sync` first on every start: it writes the recipes whose text changed and
releases the ones that left the file. Ratings of unchanged rows follow the rules stamp.
"""

from __future__ import annotations

import json
import sqlite3
from collections.abc import Callable
from pathlib import Path
from typing import Any

from daolicious_ingest.llm_role import RoleClassifier
from daolicious_ingest.logs import get_logger
from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.score_bridge import score_each
from daolicious_ingest.write_db import add_membership, upsert_recipe

JOURNEY_HOUSEHOLD = "journey"
"""Reserved household id (``JourneyRecipes.Household`` in the web app); real ones are longer."""

ID_PREFIX = "journey-"
ORIGIN = "journey"
JOURNEY_FILE = Path(__file__).resolve().parent / "journey.json"

BATCH_SIZE = 25
"""Recipes rated at once, like ``rerate``: the machine is small."""

_TIME_KEYS = ("prep_time_minutes", "cook_time_minutes", "rest_time_minutes", "total_time_minutes")

_log = get_logger(__name__)

ScoreMany = Callable[[list[dict[str, Any]]], list[dict[str, Any]]]


def load(path: Path = JOURNEY_FILE) -> dict[str, dict[str, Any]]:
    """The recipes by row id (``journey-<country>``)."""
    recipes = json.loads(path.read_text(encoding="utf-8"))["recipes"]
    return {ID_PREFIX + str(r["country"]): r for r in recipes}


def _text(recipe: dict[str, Any]) -> tuple[Any, ...]:
    """What a change of makes the row out of date."""
    return (
        recipe["title"],
        tuple(recipe["ingredients"]),
        tuple(recipe["instructions"]),
        recipe["servings"],
        *(recipe.get(key) for key in _TIME_KEYS),
    )


def _stored_text(conn: sqlite3.Connection, recipe_id: str) -> tuple[Any, ...] | None:
    row = conn.execute(
        "SELECT title, ingredients_json, instructions_json, servings, prep_time_minutes,"
        " cook_time_minutes, rest_time_minutes, total_time_minutes FROM recipes WHERE id = ?",
        (recipe_id,),
    ).fetchone()
    if row is None:
        return None
    title, lines, steps, *facts = row
    raw = tuple(str(line.get("raw", "")) for line in json.loads(lines or "[]"))
    return (title, raw, tuple(json.loads(steps or "[]")), *facts)


def _members(conn: sqlite3.Connection) -> set[str]:
    rows = conn.execute(
        "SELECT recipe_id FROM recipe_households WHERE household_id = ?", (JOURNEY_HOUSEHOLD,)
    ).fetchall()
    return {str(r[0]) for r in rows}


def _release(conn: sqlite3.Connection, recipe_id: str) -> None:
    """A recipe that left the file: households that took it keep it, else the row goes."""
    conn.execute(
        "DELETE FROM recipe_households WHERE recipe_id = ? AND household_id = ?",
        (recipe_id, JOURNEY_HOUSEHOLD),
    )
    conn.execute(
        "DELETE FROM recipes WHERE id = ? AND NOT EXISTS"
        " (SELECT 1 FROM recipe_households WHERE recipe_id = recipes.id)",
        (recipe_id,),
    )


def sync(  # noqa: PLR0913 -- all keyword-only, each a seam of the caller
    conn: sqlite3.Connection,
    *,
    now: str,
    score_many: ScoreMany,
    recipes: dict[str, dict[str, Any]] | None = None,
    on_batch: Callable[[sqlite3.Connection], None] | None = None,
    make_classifier: Callable[[], RoleClassifier | None] = lambda: None,
) -> int:
    """Bring the journey's rows in step with the file; returns how many were written.

    Commits before the first rating and after every batch, so the app is never locked out of
    the DB while the scorer works. *on_batch* runs in the transaction of each stored batch.
    *make_classifier* judges borderline roles as for an import; only asked when there is work.

    A recipe the scorer refuses is left out (and tried again on the next start) instead of
    stored without a rating.
    """
    wanted = load() if recipes is None else recipes
    known = _members(conn)
    for gone in sorted(known - wanted.keys()):
        _release(conn, gone)
    conn.commit()

    changed = [
        rid
        for rid, recipe in wanted.items()
        if rid not in known or _stored_text(conn, rid) != _text(recipe)
    ]
    classifier = make_classifier() if changed else None
    written = 0
    for start in range(0, len(changed), BATCH_SIZE):
        batch = changed[start : start + BATCH_SIZE]
        inputs = [
            build_recipe_dict("manual", rid, {**wanted[rid], "source_url": "manual"}, classifier)
            for rid in batch
        ]
        before = written
        for rid, enriched in zip(batch, score_each(inputs, score_many), strict=True):
            if isinstance(enriched, Exception):
                _log.warning("journey: %s not rated: %s", rid, enriched)
                continue
            _store(conn, rid, wanted[rid], enriched, now)
            written += 1
        if on_batch is not None and written > before:
            on_batch(conn)
        conn.commit()
    return written


def _store(
    conn: sqlite3.Connection,
    recipe_id: str,
    recipe: dict[str, Any],
    enriched: dict[str, Any],
    now: str,
) -> None:
    enriched["id"] = recipe_id
    enriched["origin"] = ORIGIN
    enriched["servings"] = recipe["servings"]
    enriched["instructions"] = recipe["instructions"]
    for key in _TIME_KEYS:
        enriched[key] = recipe.get(key)
    upsert_recipe(conn, enriched, now)
    add_membership(conn, recipe_id, JOURNEY_HOUSEHOLD, now)
