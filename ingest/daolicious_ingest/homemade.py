"""homemade.py -- A household's own recipe stands in for an ingredient (ADR 0073).

A link says: in this household, every recipe line of ``canonical_name`` is our recipe
``recipe_id`` ("Unsere Gemüsebouillon" for Gemüsebouillon). Links live in ``homemade_links``;
for every recipe of the household that uses a linked ingredient, the C# scorer rates the
recipe once more with the homemade recipe's stored flags in place of the line's own
(``HomemadeMerge``), and the result is the household's row in ``recipe_homemade_flags``.
The runtime reads that row instead of ``recipes.flags_json``; it never merges.

Freshness: ``links_stamp`` hashes the links a recipe uses, the flags of each homemade recipe
and the host's lines, flags, servings and ``rules_stamp``, so a re-import or edit under the
same rules rebuilds the row too. Setting or removing a link and every start (``rerate``)
rebuild the rows whose stamp no longer matches; rows nothing needs any more go. Saving or
importing a recipe does the same for the saving household (:func:`refresh`), in a run of its own
after the save, so a stock used in every soup never makes the save itself time out.

A household's own version of a recipe (``own:<household>`` in ``recipe_variants``) belongs to
one household only, so it needs no overlay: its row is rated with the links in place, and
``ingest_meta`` remembers with which (``homemade_own.py``), so an unlink rates it as bought again.

CLI (web app)::

    python -m daolicious_ingest.homemade --db <db> --household <id> link <ingredient> <recipe id>
    python -m daolicious_ingest.homemade --db <db> --household <id> unlink <ingredient>
    python -m daolicious_ingest.homemade --db <db> --household <id> refresh
    python -m daolicious_ingest.homemade --db <db> rebuild
"""

from __future__ import annotations

import argparse
import json
import logging
import sqlite3
import sys
from collections.abc import Callable, Sequence
from datetime import UTC, datetime
from typing import Any

from daolicious_ingest import homemade_own
from daolicious_ingest.homemade_links import (
    MAX_DEPTH,
    Due,
    Household,
    carried_by,
    key_of,
    names_of,
    sees,
    stamp_of,
    stored_row,
)
from daolicious_ingest.mentioned_foods import OWN, mentioned_foods
from daolicious_ingest.score_bridge import ScoreBridgeError, score_recipes
from daolicious_ingest.write_db import HOME_HOUSEHOLD, connect, create_schema

ScoreMany = Callable[[list[dict[str, Any]]], list[dict[str, Any]]]

BATCH = 20
"""Hosts per scorer call; a failing batch is retried one host at a time."""

_SCORE_ERRORS = (ScoreBridgeError, ValueError, TypeError, KeyError, RuntimeError, OSError)

_log = logging.getLogger(__name__)


class UnknownRecipeError(ValueError):
    """The homemade recipe does not exist, or the household does not have it (ADR 0036)."""


class NotRatedError(RuntimeError):
    """The scorer failed on some recipes, so they keep the rating from before."""


def _delete_link(conn: sqlite3.Connection, household: str, canonical_name: str) -> None:
    """Drops the household's link for *canonical_name*, matched like the rebuild matches lines.

    SQLite's ``lower()`` folds ASCII only, so "Öl" and "öl" are compared in Python.
    """
    key = key_of(canonical_name)
    stored = conn.execute(
        "SELECT canonical_name FROM homemade_links WHERE household_id = ?", (household,)
    ).fetchall()
    conn.executemany(
        "DELETE FROM homemade_links WHERE household_id = ? AND canonical_name = ?",
        [(household, name) for (name,) in stored if key_of(str(name)) == key],
    )


def _hosts(home: Household) -> list[str]:
    """Recipes of the household that hold a line of a linked ingredient."""
    if not home.links:
        return []
    rows = home.conn.execute("SELECT id FROM recipes ORDER BY id").fetchall()
    return [
        str(rid)
        for (rid,) in rows
        if sees(home.conn, str(rid), home.household)
        and (row := home.row(str(rid))) is not None
        and names_of(row) & home.links.keys()
    ]


def _scorer_input(
    row: dict[str, Any], carried: list[dict[str, Any]], *, with_title: bool
) -> dict[str, Any]:
    """The stored lines with their roles, as the scorer wrote them, plus the links."""
    lines = json.loads(row["ingredients_json"] or "[]")
    steps = json.loads(row["instructions_json"] or "[]")
    return {
        "id": row["id"],
        "title": row["title"],
        "source_url": row["source_url"] or "",
        "ingredients": lines,
        "instructions": steps,
        "mentions": mentioned_foods(
            str(row["title"] or ""),
            [str(line.get("raw") or "") for line in lines],
            steps,
            with_title=with_title,
            own=row["source_url"] == OWN,
        ),
        "servings": row["servings"],
        "source_categories": json.loads(row["source_categories_json"] or "[]"),
        "homemade": carried,
    }


def _overlays_due(home: Household, hosts: list[str]) -> list[Due]:
    """Recipes whose overlay row is missing or was rated from other links, lines or flags."""
    due: list[Due] = []
    for host_id in hosts:
        row = home.row(host_id)
        carried = carried_by(home, row) if row is not None else []
        if row is None or not carried:
            continue
        stamp = stamp_of(row, carried)
        stored = home.conn.execute(
            "SELECT links_stamp FROM recipe_homemade_flags"
            " WHERE recipe_id = ? AND household_id = ?",
            (host_id, home.household),
        ).fetchone()
        if stored is None or stored[0] != stamp:
            due.append((row, carried, stamp))
    return due


def _store_overlay(
    home: Household, row: dict[str, Any], stamp: str, enriched: dict[str, Any]
) -> None:
    home.conn.execute(
        "INSERT OR REPLACE INTO recipe_homemade_flags (recipe_id, household_id, flags_json,"
        " flags_version, verdict, has_unfixable_core, links_stamp)"
        " VALUES (?, ?, ?, ?, ?, ?, ?)",
        (
            row["id"],
            home.household,
            json.dumps(enriched.get("flags", []), ensure_ascii=False),
            enriched.get("flags_version"),
            int(enriched.get("verdict", 0)),
            int(bool(enriched.get("has_unfixable_core"))),
            stamp,
        ),
    )


def rebuild(
    conn: sqlite3.Connection, db_path: str, household: str, score_many: ScoreMany | None = None
) -> int:
    """Bring *household*'s overlay rows and own versions up to date; returns how many were rated.

    Runs up to :data:`MAX_DEPTH` passes, so a homemade recipe that itself links a line
    (pesto with our own oil) is rated before the recipes that use it.
    """
    return _rebuild(conn, db_path, household, score_many)[0]


def _rebuild(
    conn: sqlite3.Connection, db_path: str, household: str, score_many: ScoreMany | None
) -> tuple[int, set[str]]:
    """:func:`rebuild`, also naming the recipes the scorer failed on."""
    score = score_many if score_many is not None else score_recipes
    home = Household(conn, db_path, household)
    hosts = _hosts(home)
    conn.execute(
        "DELETE FROM recipe_homemade_flags WHERE household_id = ? AND recipe_id NOT IN "
        "(SELECT value FROM json_each(?))",
        (household, json.dumps([h for h in hosts if home.used(home.row(h), h)])),
    )
    rated = 0
    failed: set[str] = set()
    for _ in range(MAX_DEPTH):
        overlays, own = _overlays_due(home, hosts), homemade_own.due(home)
        if not overlays and not own:
            break
        for row, stamp, enriched in _score(score, overlays, failed, with_title=True):
            _store_overlay(home, row, stamp, enriched)
            rated += 1
        # A version keeps the title of the dish it changed, so its title names no food (ADR 0097).
        for row, stamp, enriched in _score(score, own, failed, with_title=False):
            homemade_own.store(home, row, stamp, enriched)
            rated += 1
    return rated, failed


def refresh(db_path: str, household: str | None, score_many: ScoreMany | None = None) -> int:
    """After *household* saved a recipe (None: all of them): rate what links change.

    Never fails the save: what goes wrong here is caught up on the next start
    (:func:`rebuild_all`). A household without links pays one small read.
    """
    try:
        if household is not None:
            return refresh_strictly(db_path, household, score_many)
        conn = connect(db_path)
        try:
            create_schema(conn)
            return rebuild_all(conn, db_path, score_many)
        finally:
            conn.close()
    except (sqlite3.Error, *_SCORE_ERRORS):
        _log.warning("homemade overlays not refreshed for household %s", household, exc_info=True)
        return 0


def refresh_strictly(db_path: str, household: str, score_many: ScoreMany | None = None) -> int:
    """:func:`refresh` for a run of its own: raises when a recipe keeps its old rating.

    What could be rated is stored first, so the error reports only the rest.
    """
    conn = connect(db_path)
    try:
        create_schema(conn)
        if household not in _households(conn):
            return 0
        rated, failed = _rebuild(conn, db_path, household, score_many)
        conn.commit()
    finally:
        conn.close()
    if failed:
        raise NotRatedError(f"Not rated with the homemade links: {', '.join(sorted(failed))}")
    return rated


def _score(
    score: ScoreMany, due: list[Due], failed: set[str], *, with_title: bool
) -> list[tuple[dict[str, Any], str, dict[str, Any]]]:
    """Rated hosts with their stamps; a host the scorer fails on goes to *failed* and is logged.

    Its stored row keeps the old stamp, so the next rebuild tries it again, and one broken
    host never holds back the overlays of all the others.
    """
    rated: list[tuple[dict[str, Any], str, dict[str, Any]]] = []
    for start in range(0, len(due), BATCH):
        batch = due[start : start + BATCH]
        try:
            results = score([_scorer_input(r, c, with_title=with_title) for r, c, _ in batch])
            rated.extend(
                (row, stamp, enriched)
                for (row, _, stamp), enriched in zip(batch, results, strict=True)
            )
            failed.difference_update(str(row["id"]) for row, _, _ in batch)
            continue
        except _SCORE_ERRORS:
            if len(batch) == 1:
                failed.add(str(batch[0][0]["id"]))
                _log.warning("homemade overlay not rated: %s", batch[0][0]["id"], exc_info=True)
                continue
        for one in batch:
            rated.extend(_score(score, [one], failed, with_title=with_title))
    return rated


def _households(conn: sqlite3.Connection) -> set[str]:
    rows = conn.execute(
        "SELECT household_id FROM homemade_links"
        " UNION SELECT household_id FROM recipe_homemade_flags"
    ).fetchall()
    return {str(household) for (household,) in rows} | homemade_own.households(conn)


def rebuild_all(conn: sqlite3.Connection, db_path: str, score_many: ScoreMany | None = None) -> int:
    """Every household that links or still has something rated with a link (every start).

    Commits per household, so a problem in one household keeps the others' fresh rows.
    """
    rated = 0
    for household in sorted(_households(conn)):
        try:
            rated += rebuild(conn, db_path, household, score_many)
            conn.commit()
        except (sqlite3.Error, *_SCORE_ERRORS):
            conn.rollback()
            _log.warning("homemade overlays not rebuilt for household %s", household, exc_info=True)
    return rated


def link(  # noqa: PLR0913 -- all parameters are injection points
    db_path: str,
    household: str,
    canonical_name: str,
    recipe_id: str,
    *,
    linked_at: str,
    score_many: ScoreMany | None = None,
) -> int:
    """Use *recipe_id* for every line of *canonical_name* in *household*; returns rows rated."""
    name = " ".join(canonical_name.split())
    if not name:
        raise ValueError("A homemade link needs an ingredient.")
    conn = connect(db_path)
    try:
        create_schema(conn)
        if stored_row(conn, recipe_id) is None or not sees(conn, recipe_id, household):
            raise UnknownRecipeError(f"Recipe {recipe_id} not found for this household.")
        _delete_link(conn, household, name)
        conn.execute(
            "INSERT INTO homemade_links (household_id, canonical_name, recipe_id, linked_at)"
            " VALUES (?, ?, ?, ?)",
            (household, name, recipe_id, linked_at),
        )
        rated = rebuild(conn, db_path, household, score_many)
        conn.commit()
    finally:
        conn.close()
    return rated


def unlink(
    db_path: str, household: str, canonical_name: str, *, score_many: ScoreMany | None = None
) -> int:
    """Rate *canonical_name* as bought again in *household*; returns rows rated."""
    conn = connect(db_path)
    try:
        create_schema(conn)
        _delete_link(conn, household, canonical_name)
        rated = rebuild(conn, db_path, household, score_many)
        conn.commit()
    finally:
        conn.close()
    return rated


def _run(args: argparse.Namespace) -> int:
    if args.action == "link":
        now = datetime.now(UTC).isoformat(timespec="seconds")
        return link(args.db, args.household, args.ingredient, args.recipe, linked_at=now)
    if args.action == "unlink":
        return unlink(args.db, args.household, args.ingredient)
    if args.action == "refresh":
        return refresh_strictly(args.db, args.household)
    conn = connect(args.db)
    try:
        create_schema(conn)
        rated = rebuild_all(conn, args.db)
        conn.commit()
    finally:
        conn.close()
    return rated


def main(argv: Sequence[str] | None = None) -> int:
    """CLI entry point; returns the exit code."""
    parser = argparse.ArgumentParser(prog="python -m daolicious_ingest.homemade")
    parser.add_argument("--db", default="data/recipes.db")
    parser.add_argument("--household", default=HOME_HOUSEHOLD)
    actions = parser.add_subparsers(dest="action", required=True)
    linking = actions.add_parser("link")
    linking.add_argument("ingredient")
    linking.add_argument("recipe")
    actions.add_parser("unlink").add_argument("ingredient")
    actions.add_parser("refresh")
    actions.add_parser("rebuild")
    try:
        rated = _run(parser.parse_args(argv))
    except UnknownRecipeError as exc:
        print(f"Error: {exc}", file=sys.stderr)
        return 2
    except NotRatedError as exc:
        print(f"Error: {exc}", file=sys.stderr)
        return 1
    print(f"Summary: {rated} rated.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
