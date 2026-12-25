"""Tests for reading the portal's categories of older web recipes (categories_backfill.py)."""

from __future__ import annotations

import json
import sqlite3
from pathlib import Path
from typing import Any

import pytest

from daolicious_ingest import rerate as rerate_module
from daolicious_ingest.categories_backfill import backfill, missing_ids
from daolicious_ingest.write_db import create_schema, upsert_recipe

NOW = "2026-12-12T10:00:00+00:00"


def _store(conn: sqlite3.Connection, recipe_id: str, **extra: Any) -> None:
    upsert_recipe(
        conn,
        {
            "id": recipe_id,
            "title": "Curry mit Reis",
            "source_url": f"https://example.org/{recipe_id}",
            "verdict": 0,
            "has_unfixable_core": False,
            "ingredients": [{"raw": "300 g Brustfilet", "canonical_name": "brustfilet"}],
            "flags": [],
            "origin": "web",
            "servings": 4,
            "rules_stamp": "current",
            **extra,
        },
        NOW,
    )
    conn.commit()


def _rows(conn: sqlite3.Connection) -> dict[str, tuple[str | None, str | None]]:
    rows = conn.execute("SELECT id, source_categories_json, rules_stamp FROM recipes").fetchall()
    return {r[0]: (r[1], r[2]) for r in rows}


def test_backfill_stores_categories_and_marks_the_row_for_re_rating(tmp_path: Path) -> None:
    conn = sqlite3.connect(str(tmp_path / "r.db"))
    create_schema(conn)
    _store(conn, "known", source_categories=["Vegetarisch"])
    _store(conn, "found")
    _store(conn, "none")
    _store(conn, "broken")
    _store(conn, "photo", origin="photo")
    _store(conn, "deleted")
    pages = {
        "https://example.org/found": {"source_categories": ["Hauptspeise", " Geflügel ", ""]},
        "https://example.org/none": {"source_categories": [], "servings": 4},
    }
    fetched: list[str] = []

    def scrape(url: str) -> dict[str, Any]:
        fetched.append(url)
        if url not in pages:
            raise LookupError("no recipe on the page")
        return pages[url]

    found = backfill(conn, scrape, skip=lambda rid: rid == "deleted", pause=lambda: None)

    assert found == 1
    rows = _rows(conn)
    assert json.loads(rows["found"][0] or "null") == ["Hauptspeise", "Geflügel"]
    assert rows["found"][1] is None  # the next start re-rates it with the categories
    # A page without categories, a broken page and a deleted row stay as they were.
    assert rows["none"] == (None, "current")
    assert rows["broken"] == (None, "current")
    assert rows["known"] == ('["Vegetarisch"]', "current")
    assert "https://example.org/deleted" not in fetched
    assert "https://example.org/photo" not in fetched
    assert "https://example.org/known" not in fetched
    # Every tried row is marked: the next run fetches nothing.
    assert missing_ids(conn) == []
    fetched.clear()
    assert backfill(conn, scrape) == 0
    assert fetched == []


def test_backfill_leaves_rows_for_later_after_network_trouble(tmp_path: Path) -> None:
    conn = sqlite3.connect(str(tmp_path / "r.db"))
    create_schema(conn)
    _store(conn, "offline")
    _store(conn, "gone")

    def scrape(url: str) -> dict[str, Any]:
        if url.endswith("offline"):
            raise OSError("name resolution failed")
        raise LookupError("404")

    assert backfill(conn, scrape) == 0
    assert [rid for rid, _ in missing_ids(conn)] == ["offline"]


def _old_row(db: str, recipe_id: str) -> None:
    """A web row imported before schema 16: no categories, rated with the current rules."""
    conn = sqlite3.connect(db)
    create_schema(conn)
    _store(conn, recipe_id)
    conn.commit()
    conn.close()


class _Scorer:
    def __init__(self) -> None:
        self.inputs: list[dict[str, Any]] = []

    def __call__(self, recipes: list[dict[str, Any]]) -> list[dict[str, Any]]:
        self.inputs.extend(recipes)
        return [{**r, "verdict": 0, "has_unfixable_core": False, "flags": []} for r in recipes]


def test_a_quiet_start_reads_categories_and_the_next_start_re_rates_with_them(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    db = str(tmp_path / "recipes.db")
    _old_row(db, "old")
    scorer = _Scorer()
    monkeypatch.setattr(rerate_module, "current_stamp", lambda: "current")
    monkeypatch.setattr(rerate_module, "score_recipes", scorer)
    monkeypatch.setattr(rerate_module, "sync_journey", lambda db_path, *, now: 0)
    monkeypatch.setattr(rerate_module, "default_role_classifier", lambda db_path: None)
    monkeypatch.setattr(
        rerate_module, "scrape_any", lambda url: {"source_categories": ["Geflügel"]}
    )
    monkeypatch.setattr(rerate_module.time, "sleep", lambda seconds: None)
    monkeypatch.setenv("DAOLICIOUS_TRANSLATE", "off")

    rerate_module.main(["--db", db])
    assert "Categories: 1 recipes got their portal categories." in capsys.readouterr().out
    assert scorer.inputs == []

    rerate_module.main(["--db", db])
    assert "Summary: 1 refreshed, 0 skipped, 0 failed." in capsys.readouterr().out
    assert [r["source_categories"] for r in scorer.inputs] == [["Geflügel"]]


def test_portions_and_categories_share_one_time_budget(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    db = str(tmp_path / "recipes.db")
    _old_row(db, "old")
    conn = sqlite3.connect(db)
    conn.execute("UPDATE recipes SET servings = NULL")
    conn.commit()
    conn.close()
    now = [0.0]

    def slow_page(url: str) -> dict[str, Any]:
        now[0] += 60.0  # one page takes longer than the whole budget
        return {"servings": "4 Portionen", "source_categories": ["Geflügel"]}

    monkeypatch.setattr(rerate_module, "scrape_any", slow_page)

    rerate_module._backfill_from_pages(db, clock=lambda: now[0])

    conn = sqlite3.connect(db)
    row = conn.execute("SELECT servings, source_categories_json FROM recipes").fetchone()
    conn.close()
    assert row == (4, None)  # portions first; the categories wait for the next quiet start
