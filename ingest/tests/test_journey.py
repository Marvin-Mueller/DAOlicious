"""Tests for the culinary journey's recipes (journey.py, docs/features/journey.md)."""

from __future__ import annotations

import copy
import json
import sqlite3
from pathlib import Path
from typing import Any

import pytest

from daolicious_ingest import journey, rerate
from daolicious_ingest.write_db import add_membership, connect, create_schema

NOW = "2026-12-24T10:00:00+00:00"
MAP = Path(__file__).resolve().parents[2] / "src" / "DAOlicious.Web" / "Journey" / "world-map.json"


def _score(recipes: list[dict[str, Any]]) -> list[dict[str, Any]]:
    return [
        {**r, "verdict": 0, "has_unfixable_core": False, "flags": [], "flags_version": 11}
        for r in recipes
    ]


@pytest.fixture
def conn(tmp_path: Path) -> sqlite3.Connection:
    db = connect(str(tmp_path / "recipes.db"))
    create_schema(db)
    return db


@pytest.fixture
def two() -> dict[str, dict[str, Any]]:
    return copy.deepcopy(dict(list(journey.load().items())[:2]))


def _ids(conn: sqlite3.Connection, household: str = journey.JOURNEY_HOUSEHOLD) -> set[str]:
    return {
        r[0]
        for r in conn.execute(
            "SELECT recipe_id FROM recipe_households WHERE household_id = ?", (household,)
        )
    }


def test_every_recipe_is_complete_and_on_the_map() -> None:
    recipes = journey.load()
    countries = json.loads(MAP.read_text(encoding="utf-8"))["countries"]

    assert {r["country"]: r["region"] for r in recipes.values()} == {
        code: c["region"] for code, c in countries.items()
    }
    for recipe in recipes.values():
        assert recipe["title"], recipe["country"]
        if recipe["country"] == "au":
            assert recipe["servings"] is None  # 20 biscuits are a yield, not portions
        else:
            assert 0 < recipe["servings"] <= 8, recipe["country"]
        assert len(recipe["ingredients"]) >= 3, recipe["country"]
        assert len(recipe["instructions"]) >= 3, recipe["country"]
        parts = ("prep_time_minutes", "cook_time_minutes", "rest_time_minutes")
        assert recipe["total_time_minutes"] == sum(recipe[k] or 0 for k in parts)


def test_sync_stores_once_for_the_reserved_household_only(
    conn: sqlite3.Connection, two: dict[str, dict[str, Any]]
) -> None:
    assert journey.sync(conn, now=NOW, score_many=_score, recipes=two) == 2
    assert journey.sync(conn, now=NOW, score_many=_score, recipes=two) == 0

    create_schema(conn)  # the next start must not hand them to household one
    assert _ids(conn) == set(two)
    assert _ids(conn, "home") == set()
    assert {r[0] for r in conn.execute("SELECT origin FROM recipes")} == {"journey"}


def test_borderline_roles_are_judged_like_an_import(
    conn: sqlite3.Connection, two: dict[str, dict[str, Any]], monkeypatch: pytest.MonkeyPatch
) -> None:
    judge = object()
    made: list[object] = []
    used: list[object] = []
    build = journey.build_recipe_dict

    def make() -> Any:
        made.append(judge)
        return judge

    def spy(url: str, rid: str, raw: dict[str, Any], classifier: Any) -> dict[str, Any]:
        used.append(classifier)
        return build(url, rid, raw)

    monkeypatch.setattr(journey, "build_recipe_dict", spy)
    journey.sync(conn, now=NOW, score_many=_score, recipes=two, make_classifier=make)
    journey.sync(conn, now=NOW, score_many=_score, recipes=two, make_classifier=make)

    assert used == [judge, judge]
    assert made == [judge]  # nothing to write, nobody asked


def test_a_changed_text_is_written_again(
    conn: sqlite3.Connection, two: dict[str, dict[str, Any]]
) -> None:
    journey.sync(conn, now=NOW, score_many=_score, recipes=two)
    rid = next(iter(two))
    two[rid]["instructions"][0] = "Anders."

    assert journey.sync(conn, now=NOW, score_many=_score, recipes=two) == 1
    row = conn.execute("SELECT instructions_json FROM recipes WHERE id = ?", (rid,)).fetchone()
    assert json.loads(row[0])[0] == "Anders."


def test_a_recipe_that_left_stays_only_where_it_was_taken(
    conn: sqlite3.Connection, two: dict[str, dict[str, Any]]
) -> None:
    journey.sync(conn, now=NOW, score_many=_score, recipes=two)
    taken, dropped = two
    add_membership(conn, taken, "home", NOW)

    journey.sync(conn, now=NOW, score_many=_score, recipes={})

    assert _ids(conn) == set()
    assert {r[0] for r in conn.execute("SELECT id FROM recipes")} == {taken}
    assert dropped not in _ids(conn, "home")


def test_a_refused_recipe_is_left_out(
    conn: sqlite3.Connection, two: dict[str, dict[str, Any]]
) -> None:
    def refuse_first(recipes: list[dict[str, Any]]) -> list[dict[str, Any]]:
        if any(r["title"] == next(iter(two.values()))["title"] for r in recipes):
            raise RuntimeError("no")
        return _score(recipes)

    assert journey.sync(conn, now=NOW, score_many=refuse_first, recipes=two) == 1
    assert _ids(conn) == {list(two)[1]}


def test_new_recipes_ask_for_translations_and_a_quiet_start_does_not(tmp_path: Path) -> None:
    path = str(tmp_path / "recipes.db")
    with connect(path) as db:
        create_schema(db)

    def marker() -> int:
        with connect(path) as db:
            return int(
                db.execute(
                    "SELECT COUNT(*) FROM ingest_meta WHERE key = 'translations_stamp'"
                ).fetchone()[0]
            )

    def mark() -> None:
        with connect(path) as db:
            db.execute("INSERT INTO ingest_meta (key, value) VALUES ('translations_stamp', 'x')")

    mark()
    assert rerate.sync_journey(path, now=NOW, score_many=_score) == len(journey.load())
    assert marker() == 0
    mark()
    assert rerate.sync_journey(path, now=NOW, score_many=_score) == 0
    assert marker() == 1


def test_the_db_is_free_while_the_scorer_works(tmp_path: Path) -> None:
    path = str(tmp_path / "recipes.db")
    seen: list[int] = []

    def score(recipes: list[dict[str, Any]]) -> list[dict[str, Any]]:
        other = sqlite3.connect(path, timeout=0)
        try:
            other.execute("CREATE TABLE IF NOT EXISTS taken (id TEXT)")
            other.commit()
            seen.append(int(other.execute("SELECT COUNT(*) FROM recipes").fetchone()[0]))
        finally:
            other.close()
        return _score(recipes)

    # No DB before the first start of a new install: the sync creates it.
    assert rerate.sync_journey(path, now=NOW, score_many=score) == len(journey.load())
    assert seen == [0, journey.BATCH_SIZE, 2 * journey.BATCH_SIZE]


def test_a_broken_file_does_not_stop_the_start(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    path = str(tmp_path / "recipes.db")
    connect(path).close()

    def broken() -> dict[str, dict[str, Any]]:
        raise ValueError("bad json")

    monkeypatch.setattr(journey, "load", broken)
    assert rerate.sync_journey(path, now=NOW, score_many=_score) == 0
