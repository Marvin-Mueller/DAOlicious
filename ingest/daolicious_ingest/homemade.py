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
rebuild the rows whose stamp no longer matches; rows nothing needs any more go.

CLI (web app)::

    python -m daolicious_ingest.homemade --db <db> --household <id> link <ingredient> <recipe id>
    python -m daolicious_ingest.homemade --db <db> --household <id> unlink <ingredient>
    python -m daolicious_ingest.homemade --db <db> rebuild
"""

from __future__ import annotations

import argparse
import hashlib
import json
import logging
import sqlite3
import sys
from collections.abc import Callable, Sequence
from dataclasses import dataclass
from datetime import UTC, datetime
from typing import Any

from daolicious_ingest import households, trash
from daolicious_ingest.score_bridge import ScoreBridgeError, score_recipes
from daolicious_ingest.write_db import HOME_HOUSEHOLD, connect, create_schema

ScoreMany = Callable[[list[dict[str, Any]]], list[dict[str, Any]]]

MAX_DEPTH = 3
"""Links inside homemade recipes resolve this deep; deeper ones count as bought."""

BATCH = 20
"""Hosts per scorer call; a failing batch is retried one host at a time."""

_SCORE_ERRORS = (ScoreBridgeError, ValueError, TypeError, KeyError, RuntimeError, OSError)

_log = logging.getLogger(__name__)


class UnknownRecipeError(ValueError):
    """The homemade recipe does not exist, or the household does not have it (ADR 0036)."""


@dataclass(frozen=True)
class Link:
    """One stored link of a household."""

    canonical_name: str
    recipe_id: str


def _key(name: str) -> str:
    return " ".join(name.split()).casefold()


def _sees(conn: sqlite3.Connection, recipe_id: str, household: str) -> bool:
    """A row without memberships is household one's (ADR 0036)."""
    found = households.members(conn, recipe_id)
    return household in found if found else household == HOME_HOUSEHOLD


def _row(conn: sqlite3.Connection, recipe_id: str) -> dict[str, Any] | None:
    conn.row_factory = sqlite3.Row
    try:
        row = conn.execute(
            "SELECT id, title, source_url, ingredients_json, instructions_json, servings, "
            "source_categories_json, flags_json, rules_stamp FROM recipes WHERE id = ?",
            (recipe_id,),
        ).fetchone()
    finally:
        conn.row_factory = None
    return dict(row) if row is not None else None


def _delete_link(conn: sqlite3.Connection, household: str, canonical_name: str) -> None:
    """Drops the household's link for *canonical_name*, matched like the rebuild matches lines.

    SQLite's ``lower()`` folds ASCII only, so "Öl" and "öl" are compared in Python.
    """
    key = _key(canonical_name)
    stored = conn.execute(
        "SELECT canonical_name FROM homemade_links WHERE household_id = ?", (household,)
    ).fetchall()
    conn.executemany(
        "DELETE FROM homemade_links WHERE household_id = ? AND canonical_name = ?",
        [(household, name) for (name,) in stored if _key(str(name)) == key],
    )


def links_of(conn: sqlite3.Connection, household: str) -> list[Link]:
    """The household's links, by ingredient."""
    rows = conn.execute(
        "SELECT canonical_name, recipe_id FROM homemade_links WHERE household_id = ? "
        "ORDER BY canonical_name",
        (household,),
    ).fetchall()
    return [Link(str(c), str(r)) for c, r in rows]


def _names(row: dict[str, Any]) -> set[str]:
    lines = json.loads(row["ingredients_json"] or "[]")
    return {
        _key(str(line.get("canonical_name") or ""))
        for line in lines
        if isinstance(line, dict) and line.get("canonical_name")
    }


class _Household:
    """What one rebuild needs to know about a household, read once."""

    def __init__(self, conn: sqlite3.Connection, db_path: str, household: str) -> None:
        self.conn = conn
        self.household = household
        trashed = trash.deleted_by(db_path, household)
        self.links: dict[str, Link] = {}
        for link in links_of(conn, household):
            if link.recipe_id not in trashed and _sees(conn, link.recipe_id, household):
                self.links[_key(link.canonical_name)] = link
        self._rows: dict[str, dict[str, Any] | None] = {}

    def row(self, recipe_id: str) -> dict[str, Any] | None:
        if recipe_id not in self._rows:
            self._rows[recipe_id] = _row(self.conn, recipe_id)
        return self._rows[recipe_id]

    def used(self, recipe_id: str, seen: tuple[str, ...] = ()) -> list[Link]:
        """Links *recipe_id* uses; a link that leads back into *seen* or too deep is dropped."""
        row = self.row(recipe_id)
        if row is None or len(seen) >= MAX_DEPTH:
            return []
        path = (*seen, recipe_id)
        return [
            link
            for name in sorted(_names(row))
            if (link := self.links.get(name)) is not None
            and not self._reaches(link.recipe_id, path)
        ]

    def _reaches(self, recipe_id: str, path: tuple[str, ...]) -> bool:
        if recipe_id in path:
            return True
        row = self.row(recipe_id)
        if row is None or len(path) >= MAX_DEPTH:
            return False
        return any(
            self._reaches(link.recipe_id, (*path, recipe_id))
            for name in _names(row)
            if (link := self.links.get(name)) is not None
        )


def _stamp(host: dict[str, Any], carried: list[dict[str, Any]]) -> str:
    payload = json.dumps(
        [
            host.get("rules_stamp"),
            host.get("ingredients_json"),
            host.get("flags_json"),
            host.get("servings"),
            carried,
        ],
        sort_keys=True,
        ensure_ascii=False,
        separators=(",", ":"),
    )
    return hashlib.sha256(payload.encode("utf-8")).hexdigest()


def _flags_for(home: _Household, recipe_id: str, seen: tuple[str, ...]) -> list[Any]:
    """The flags a homemade recipe carries: its own overlay when it links lines itself."""
    row = home.row(recipe_id)
    if row is None:
        return []
    inner = home.used(recipe_id, seen)
    if not inner:
        return list(json.loads(row["flags_json"] or "[]"))
    stored = home.conn.execute(
        "SELECT flags_json FROM recipe_homemade_flags WHERE recipe_id = ? AND household_id = ?",
        (recipe_id, home.household),
    ).fetchone()
    return list(json.loads(stored[0])) if stored else list(json.loads(row["flags_json"] or "[]"))


def _carried(home: _Household, host_id: str) -> list[dict[str, Any]]:
    """The scorer's ``homemade`` input for *host_id*, in a stable order."""
    carried = []
    for link in home.used(host_id):
        linked = home.row(link.recipe_id)
        if linked is None:
            continue
        carried.append(
            {
                "canonical_name": link.canonical_name,
                "recipe_id": link.recipe_id,
                "flags": _flags_for(home, link.recipe_id, (host_id,)),
                "servings": linked["servings"],
            }
        )
    return carried


def _hosts(home: _Household) -> list[str]:
    """Recipes of the household that hold a line of a linked ingredient."""
    if not home.links:
        return []
    rows = home.conn.execute("SELECT id FROM recipes ORDER BY id").fetchall()
    return [
        str(rid)
        for (rid,) in rows
        if _sees(home.conn, str(rid), home.household)
        and (row := home.row(str(rid))) is not None
        and _names(row) & home.links.keys()
    ]


def _scorer_input(row: dict[str, Any], carried: list[dict[str, Any]]) -> dict[str, Any]:
    """The stored lines with their roles, as the scorer wrote them, plus the links."""
    return {
        "id": row["id"],
        "title": row["title"],
        "source_url": row["source_url"] or "",
        "ingredients": json.loads(row["ingredients_json"] or "[]"),
        "instructions": json.loads(row["instructions_json"] or "[]"),
        "servings": row["servings"],
        "source_categories": json.loads(row["source_categories_json"] or "[]"),
        "homemade": carried,
    }


def rebuild(
    conn: sqlite3.Connection, db_path: str, household: str, score_many: ScoreMany | None = None
) -> int:
    """Bring *household*'s overlay rows up to date; returns how many were rated again.

    Runs up to :data:`MAX_DEPTH` passes, so a homemade recipe that itself links a line
    (pesto with our own oil) is rated before the recipes that use it.
    """
    score = score_many if score_many is not None else score_recipes
    home = _Household(conn, db_path, household)
    hosts = _hosts(home)
    conn.execute(
        "DELETE FROM recipe_homemade_flags WHERE household_id = ? AND recipe_id NOT IN "
        "(SELECT value FROM json_each(?))",
        (household, json.dumps([h for h in hosts if home.used(h)])),
    )
    rated = 0
    for _ in range(MAX_DEPTH):
        due: list[tuple[dict[str, Any], list[dict[str, Any]], str]] = []
        for host_id in hosts:
            row = home.row(host_id)
            carried = _carried(home, host_id)
            if row is None or not carried:
                continue
            stamp = _stamp(row, carried)
            stored = conn.execute(
                "SELECT links_stamp FROM recipe_homemade_flags"
                " WHERE recipe_id = ? AND household_id = ?",
                (host_id, household),
            ).fetchone()
            if stored is None or stored[0] != stamp:
                due.append((row, carried, stamp))
        if not due:
            break
        for row, stamp, enriched in _score(score, due):
            conn.execute(
                "INSERT OR REPLACE INTO recipe_homemade_flags (recipe_id, household_id, flags_json,"
                " flags_version, verdict, has_unfixable_core, links_stamp)"
                " VALUES (?, ?, ?, ?, ?, ?, ?)",
                (
                    row["id"],
                    household,
                    json.dumps(enriched.get("flags", []), ensure_ascii=False),
                    enriched.get("flags_version"),
                    int(enriched.get("verdict", 0)),
                    int(bool(enriched.get("has_unfixable_core"))),
                    stamp,
                ),
            )
            rated += 1
    return rated


def _score(
    score: ScoreMany, due: list[tuple[dict[str, Any], list[dict[str, Any]], str]]
) -> list[tuple[dict[str, Any], str, dict[str, Any]]]:
    """Rated hosts with their stamps; a host the scorer fails on is left out and logged.

    Its stored row keeps the old stamp, so the next rebuild tries it again, and one broken
    host never holds back the overlays of all the others.
    """
    rated: list[tuple[dict[str, Any], str, dict[str, Any]]] = []
    for start in range(0, len(due), BATCH):
        batch = due[start : start + BATCH]
        try:
            results = score([_scorer_input(r, c) for r, c, _ in batch])
            rated.extend(
                (row, stamp, enriched)
                for (row, _, stamp), enriched in zip(batch, results, strict=True)
            )
            continue
        except _SCORE_ERRORS:
            if len(batch) == 1:
                _log.warning("homemade overlay not rated: %s", batch[0][0]["id"], exc_info=True)
                continue
        for one in batch:
            rated.extend(_score(score, [one]))
    return rated


def rebuild_all(conn: sqlite3.Connection, db_path: str, score_many: ScoreMany | None = None) -> int:
    """Every household with a link or an overlay row (the start after an update).

    Commits per household, so a problem in one household keeps the others' fresh rows.
    """
    rows = conn.execute(
        "SELECT household_id FROM homemade_links"
        " UNION SELECT household_id FROM recipe_homemade_flags"
    ).fetchall()
    rated = 0
    for (household,) in rows:
        try:
            rated += rebuild(conn, db_path, str(household), score_many)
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
        if _row(conn, recipe_id) is None or not _sees(conn, recipe_id, household):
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
    actions.add_parser("rebuild")
    try:
        rated = _run(parser.parse_args(argv))
    except UnknownRecipeError as exc:
        print(f"Error: {exc}", file=sys.stderr)
        return 2
    print(f"Summary: {rated} rated.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
