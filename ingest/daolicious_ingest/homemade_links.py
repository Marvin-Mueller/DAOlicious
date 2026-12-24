"""homemade_links.py -- A household's homemade links and the recipe texts they meet (ADR 0073).

Read side of ``homemade.py``: which link a recipe uses, with cycles and depth cut off. Where the
household keeps its own version of a recipe (docs/features/our-version.md), that text is what it
cooks, so an own version counts as host and as homemade recipe in place of the original.
"""

from __future__ import annotations

import hashlib
import json
import sqlite3
from dataclasses import dataclass
from typing import Any

from daolicious_ingest import households, trash, variant_store
from daolicious_ingest.homemade_yield import read_yield
from daolicious_ingest.write_db import HOME_HOUSEHOLD

MAX_DEPTH = 3
"""Links inside homemade recipes resolve this deep; deeper ones count as bought."""

Due = tuple[dict[str, Any], list[dict[str, Any]], str]
"""A text to rate, the links it carries and the stamp to store with the result."""


@dataclass(frozen=True)
class Link:
    """One stored link of a household."""

    canonical_name: str
    recipe_id: str


def key_of(name: str) -> str:
    return " ".join(name.split()).casefold()


def sees(conn: sqlite3.Connection, recipe_id: str, household: str) -> bool:
    """A row without memberships is household one's (ADR 0036)."""
    found = households.members(conn, recipe_id)
    return household in found if found else household == HOME_HOUSEHOLD


def stored_row(conn: sqlite3.Connection, recipe_id: str) -> dict[str, Any] | None:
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


def links_of(conn: sqlite3.Connection, household: str) -> list[Link]:
    """The household's links, by ingredient."""
    rows = conn.execute(
        "SELECT canonical_name, recipe_id FROM homemade_links WHERE household_id = ? "
        "ORDER BY canonical_name",
        (household,),
    ).fetchall()
    return [Link(str(c), str(r)) for c, r in rows]


def names_of(row: dict[str, Any]) -> set[str]:
    lines = json.loads(row["ingredients_json"] or "[]")
    return {
        key_of(str(line.get("canonical_name") or ""))
        for line in lines
        if isinstance(line, dict) and line.get("canonical_name")
    }


class Household:
    """What one rebuild needs to know about a household, read once."""

    def __init__(self, conn: sqlite3.Connection, db_path: str, household: str) -> None:
        self.conn = conn
        self.household = household
        trashed = trash.deleted_by(db_path, household)
        self.links: dict[str, Link] = {}
        for link in links_of(conn, household):
            if link.recipe_id not in trashed and sees(conn, link.recipe_id, household):
                self.links[key_of(link.canonical_name)] = link
        self._rows: dict[str, dict[str, Any] | None] = {}
        self.own_ids = _own_ids(conn, household)

    def row(self, recipe_id: str) -> dict[str, Any] | None:
        if recipe_id not in self._rows:
            self._rows[recipe_id] = stored_row(self.conn, recipe_id)
        return self._rows[recipe_id]

    def own(self, recipe_id: str) -> dict[str, Any] | None:
        """The household's own version laid over the recipe; None when it keeps none."""
        row = self.row(recipe_id) if recipe_id in self.own_ids else None
        # Read fresh: a rebuild rates own versions in place, and later passes carry the result.
        return None if row is None else _own_row(self.conn, row, self.household)

    def cooked(self, recipe_id: str) -> dict[str, Any] | None:
        """The text the household cooks: its own version, else the recipe."""
        return self.own(recipe_id) or self.row(recipe_id)

    def used(
        self, row: dict[str, Any] | None, recipe_id: str, seen: tuple[str, ...] = ()
    ) -> list[Link]:
        """Links the text *row* uses; one that leads back into *seen* or too deep is dropped."""
        if row is None or len(seen) >= MAX_DEPTH:
            return []
        path = (*seen, recipe_id)
        return [
            link
            for name in sorted(names_of(row))
            if (link := self.links.get(name)) is not None
            and not self._reaches(link.recipe_id, path)
        ]

    def _reaches(self, recipe_id: str, path: tuple[str, ...]) -> bool:
        if recipe_id in path:
            return True
        row = self.cooked(recipe_id)
        if row is None or len(path) >= MAX_DEPTH:
            return False
        # A yoghurt started with yoghurt: that line is bought in the own recipe itself (``used``
        # drops it there), so it is no reason to drop the link in every other recipe.
        return any(
            self._reaches(link.recipe_id, (*path, recipe_id))
            for name in names_of(row)
            if (link := self.links.get(name)) is not None and link.recipe_id != recipe_id
        )


def _own_ids(conn: sqlite3.Connection, household: str) -> set[str]:
    rows = conn.execute(
        "SELECT recipe_id FROM recipe_variants WHERE base = ? AND concerns = ?",
        (variant_store.own_base(household), variant_store.OWN_CONCERNS),
    ).fetchall()
    return {str(rid) for (rid,) in rows}


def _own_row(
    conn: sqlite3.Connection, row: dict[str, Any], household: str
) -> dict[str, Any] | None:
    own = conn.execute(
        "SELECT ingredients_json, instructions_json, flags_json, rules_stamp, title, servings"
        " FROM recipe_variants WHERE recipe_id = ? AND base = ? AND concerns = ?",
        (row["id"], variant_store.own_base(household), variant_store.OWN_CONCERNS),
    ).fetchone()
    if own is None:
        return None
    lines, steps, flags, stamp, title, servings = own
    return {
        **row,
        "ingredients_json": lines,
        "instructions_json": steps,
        "flags_json": flags,
        "rules_stamp": stamp,
        "title": row["title"] if title is None else title,
        "servings": row["servings"] if servings is None else servings,
    }


def stamp_of(host: dict[str, Any], carried: list[dict[str, Any]]) -> str:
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


def _flags_for(home: Household, recipe_id: str, seen: tuple[str, ...]) -> list[Any]:
    """The flags a homemade recipe carries: its own overlay when it links lines itself."""
    row = home.cooked(recipe_id)
    if row is None:
        return []
    if recipe_id in home.own_ids or not home.used(row, recipe_id, seen):
        return list(json.loads(row["flags_json"] or "[]"))
    stored = home.conn.execute(
        "SELECT flags_json FROM recipe_homemade_flags WHERE recipe_id = ? AND household_id = ?",
        (recipe_id, home.household),
    ).fetchone()
    return list(json.loads(stored[0] if stored else row["flags_json"] or "[]"))


def carried_by(home: Household, host: dict[str, Any]) -> list[dict[str, Any]]:
    """The scorer's ``homemade`` input for the text *host*, in a stable order."""
    carried = []
    for link in home.used(host, host["id"]):
        linked = home.cooked(link.recipe_id)
        if linked is None:
            continue
        makes = read_yield(
            str(linked["title"] or ""),
            [str(step) for step in json.loads(linked["instructions_json"] or "[]")],
        )
        carried.append(
            {
                "canonical_name": link.canonical_name,
                "recipe_id": link.recipe_id,
                "flags": _flags_for(home, link.recipe_id, (host["id"],)),
                "servings": linked["servings"],
                "yield_amount": makes[0] if makes else None,
                "yield_unit": makes[1] if makes else None,
            }
        )
    return carried
