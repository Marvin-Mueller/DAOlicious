"""Recipes join a household by membership (ADR 0036 decision 5, wish 17b part 2)."""

from __future__ import annotations

import json
import sqlite3
from pathlib import Path
from typing import Any

import pytest

from daolicious_ingest.import_draft import import_draft
from daolicious_ingest.trash import deleted_recipe_ids
from daolicious_ingest.write_db import add_membership, connect, create_schema, upsert_recipe

NOW = "2026-12-08T10:00:00+00:00"


def _recipe(rid: str) -> dict[str, Any]:
    return {"id": rid, "title": rid, "source_url": "manual", "verdict": 0,
            "has_unfixable_core": False}  # fmt: skip


def _members(db: str) -> set[tuple[str, str]]:
    conn = sqlite3.connect(db)
    try:
        return set(conn.execute("SELECT recipe_id, household_id FROM recipe_households"))
    finally:
        conn.close()


def _score(recipe: dict[str, Any]) -> dict[str, Any]:
    return {**recipe, "verdict": 1, "verdict_name": "Yellow", "has_unfixable_core": False,
            "flags": []}  # fmt: skip


class _NoRoles:
    def classify(self, recipe: Any, names: Any) -> dict[str, str]:
        return {}


DRAFT = {"title": "Omas Linsensuppe", "ingredients": ["200 g Linsen"], "instructions": ["Kochen."],
         "source_kind": "text"}  # fmt: skip


def test_existing_rows_join_household_one_when_the_table_is_created(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    conn = sqlite3.connect(db)
    conn.execute(
        "CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL,"
        " verdict INTEGER NOT NULL, has_unfixable_core INTEGER NOT NULL,"
        " ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL, ingested_at TEXT NOT NULL)"
    )
    conn.execute(
        "INSERT INTO recipes VALUES ('a', 'Gratin', 'manual', 1, 0, '[]', '[]', '2026-01-01')"
    )
    create_schema(conn)
    conn.commit()
    conn.close()
    assert _members(db) == {("a", "home")}


def test_second_create_schema_adds_no_membership_again(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    conn = connect(db)
    create_schema(conn)
    upsert_recipe(conn, _recipe("b"), NOW)  # e.g. re-rating: no membership
    create_schema(conn)
    conn.commit()
    conn.close()
    assert _members(db) == set()


def test_add_membership_is_idempotent_and_keeps_the_first_date(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    conn = connect(db)
    create_schema(conn)
    upsert_recipe(conn, _recipe("a"), NOW)
    add_membership(conn, "a", "family-2", NOW)
    add_membership(conn, "a", "family-2", "2027-01-01T00:00:00+00:00")
    (added,) = conn.execute("SELECT added_at FROM recipe_households").fetchone()
    with pytest.raises(ValueError, match="household_id"):
        add_membership(conn, "a", " ", NOW)
    conn.close()
    assert added == NOW


def test_import_draft_joins_the_given_household_and_a_refresh_joins_none(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    import_draft(DRAFT, db_path=db, ingested_at=NOW, draft_name="abc", score_fn=_score,
                 role_classifier=_NoRoles(), translate=False, household="family-2")  # fmt: skip
    import_draft(DRAFT, db_path=db, ingested_at=NOW, draft_name="abc", score_fn=_score,
                 role_classifier=_NoRoles(), translate=False, household=None)  # fmt: skip
    assert _members(db) == {("eigen-abc", "family-2")}


def test_import_draft_joins_household_one_by_default(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    import_draft(DRAFT, db_path=db, ingested_at=NOW, draft_name="abc", score_fn=_score,
                 role_classifier=_NoRoles(), translate=False)  # fmt: skip
    assert _members(db) == {("eigen-abc", "home")}


def _extras(folder: Path, *deleted: str) -> None:
    folder.mkdir(parents=True, exist_ok=True)
    entries = [{"recipeId": rid, "deletedAt": NOW} for rid in deleted]
    (folder / "recipe-extras.json").write_text(json.dumps(entries), encoding="utf-8")


def _db_with(tmp_path: Path, members: list[tuple[str, str]], rows: list[str]) -> str:
    db = str(tmp_path / "recipes.db")
    conn = connect(db)
    create_schema(conn)
    for rid in rows:
        upsert_recipe(conn, _recipe(rid), NOW)
    for rid, household in members:
        add_membership(conn, rid, household, NOW)
    conn.commit()
    conn.close()
    return db


def test_trash_without_other_households_is_household_ones_trash(tmp_path: Path) -> None:
    db = _db_with(tmp_path, [("a", "home")], ["a", "b"])
    _extras(tmp_path, "a", "b")
    assert deleted_recipe_ids(db) == {"a", "b"}


def test_trash_keeps_a_recipe_another_household_still_has(tmp_path: Path) -> None:
    db = _db_with(tmp_path, [("a", "home"), ("a", "family-2"), ("c", "family-2")], ["a", "c"])
    _extras(tmp_path, "a")
    _extras(tmp_path / "households" / "family-2", "c")
    assert deleted_recipe_ids(db) == {"c"}


def test_trash_needs_every_household_that_has_it(tmp_path: Path) -> None:
    db = _db_with(tmp_path, [("a", "home"), ("a", "family-2")], ["a"])
    _extras(tmp_path, "a")
    _extras(tmp_path / "households" / "family-2", "a")
    assert deleted_recipe_ids(db) == {"a"}


def test_trash_reads_a_db_from_before_memberships(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    sqlite3.connect(db).close()
    _extras(tmp_path, "a")
    assert deleted_recipe_ids(db) == {"a"}
