"""Tests for homemade links and the per-household flag overlay (homemade.py, ADR 0073)."""

from __future__ import annotations

import json
import sqlite3
from typing import Any

import pytest

from daolicious_ingest import homemade, rerate
from daolicious_ingest.homemade import UnknownRecipeError
from daolicious_ingest.write_db import add_membership, connect, create_schema, upsert_recipe

NOW = "2026-12-20T10:00:00+00:00"


class FakeScorer:
    """Stands in for the C# merge: linked lines go, carried flags come with ``via``."""

    def __init__(self) -> None:
        self.inputs: list[dict[str, Any]] = []

    def __call__(self, recipes: list[dict[str, Any]]) -> list[dict[str, Any]]:
        self.inputs.extend(recipes)
        out = []
        for recipe in recipes:
            linked = {h["canonical_name"].casefold() for h in recipe["homemade"]}
            flags = [
                {"canonical_name": line["canonical_name"]}
                for line in recipe["ingredients"]
                if line["canonical_name"].casefold() in {"gemüsebouillon", "tomate"}
                and line["canonical_name"].casefold() not in linked
            ]
            for h in recipe["homemade"]:
                flags += [{**f, "via": h["recipe_id"]} for f in h["flags"]]
            out.append({"flags": flags, "flags_version": 9, "verdict": 1 if flags else 0})
        return out


def _line(name: str) -> dict[str, Any]:
    return {"raw": name, "canonical_name": name, "amount": None, "unit": None, "role": "supporting"}


def _recipe(rid: str, *names: str, flags: list[dict[str, Any]] | None = None) -> dict[str, Any]:
    return {
        "id": rid,
        "title": rid,
        "source_url": f"https://example.org/{rid}",
        "verdict": 1 if flags else 0,
        "has_unfixable_core": False,
        "ingredients": [_line(n) for n in names],
        "flags": flags or [],
        "instructions": ["Kochen."],
        "servings": 4,
    }


@pytest.fixture
def db(tmp_path):
    path = str(tmp_path / "recipes.db")
    conn = sqlite3.connect(path)
    create_schema(conn)
    for recipe in (
        _recipe("soup", "Gemüsebouillon", "Karotte", flags=[{"canonical_name": "Gemüsebouillon"}]),
        _recipe("stock", "Karotte", "Lauch"),
        _recipe("red-stock", "Tomate", "Lauch", flags=[{"canonical_name": "Tomate"}]),
        _recipe("salad", "Karotte"),
    ):
        upsert_recipe(conn, recipe, NOW)
        add_membership(conn, recipe["id"], "home", NOW)
    upsert_recipe(conn, _recipe("theirs", "Karotte"), NOW)
    add_membership(conn, "theirs", "h2", NOW)
    conn.commit()
    conn.close()
    return path


def _overlay(db: str, household: str = "home") -> dict[str, tuple[list[Any], int]]:
    conn = connect(db)
    try:
        rows = conn.execute(
            "SELECT recipe_id, flags_json, verdict FROM recipe_homemade_flags"
            " WHERE household_id = ?",
            (household,),
        ).fetchall()
    finally:
        conn.close()
    return {r: (json.loads(f), v) for r, f, v in rows}


def test_link_rates_only_recipes_that_use_the_ingredient(db):
    scorer = FakeScorer()

    rated = homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=scorer)

    assert rated == 1
    assert _overlay(db) == {"soup": ([], 0)}
    assert scorer.inputs[0]["homemade"] == [
        {"canonical_name": "Gemüsebouillon", "recipe_id": "stock", "flags": [], "servings": 4}
    ]


def test_problem_inside_the_homemade_recipe_is_carried(db):
    homemade.link(db, "home", "gemüsebouillon", "red-stock", linked_at=NOW, score_many=FakeScorer())

    flags, verdict = _overlay(db)["soup"]
    assert flags == [{"canonical_name": "Tomate", "via": "red-stock"}]
    assert verdict == 1


def test_another_household_sees_no_overlay(db):
    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())

    assert _overlay(db, "h2") == {}


def test_recipe_of_another_household_cannot_be_linked(db):
    with pytest.raises(UnknownRecipeError):
        homemade.link(
            db, "home", "Gemüsebouillon", "theirs", linked_at=NOW, score_many=FakeScorer()
        )


def test_unlink_removes_the_overlay(db):
    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())

    homemade.unlink(db, "home", "GEMÜSEBOUILLON".lower(), score_many=FakeScorer())

    assert _overlay(db) == {}


def test_linking_again_replaces_the_link(db):
    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())
    homemade.link(db, "home", "Gemüsebouillon", "red-stock", linked_at=NOW, score_many=FakeScorer())

    conn = connect(db)
    try:
        assert conn.execute("SELECT recipe_id FROM homemade_links").fetchall() == [("red-stock",)]
    finally:
        conn.close()
    assert _overlay(db)["soup"][0][0]["via"] == "red-stock"


def test_unchanged_stamp_is_not_rated_again(db):
    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())
    scorer = FakeScorer()

    conn = connect(db)
    try:
        assert homemade.rebuild_all(conn, db, scorer) == 0
    finally:
        conn.close()
    assert scorer.inputs == []


def test_rerating_the_homemade_recipe_rebuilds_the_overlay(db):
    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())
    conn = connect(db)
    try:
        conn.execute(
            "UPDATE recipes SET flags_json = ? WHERE id = 'stock'",
            (json.dumps([{"canonical_name": "Lauch"}]),),
        )
        assert homemade.rebuild_all(conn, db, FakeScorer()) == 1
        conn.commit()
    finally:
        conn.close()

    assert _overlay(db)["soup"][0] == [{"canonical_name": "Lauch", "via": "stock"}]


def test_homemade_recipe_in_the_trash_counts_as_bought(db, tmp_path):
    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())
    (tmp_path / "recipe-extras.json").write_text(
        json.dumps([{"recipeId": "stock", "deletedAt": NOW}]), encoding="utf-8"
    )

    conn = connect(db)
    try:
        homemade.rebuild_all(conn, db, FakeScorer())
        conn.commit()
    finally:
        conn.close()

    assert _overlay(db) == {}


def test_self_link_and_cycles_are_dropped(db):
    conn = connect(db)
    try:
        upsert_recipe(conn, _recipe("pesto", "Basilikum", "Öl"), NOW)
        upsert_recipe(conn, _recipe("oil", "Pesto"), NOW)
        add_membership(conn, "pesto", "home", NOW)
        add_membership(conn, "oil", "home", NOW)
        conn.commit()
    finally:
        conn.close()
    scorer = FakeScorer()

    homemade.link(db, "home", "Öl", "oil", linked_at=NOW, score_many=scorer)
    homemade.link(db, "home", "Pesto", "pesto", linked_at=NOW, score_many=scorer)

    # pesto uses oil and oil uses pesto: neither recipe rates through the other.
    assert "pesto" not in _overlay(db)
    assert "oil" not in _overlay(db)


def test_nested_link_carries_the_inner_overlay(db):
    conn = connect(db)
    try:
        upsert_recipe(conn, _recipe("risotto", "Gemüsebouillon", "Reis"), NOW)
        add_membership(conn, "risotto", "home", NOW)
        upsert_recipe(conn, _recipe("my-stock", "Tomate", "Lauch"), NOW)
        add_membership(conn, "my-stock", "home", NOW)
        conn.commit()
    finally:
        conn.close()

    homemade.link(db, "home", "Tomate", "salad", linked_at=NOW, score_many=FakeScorer())
    homemade.link(db, "home", "Gemüsebouillon", "my-stock", linked_at=NOW, score_many=FakeScorer())

    assert _overlay(db)["my-stock"][0] == []
    assert _overlay(db)["risotto"][0] == []


def test_rerate_refreshes_overlays(db, monkeypatch):
    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())
    conn = connect(db)
    conn.execute("UPDATE recipes SET rules_stamp = 's'")
    conn.commit()
    conn.close()
    calls: list[str] = []
    monkeypatch.setattr(homemade, "rebuild_all", lambda conn, path, score: calls.append(path) or 0)

    rerate.rerate_stale(
        db, now_fn=lambda: NOW, stamp="s", score_many=lambda rs: [], translator=None
    )

    assert calls == [db]


def test_host_line_added_under_the_same_rules_rebuilds_the_overlay(db):
    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())
    conn = connect(db)
    try:
        conn.execute(
            "UPDATE recipes SET ingredients_json = ? WHERE id = 'soup'",
            (json.dumps([_line("Gemüsebouillon"), _line("Karotte"), _line("Tomate")]),),
        )
        assert homemade.rebuild_all(conn, db, FakeScorer()) == 1
        conn.commit()
    finally:
        conn.close()

    assert _overlay(db)["soup"][0] == [{"canonical_name": "Tomate"}]


class FailingOn(FakeScorer):
    """Fails every batch that holds *bad*, as the C# scorer does on a broken recipe."""

    def __init__(self, bad: str) -> None:
        super().__init__()
        self.bad = bad

    def __call__(self, recipes: list[dict[str, Any]]) -> list[dict[str, Any]]:
        if any(r["id"] == self.bad for r in recipes):
            raise RuntimeError("scorer failed")
        return super().__call__(recipes)


def test_a_failing_host_keeps_the_other_overlays(db):
    conn = connect(db)
    try:
        upsert_recipe(conn, _recipe("stew", "Gemüsebouillon"), NOW)
        add_membership(conn, "stew", "home", NOW)
        conn.commit()
    finally:
        conn.close()

    rated = homemade.link(
        db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FailingOn("stew")
    )

    assert rated == 1
    assert set(_overlay(db)) == {"soup"}


def test_links_match_case_beyond_ascii(db):
    conn = connect(db)
    try:
        upsert_recipe(conn, _recipe("dressing", "Öl"), NOW)
        add_membership(conn, "dressing", "home", NOW)
        conn.commit()
    finally:
        conn.close()
    homemade.link(db, "home", "Öl", "stock", linked_at=NOW, score_many=FakeScorer())
    homemade.link(db, "home", "öl", "red-stock", linked_at=NOW, score_many=FakeScorer())

    conn = connect(db)
    try:
        assert conn.execute("SELECT recipe_id FROM homemade_links").fetchall() == [("red-stock",)]
    finally:
        conn.close()

    homemade.unlink(db, "home", "ÖL", score_many=FakeScorer())

    assert _overlay(db) == {}
