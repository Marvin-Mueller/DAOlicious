"""Tests for homemade links and the per-household flag overlay (homemade.py, ADR 0073)."""

from __future__ import annotations

import json
import sqlite3
from typing import Any

import pytest

from daolicious_ingest import homemade, rerate
from daolicious_ingest.homemade import UnknownRecipeError
from daolicious_ingest.homemade_yield import read_yield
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
            out.append({"flags": flags, "flags_version": 12, "verdict": 1 if flags else 0})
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
        {
            "canonical_name": "Gemüsebouillon",
            "recipe_id": "stock",
            "flags": [],
            "servings": 4,
            "yield_amount": None,
            "yield_unit": None,
        }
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


def test_own_recipe_with_its_own_ingredient_buys_it_there(db):
    """Yoghurt started with yoghurt: the link holds elsewhere, only that line stays bought."""
    bought = {"canonical_name": "Joghurt"}
    conn = connect(db)
    try:
        upsert_recipe(conn, _recipe("yoghurt", "Milch", "Joghurt", flags=[bought]), NOW)
        upsert_recipe(conn, _recipe("tzatziki", "Joghurt", "Gurke", flags=[bought]), NOW)
        upsert_recipe(conn, _recipe("gyros", "Tzatziki", "Brot"), NOW)
        for rid in ("yoghurt", "tzatziki", "gyros"):
            add_membership(conn, rid, "home", NOW)
        conn.commit()
    finally:
        conn.close()

    homemade.link(db, "home", "Joghurt", "yoghurt", linked_at=NOW, score_many=FakeScorer())
    homemade.link(db, "home", "Tzatziki", "tzatziki", linked_at=NOW, score_many=FakeScorer())

    overlay = _overlay(db)
    assert "yoghurt" not in overlay
    assert overlay["tzatziki"][0] == [{**bought, "via": "yoghurt"}]
    assert [f["canonical_name"] for f in overlay["gyros"][0]] == ["Joghurt"]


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


def _keep_own(db: str, rid: str, *names: str, flags: list[dict[str, Any]] | None = None) -> None:
    """Stores the household's own version of *rid* as ``own_version.save`` does."""
    conn = connect(db)
    try:
        conn.execute(
            "INSERT OR REPLACE INTO recipe_variants (recipe_id, base, concerns, ingredients_json,"
            " instructions_json, flags_json, changes_json, verdict, source_hash, written_at)"
            " VALUES (?, 'own:home', '', ?, '[]', ?, '[]', ?, 'h', ?)",
            (rid, json.dumps([_line(n) for n in names]), json.dumps(flags or []), 1, NOW),
        )
        conn.commit()
    finally:
        conn.close()


def _own_flags(db: str, rid: str) -> tuple[list[Any], int]:
    conn = connect(db)
    try:
        flags, verdict = conn.execute(
            "SELECT flags_json, verdict FROM recipe_variants WHERE recipe_id = ?", (rid,)
        ).fetchone()
    finally:
        conn.close()
    return json.loads(flags), verdict


def test_own_version_is_rated_with_the_links_and_back(db):
    bought = [{"canonical_name": "Gemüsebouillon"}]
    _keep_own(db, "soup", "Gemüsebouillon", "Lauch", flags=bought)

    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())
    assert _own_flags(db, "soup") == ([], 0)
    again = FakeScorer()
    assert homemade.refresh(db, "home", again) == 0
    assert again.inputs == []

    homemade.unlink(db, "home", "Gemüsebouillon", score_many=FakeScorer())
    assert _own_flags(db, "soup") == (bought, 1)


def test_the_title_of_an_own_version_names_no_food(db):
    conn = connect(db)
    conn.execute("UPDATE recipes SET title = 'Erdnuss-Suppe' WHERE id = 'soup'")
    conn.commit()
    conn.close()
    _keep_own(db, "soup", "Gemüsebouillon", "Lauch")
    scorer = FakeScorer()

    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=scorer)

    recipe, own = ([m["called"] for m in given["mentions"]] for given in scorer.inputs)
    assert "Erdnuss" in recipe
    assert own == []


def test_own_version_saved_again_is_rated_with_the_links(db):
    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())
    _keep_own(db, "soup", "Gemüsebouillon", flags=[{"canonical_name": "Gemüsebouillon"}])

    assert homemade.refresh(db, "home", FakeScorer()) == 1
    assert _own_flags(db, "soup") == ([], 0)


def test_own_version_of_the_homemade_recipe_is_what_it_carries(db):
    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())
    _keep_own(db, "stock", "Tomate", flags=[{"canonical_name": "Tomate"}])

    homemade.refresh(db, "home", FakeScorer())

    assert _overlay(db)["soup"][0] == [{"canonical_name": "Tomate", "via": "stock"}]


def test_own_version_of_the_homemade_recipe_deleted_carries_the_original_again(db):
    _keep_own(db, "red-stock", "Lauch")
    homemade.link(db, "home", "Gemüsebouillon", "red-stock", linked_at=NOW, score_many=FakeScorer())
    without_tomato = _overlay(db)["soup"][0]
    conn = connect(db)
    try:
        conn.execute("DELETE FROM recipe_variants WHERE recipe_id = 'red-stock'")
        conn.commit()
    finally:
        conn.close()

    assert homemade.refresh(db, "home", FakeScorer()) == 1
    assert without_tomato == []
    assert [flag["via"] for flag in _overlay(db)["soup"][0]] == ["red-stock"]


def test_a_newly_saved_recipe_follows_the_links(db):
    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())
    conn = connect(db)
    try:
        upsert_recipe(conn, _recipe("stew", "Gemüsebouillon"), NOW)
        add_membership(conn, "stew", "home", NOW)
        conn.commit()
    finally:
        conn.close()

    assert homemade.refresh(db, "home", FakeScorer()) == 1
    assert "stew" in _overlay(db)


def test_own_version_left_over_from_a_failed_unlink_is_caught_up_on_start(db):
    bought = [{"canonical_name": "Gemüsebouillon"}]
    _keep_own(db, "soup", "Gemüsebouillon", flags=bought)
    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())
    homemade.unlink(db, "home", "Gemüsebouillon", score_many=FailingOn("soup"))
    assert _own_flags(db, "soup") == ([], 0)
    assert _overlay(db) == {}

    conn = connect(db)
    try:
        assert homemade.rebuild_all(conn, db, FakeScorer()) == 1
    finally:
        conn.close()

    assert _own_flags(db, "soup") == (bought, 1)


def test_refresh_command_rates_for_the_named_household(db, monkeypatch):
    calls: list[tuple[str, str]] = []
    monkeypatch.setattr(
        homemade, "refresh_strictly", lambda path, household: calls.append((path, household)) or 0
    )

    assert homemade.main(["--db", db, "--household", "h2", "refresh"]) == 0

    assert calls == [(db, "h2")]


def test_refresh_without_links_scores_nothing_and_never_raises(db):
    scorer = FakeScorer()
    assert homemade.refresh(db, "home", scorer) == 0
    assert scorer.inputs == []

    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=scorer)
    conn = connect(db)
    conn.execute("UPDATE recipes SET servings = 2 WHERE id = 'soup'")
    conn.commit()
    conn.close()
    assert homemade.refresh(db, "home", FailingOn("soup")) == 0


def test_refresh_command_fails_when_a_recipe_keeps_its_old_rating(db, monkeypatch, capsys):
    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=FakeScorer())
    conn = connect(db)
    conn.execute("UPDATE recipes SET servings = 2 WHERE id = 'soup'")
    upsert_recipe(conn, _recipe("stew", "Gemüsebouillon"), NOW)
    add_membership(conn, "stew", "home", NOW)
    conn.commit()
    conn.close()
    monkeypatch.setattr(homemade, "score_recipes", FailingOn("soup"))

    assert homemade.main(["--db", db, "refresh"]) == 1

    assert "soup" in capsys.readouterr().err
    assert "stew" in _overlay(db)


def test_the_homemade_recipes_yield_reaches_the_scorer(db):
    conn = connect(db)
    conn.execute(
        "UPDATE recipes SET instructions_json = ? WHERE id = 'stock'",
        (json.dumps(["Kochen. Ergibt ca. 1,5 Liter."]),),
    )
    conn.commit()
    conn.close()
    scorer = FakeScorer()

    homemade.link(db, "home", "Gemüsebouillon", "stock", linked_at=NOW, score_many=scorer)

    carried = scorer.inputs[0]["homemade"][0]
    assert (carried["yield_amount"], carried["yield_unit"]) == (1.5, "l")


@pytest.mark.parametrize(
    ("title", "steps", "expected"),
    [
        ("Gemüsebouillon (1,5 Liter)", [], (1.5, "l")),
        ("Pesto", ["Alles mixen, ergibt etwa 250 g."], (250.0, "g")),
        ("Stock", ["Makes about 2 litres."], (2.0, "l")),
        ("Pesto", ["Ergibt 200-250 g."], (200.0, "g")),
        ("Pesto", ["500 g Tomaten hacken."], None),
        ("Pesto", ["Ergibt 200 g.", "Ergibt 1 kg."], None),
        ("Suppe", ["Ergibt 300 ml pro Portion."], None),
        ("Unsere Gemüsebouillon", ["Kochen."], None),
        ("Gemüsebouillon 1,5 Liter", [], (1.5, "l")),
        ("Basilikum-Pesto", ["Ergibt 250 g Pesto."], (250.0, "g")),
        # Every amount below would make the batch too large, and a dose look small.
        ("Pesto", ["Reicht für 500 g Pasta."], None),
        ("Tomatensauce aus 5 kg Tomaten", [], None),
        ("Tomatensauce (aus reifen Tomaten, 5 kg)", [], None),
        ("Marinade für Fleisch (2 kg)", [], None),
        ("Tomatensauce, 5 kg Tomaten", [], None),
        ("Gemüsebouillon (1/2 Liter)", [], None),
        ("Gemüsebouillon (1 1/2 Liter)", [], None),
        ("Gemüsebouillon (1/2-1 Liter)", [], None),
        ("Gemüsebouillon (½ bis 1 Liter)", [], None),
        ("Bouillon", ["Ergibt 1/2 Liter."], None),
        ("Bouillon", ["Ergibt 3 l Kochwasser."], None),
        ("Pesto (250 g pro Glas)", [], None),
        ("Pesto (500 g - 1 kg)", [], None),
        ("Bouillon (500 ml bis 1 Liter)", [], None),
        ("Bouillon (500 ml \u2013 1 l)", [], None),
        ("Bouillon (500 Milliliter bis 1 Liter)", [], None),
        ("Bouillon", ["Ergibt 500 ml Konzentrat. Ergibt 5 Liter."], None),
        ("Bouillon", ["Ergibt 500 ml \u2013 1 l."], None),
        ("Bouillon", ["Ergibt 1.500 ml."], None),
        ("Bouillon", ["Ergibt 0,125 l."], (0.125, "l")),
        ("Tomatensauce aus 5 kg Tomaten", ["Ergibt 2 l."], (2.0, "l")),
    ],
)
def test_yield_is_read_only_where_the_text_says_so(title, steps, expected):
    assert read_yield(title, steps) == expected
