"""Tests for a household's own version of a recipe (own_version.py, wish 43b)."""

from __future__ import annotations

import json
import sqlite3
from typing import Any

import pytest

from daolicious_ingest import own_version
from daolicious_ingest.own_version import UnknownRecipeError, diff_lines
from daolicious_ingest.write_db import add_membership, create_schema, upsert_recipe
from daolicious_ingest.write_variant import refresh_variants, stale_variants

NOW = "2026-12-09T10:00:00+00:00"
LINES = ["500 g Kartoffeln", "200 ml Sahne", "1 Prise Salz"]
STEPS = ["Kartoffeln schneiden.", "Mit Sahne übergiessen und 40 Minuten backen."]


def _score(recipe: dict[str, Any]) -> dict[str, Any]:
    return {
        **recipe,
        "verdict": 0,
        "has_unfixable_core": False,
        "flags": [],
        "flags_version": 6,
        "nutrition": {"kcal": 321},
    }


def _recipe(**overrides: Any) -> dict[str, Any]:
    recipe: dict[str, Any] = {
        "id": "gratin",
        "title": "Kartoffelgratin",
        "source_url": "https://example.org/gratin",
        "verdict": 1,
        "has_unfixable_core": False,
        "ingredients": [{"raw": line} for line in LINES],
        "flags": [],
        "instructions": list(STEPS),
        "prep_time_minutes": 15,
        "cook_time_minutes": 40,
        "total_time_minutes": 55,
        "servings": 4,
    }
    recipe.update(overrides)
    return recipe


@pytest.fixture
def db(tmp_path):
    path = str(tmp_path / "recipes.db")
    conn = sqlite3.connect(path)
    create_schema(conn)
    upsert_recipe(conn, _recipe(), NOW)
    add_membership(conn, "gratin", "home", NOW)
    add_membership(conn, "gratin", "h2", NOW)
    conn.commit()
    conn.close()
    return path


def _draft(**overrides: Any) -> dict[str, Any]:
    draft: dict[str, Any] = {
        "id": "gratin",
        "title": "Kartoffelgratin",
        "ingredients": ["500 g Kartoffeln", "200 ml Hafersahne", "1 Prise Salz", "Muskat"],
        "instructions": list(STEPS),
        "prep_time_minutes": 15,
        "cook_time_minutes": 40,
        "total_time_minutes": 55,
        "servings": 4,
    }
    draft.update(overrides)
    return draft


def _save(db: str, household: str = "home", **overrides: Any) -> dict[str, Any]:
    return own_version.save(
        _draft(**overrides),
        db_path=db,
        household=household,
        written_at=NOW,
        score_fn=_score,
        role_classifier=None,
    )


def _rows(db: str) -> list[dict[str, Any]]:
    conn = sqlite3.connect(db)
    conn.row_factory = sqlite3.Row
    try:
        return [dict(r) for r in conn.execute("SELECT * FROM recipe_variants ORDER BY base")]
    finally:
        conn.close()


def _recipe_row(db: str) -> tuple[str, str]:
    conn = sqlite3.connect(db)
    try:
        return conn.execute(
            "SELECT title, ingredients_json FROM recipes WHERE id = 'gratin'"
        ).fetchone()
    finally:
        conn.close()


@pytest.fixture(autouse=True)
def _no_llm_roles(monkeypatch):
    monkeypatch.setattr(own_version, "default_role_classifier", lambda _db: None)


def test_the_diff_keeps_equal_lines_pairs_changed_ones_and_names_new_and_removed():
    replaces, changed, removed = diff_lines(["a", "b", "c", "d"], ["A", "x", "c", "new", "y"])
    assert replaces == [0, 1, 2, 3, -1]
    assert changed == [1, 3, 4]
    assert removed == []
    replaces, changed, removed = diff_lines(["a", "b", "c"], ["a", "c"])
    assert (replaces, changed, removed) == ([0, 2], [], [1])


def test_our_version_is_stored_next_to_the_untouched_original(db):
    before = _recipe_row(db)
    _save(db)
    assert _recipe_row(db) == before
    (row,) = _rows(db)
    assert (row["recipe_id"], row["base"], row["concerns"]) == ("gratin", "own:home", "")
    lines = json.loads(row["ingredients_json"])
    assert [line["replaces"] for line in lines] == [0, 1, 2, -1]
    changes = json.loads(row["changes_json"])
    assert [(c["kind"], c["where"]) for c in changes] == [("ingredient", 1), ("new_ingredient", 3)]
    assert {c["reason"] for c in changes} == {"own"}
    # Same title and servings as the original: NULL, the base's are shown.
    assert (row["title"], row["servings"]) == (None, None)
    assert json.loads(row["nutrition_json"]) == {"kcal": 321}
    assert row["techniques_json"] is not None


def test_title_servings_times_and_removed_steps_are_kept_and_listed(db):
    _save(db, title="Unser Gratin", servings=2, cook_time_minutes=50, instructions=[STEPS[1]])
    (row,) = _rows(db)
    assert (row["title"], row["servings"], row["cook_time_minutes"]) == ("Unser Gratin", 2, 50)
    kinds = [(c["kind"], c["where"]) for c in json.loads(row["changes_json"])]
    assert ("removed_step", 0) in kinds
    assert ("time", -1) in kinds


def test_saving_again_replaces_ours_and_drops_adapted_texts_on_top(db):
    _save(db)
    conn = sqlite3.connect(db)
    conn.execute(
        "INSERT INTO recipe_variants (recipe_id, base, concerns, ingredients_json,"
        " instructions_json, flags_json, changes_json, verdict, source_hash, written_at)"
        " VALUES ('gratin', 'own:home', '1=Hafermilch', '[]', '[]', '[]', '[]', 0, 'x', ?)",
        (NOW,),
    )
    conn.commit()
    conn.close()
    _save(db, title="Neu")
    (row,) = _rows(db)
    assert (row["concerns"], row["title"]) == ("", "Neu")


def test_each_household_keeps_its_own_version(db):
    _save(db)
    _save(db, household="h2", title="Gratin von h2")
    rows = _rows(db)
    assert [(r["base"], r["title"]) for r in rows] == [
        ("own:h2", "Gratin von h2"),
        ("own:home", None),
    ]


def test_a_household_without_the_recipe_cannot_write_one(db):
    with pytest.raises(UnknownRecipeError):
        _save(db, household="other")
    with pytest.raises(UnknownRecipeError):
        _save(db, id="nope")


def test_a_changed_original_keeps_our_version_and_drops_adapted_originals(db):
    _save(db)
    conn = sqlite3.connect(db)
    conn.execute(
        "INSERT INTO recipe_variants (recipe_id, base, concerns, ingredients_json,"
        " instructions_json, flags_json, changes_json, verdict, source_hash, written_at)"
        " VALUES ('gratin', 'original', '1=Hafersahne', '[]', '[]', '[]', '[]', 0, 'old', ?)",
        (NOW,),
    )
    upsert_recipe(conn, _recipe(title="Gratin (neu)"), NOW)
    conn.commit()
    assert stale_variants(conn) == []
    conn.close()
    assert [r["base"] for r in _rows(db)] == ["own:home"]


def test_rerating_rates_our_version_from_its_own_lines_and_keeps_its_title(db):
    _save(db, title="Unser Gratin", servings=2)
    seen: list[dict[str, Any]] = []

    def many(recipes: list[dict[str, Any]]) -> list[dict[str, Any]]:
        seen.extend(recipes)
        return [{**_score(r), "verdict": 2} for r in recipes]

    conn = sqlite3.connect(db)
    assert refresh_variants(conn, "new-stamp", many) == (0, 1)
    conn.commit()
    conn.close()
    assert seen[0]["title"] == "Unser Gratin"
    assert [i["raw"] for i in seen[0]["ingredients"]][3] == "Muskat"
    (row,) = _rows(db)
    assert (row["verdict"], row["title"], row["servings"]) == (2, "Unser Gratin", 2)


def test_delete_removes_ours_and_what_stands_on_it_only(db):
    _save(db)
    _save(db, household="h2")
    assert own_version.delete(db, "gratin", "home") == 1
    assert [r["base"] for r in _rows(db)] == ["own:h2"]


def test_cli_saves_and_deletes(db, tmp_path, monkeypatch):
    monkeypatch.setattr(own_version, "score_recipe", _score)
    draft = tmp_path / "draft.json"
    draft.write_text(json.dumps(_draft()), encoding="utf-8")
    assert own_version.main(["save", str(draft), "--db", db]) == 0
    assert len(_rows(db)) == 1
    assert own_version.main(["delete", "gratin", "--db", db]) == 0
    assert _rows(db) == []
    draft.write_text(json.dumps(_draft(ingredients=[])), encoding="utf-8")
    assert own_version.main(["save", str(draft), "--db", db]) == 1


def test_a_draft_of_kind_own_goes_to_our_version_and_keeps_the_recipe_row(db, tmp_path, monkeypatch):
    from daolicious_ingest import import_draft

    monkeypatch.setattr(own_version, "score_recipe", _score)
    before = _recipe_row(db)
    folder = tmp_path / "d1"
    folder.mkdir()
    draft = folder / "draft.json"
    draft.write_text(json.dumps(_draft(source_kind="own")), encoding="utf-8")
    assert import_draft.main([str(draft), "--db", db, "--household", "h2"]) == 0
    assert [r["base"] for r in _rows(db)] == ["own:h2"]
    assert _recipe_row(db) == before


def test_saving_the_original_text_unchanged_keeps_no_own_version(db):
    _save(db)
    assert len(_rows(db)) == 1
    _save(db, ingredients=list(LINES))
    assert _rows(db) == []
