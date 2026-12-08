"""Recipes join a household by membership (ADR 0036 decision 5, wish 17b part 2)."""

from __future__ import annotations

import json
import sqlite3
from pathlib import Path
from typing import Any

import pytest

from daolicious_ingest.households import SharedRecipeError
from daolicious_ingest.import_draft import import_draft
from daolicious_ingest.importer import import_url
from daolicious_ingest.refresh import refresh_all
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


def test_create_schema_gives_household_one_every_row_without_a_membership(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    conn = connect(db)
    create_schema(conn)
    upsert_recipe(conn, _recipe("b"), NOW)  # e.g. an older ingest after a rollback
    add_membership(conn, "c", "family-2", NOW)
    upsert_recipe(conn, _recipe("c"), NOW)
    create_schema(conn)
    conn.commit()
    conn.close()
    # Another household joining "b" later no longer hides it from household one.
    assert _members(db) == {("b", "home"), ("c", "family-2")}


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


URL = "https://www.chefkoch.de/rezepte/4432551781096876/Erdbeer-Holunderblueten-Marmelade.html"


def _scrape(calls: list[str], title: str = "Marmelade") -> Any:
    def scrape(url: str) -> dict[str, Any]:
        calls.append(url)
        return {"title": title, "source_url": url, "ingredients": ["200 g Zucker"],
                "instructions": ["Kochen."]}  # fmt: skip

    return scrape


def _import(db: str, household: str | None, calls: list[str], title: str = "Marmelade") -> Any:
    return import_url(URL, db_path=db, ingested_at=NOW, household=household,
                      scrape_fn=_scrape(calls, title), score_fn=_score,
                      image_fetch_fn=lambda _u: b"", role_classifier=_NoRoles(),
                      translator=None)  # fmt: skip


def _title(db: str, rid: str) -> str:
    conn = sqlite3.connect(db)
    try:
        return str(conn.execute("SELECT title FROM recipes WHERE id = ?", (rid,)).fetchone()[0])
    finally:
        conn.close()


def test_second_household_joins_a_stored_recipe_without_importing_it_again(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    calls: list[str] = []
    first = _import(db, "home", calls)
    joined = _import(db, "family-2", calls, title="Changed on the site")
    assert calls == [URL]  # no second scrape, no scoring
    assert joined["id"] == first["id"]
    assert joined["verdict_name"] == "Yellow"
    assert _title(db, first["id"]) == "Marmelade"
    assert _members(db) == {(first["id"], "home"), (first["id"], "family-2")}


def test_a_shared_recipe_is_not_rewritten_by_one_household(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    calls: list[str] = []
    first = _import(db, "home", calls)
    _import(db, "family-2", calls)
    _import(db, "home", calls, title="Changed on the site")
    assert calls == [URL]
    assert _title(db, first["id"]) == "Marmelade"


def test_a_recipe_only_one_household_has_is_imported_again_by_it(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    calls: list[str] = []
    first = _import(db, "home", calls)
    _import(db, "home", calls, title="Changed on the site")
    assert calls == [URL, URL]
    assert _title(db, first["id"]) == "Changed on the site"


def test_editing_a_recipe_another_household_has_is_refused(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    import_draft(DRAFT, db_path=db, ingested_at=NOW, draft_name="abc", score_fn=_score,
                 role_classifier=_NoRoles(), translate=False)  # fmt: skip
    conn = connect(db)
    add_membership(conn, "eigen-abc", "family-2", NOW)
    conn.commit()
    conn.close()
    with pytest.raises(SharedRecipeError):
        import_draft({**DRAFT, "title": "Neu"}, db_path=db, ingested_at=NOW, draft_name="abc",
                     score_fn=_score, role_classifier=_NoRoles(), translate=False)  # fmt: skip
    assert _title(db, "eigen-abc") == "Omas Linsensuppe"


def test_refresh_that_moves_a_recipe_to_a_new_id_keeps_its_households(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    conn = connect(db)
    create_schema(conn)
    upsert_recipe(conn, {**_recipe("old-id"), "source_url": URL}, NOW)
    add_membership(conn, "old-id", "family-2", NOW)
    conn.commit()
    conn.close()
    calls: list[str] = []
    results = refresh_all(db_path=db, now_fn=lambda: NOW, scrape_fn=_scrape(calls), score_fn=_score,
                          delay_s=0, delay_fn=lambda _s: None, translator=None)  # fmt: skip
    (new_id,) = [r["id"] for r in results if r["status"] == "ok"]
    assert new_id != "old-id"
    assert (new_id, "family-2") in _members(db)
    assert (new_id, "home") not in _members(db)
