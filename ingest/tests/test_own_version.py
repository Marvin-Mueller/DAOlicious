"""Tests for a household's own version of a recipe (own_version.py)."""

from __future__ import annotations

import json
import sqlite3
from typing import Any

import pytest

from daolicious_ingest import import_draft, own_version
from daolicious_ingest.llm_variant import Change, WrittenVariant
from daolicious_ingest.own_version import UnknownRecipeError, diff_lines
from daolicious_ingest.variant_refresh import (
    refresh_variants,
    stale_variants,
)
from daolicious_ingest.write_db import add_membership, create_schema, upsert_recipe
from daolicious_ingest.write_variant import (
    write_variant,
)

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


def test_a_draft_of_kind_own_goes_to_our_version_and_keeps_the_row(db, tmp_path, monkeypatch):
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


# ─── Written variants on top of our version (stage 4) ────────────────────────


class _OwnWriter:
    """Swaps the named line for its substitute and keeps the rest of the text."""

    def __init__(self) -> None:
        self.sources: list[Any] = []

    def write(self, source: Any) -> Any:
        self.sources.append(source)
        swapped = {s.line: s.substitute for s in source.swaps}
        lines = tuple(
            (f"200 ml {swapped[i]}" if i in swapped else line, i)
            for i, line in enumerate(source.recipe.ingredient_lines)
        )
        changes = tuple(Change("ingredient", i, "Passt so.") for i in swapped)
        return WrittenVariant(lines, source.recipe.instructions, source.times, changes)


def _write_on(db: str, picks: dict[int, str], base: str = "own:home") -> tuple[str, _OwnWriter]:
    writer = _OwnWriter()
    result = write_variant(db, "gratin", picks, writer=writer, score_fn=_score, base=base)
    return result, writer


def test_a_variant_on_our_version_adapts_our_lines_and_keeps_its_base(db):
    _save(db, title="Unser Gratin", ingredients=[*LINES, "Muskat"])
    result, writer = _write_on(db, {3: "Zimt"})
    assert result == "written"
    source = writer.sources[0]
    assert source.recipe.title == "Unser Gratin"
    assert source.recipe.ingredient_lines[3] == "Muskat"
    assert source.swaps[0].line == 3
    rows = {(r["base"], r["concerns"]): r for r in _rows(db)}
    ours, adapted = rows[("own:home", "")], rows[("own:home", "3=Zimt")]
    assert adapted["source_hash"] == source.recipe.source_hash()
    assert adapted["source_hash"] != ours["source_hash"]
    assert [i["raw"] for i in json.loads(adapted["ingredients_json"])][3] == "200 ml Zimt"
    assert adapted["nutrition_json"] is None


def test_a_variant_on_our_version_needs_our_version_and_a_known_base(db):
    assert _write_on(db, {1: "Hafersahne"})[0] == "missing"
    _save(db)
    assert _write_on(db, {1: "Hafersahne"}, base="own:h2")[0] == "missing"
    with pytest.raises(ValueError, match="base"):
        _write_on(db, {1: "Hafersahne"}, base="own:../x")
    assert [r["base"] for r in _rows(db)] == ["own:home"]


def test_a_variant_on_our_version_survives_a_changed_original_and_rerates_on_our_lines(db):
    _save(db, ingredients=[*LINES, "Muskat"])
    assert _write_on(db, {3: "Zimt"})[0] == "written"
    conn = sqlite3.connect(db)
    upsert_recipe(
        conn, _recipe(title="Gratin (neu)", ingredients=[{"raw": "1 kg Kartoffeln"}]), NOW
    )
    conn.commit()
    seen: list[dict[str, Any]] = []

    def many(recipes: list[dict[str, Any]]) -> list[dict[str, Any]]:
        seen.extend(recipes)
        return [_score(r) for r in recipes]

    assert refresh_variants(conn, "new-stamp", many) == (0, 2)
    conn.commit()
    conn.close()
    assert len(_rows(db)) == 2
    adapted = next(r for r in seen if [i["raw"] for i in r["ingredients"]][3] == "200 ml Zimt")
    assert adapted["ingredients"][0]["raw"] == "500 g Kartoffeln"


def test_a_variant_on_our_version_keeps_our_cleared_time_and_the_original_title(db):
    _save(db, cook_time_minutes=None)
    _, writer = _write_on(db, {1: "Hafersahne"})
    source = writer.sources[0]
    assert source.times[1] is None  # cook time cleared in our version, not the original's 40
    assert source.recipe.title == "Kartoffelgratin"


class _DeletingWriter(_OwnWriter):
    """Deletes our version while the text is being written, like a tap on "delete" meanwhile."""

    def __init__(self, db: str) -> None:
        super().__init__()
        self.db = db

    def write(self, source: Any) -> Any:
        conn = sqlite3.connect(self.db)
        conn.execute("DELETE FROM recipe_variants WHERE base = 'own:home'")
        conn.commit()
        conn.close()
        return super().write(source)


def test_a_variant_whose_own_version_was_deleted_meanwhile_is_not_stored(db):
    _save(db)
    writer = _DeletingWriter(db)
    result = write_variant(
        db, "gratin", {1: "Zimt"}, writer=writer, score_fn=_score, base="own:home"
    )
    assert result == "missing"
    assert _rows(db) == []
