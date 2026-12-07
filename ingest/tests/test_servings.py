"""Tests for the number of portions (servings.py) and its way into the DB."""

from __future__ import annotations

import sqlite3
from pathlib import Path
from typing import Any

import pytest

from daolicious_ingest.servings import (
    backfill,
    missing_ids,
    parse_servings,
    servings_from_scraper,
)
from daolicious_ingest.write_db import create_schema, upsert_recipe

NOW = "2026-12-07T10:00:00+00:00"


@pytest.mark.parametrize(
    ("value", "expected"),
    [
        ("4 Portionen", 4),
        ("Für 4 Personen", 4),
        ("4 servings", 4),
        ("4-6 Portionen", 4),
        ("4 Portionen à 250 g", 4),
        (2, 2),
        (2.0, 2),
        (["4", "4 Portionen"], 4),
        ("12 Stück", None),
        ("1 Blech", None),
        (["12", "12 Stück"], None),
        ("500 g", None),
        ("100", None),
        (0, None),
        ("", None),
        (None, None),
        (True, None),
        ("viele", None),
        ("1 Backblech", None),
        ("Für eine Springform (26 cm)", None),
        ("1 Kastenform", None),
        ("Ergibt 4 Portionen (Form 26 cm)", 4),
        ("serves 4", 4),
        ("Portionen: 3", 3),
    ],
)
def test_parse_servings(value: Any, expected: int | None) -> None:
    assert parse_servings(value) == expected


class _Schema:
    def __init__(self, data: dict[str, Any]) -> None:
        self.data = data


class _Scraper:
    def __init__(self, raw: Any = None, normalised: str | None = None) -> None:
        self.schema = _Schema({"recipeYield": raw} if raw is not None else {})
        self._normalised = normalised

    def yields(self) -> str:
        if self._normalised is None:
            raise ValueError("no yield")
        return self._normalised


def test_scraper_prefers_the_raw_yield() -> None:
    # recipe-scrapers turns "12 Stück" into "12 servings"; the raw value knows better.
    assert servings_from_scraper(_Scraper("12 Stück", "12 servings")) is None
    assert servings_from_scraper(_Scraper("3 Portionen", "3 servings")) == 3


def test_scraper_falls_back_to_yields_and_tolerates_errors() -> None:
    assert servings_from_scraper(_Scraper(None, "2 servings")) == 2
    assert servings_from_scraper(_Scraper(None, None)) is None
    assert servings_from_scraper(object()) is None


def _store(conn: sqlite3.Connection, recipe_id: str, **extra: Any) -> None:
    upsert_recipe(
        conn,
        {
            "id": recipe_id,
            "title": "Gratin",
            "source_url": f"https://example.org/{recipe_id}",
            "verdict": 0,
            "has_unfixable_core": False,
            "ingredients": [{"raw": "800 g Kartoffeln", "canonical_name": "kartoffel"}],
            "flags": [],
            "origin": "web",
            **extra,
        },
        NOW,
    )


def test_servings_are_stored_and_older_tables_get_the_column(tmp_path: Path) -> None:
    conn = sqlite3.connect(str(tmp_path / "r.db"))
    conn.execute(
        "CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL,"
        " verdict INTEGER NOT NULL, has_unfixable_core INTEGER NOT NULL,"
        " ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL, ingested_at TEXT NOT NULL)"
    )
    create_schema(conn)
    _store(conn, "a", servings=4)
    _store(conn, "b")
    rows = dict(conn.execute("SELECT id, servings FROM recipes").fetchall())
    assert rows == {"a": 4, "b": None}


def test_backfill_reads_each_older_row_once(tmp_path: Path) -> None:
    conn = sqlite3.connect(str(tmp_path / "r.db"))
    create_schema(conn)
    _store(conn, "known", servings=2)
    _store(conn, "found")
    _store(conn, "pieces")
    _store(conn, "broken")
    _store(conn, "photo", origin="photo")
    _store(conn, "deleted")
    pages = {
        "https://example.org/found": {"servings": "4 Portionen"},
        "https://example.org/pieces": {"servings": "12 Stück"},
    }
    fetched: list[str] = []

    def scrape(url: str) -> dict[str, Any]:
        fetched.append(url)
        if url not in pages:
            raise LookupError("no recipe on the page")
        return pages[url]

    pauses: list[int] = []
    found = backfill(
        conn, scrape, skip=lambda rid: rid == "deleted", pause=lambda: pauses.append(1)
    )

    assert found == 1
    rows = dict(conn.execute("SELECT id, servings FROM recipes").fetchall())
    assert rows["found"] == 4
    assert rows["known"] == 2
    assert rows["pieces"] is None
    assert "https://example.org/deleted" not in fetched
    assert "https://example.org/photo" not in fetched
    assert len(pauses) == len(fetched) - 1 or len(pauses) == len(fetched)
    # Every tried row is marked: the next run fetches nothing.
    assert missing_ids(conn) == []
    fetched.clear()
    assert backfill(conn, scrape) == 0
    assert fetched == []


def test_backfill_respects_the_limit(tmp_path: Path) -> None:
    conn = sqlite3.connect(str(tmp_path / "r.db"))
    create_schema(conn)
    for i in range(3):
        _store(conn, f"r{i}")
    assert backfill(conn, lambda url: {"servings": 2}, limit=2) == 2
    assert len(missing_ids(conn)) == 1


class _HttpError(Exception):
    def __init__(self, code: int) -> None:
        super().__init__(code)
        self.code = code


def test_backfill_retries_after_network_trouble_but_not_after_a_gone_page(tmp_path: Path) -> None:
    conn = sqlite3.connect(str(tmp_path / "r.db"))
    create_schema(conn)
    for rid in ("offline", "busy", "gone"):
        _store(conn, rid)
    errors: dict[str, Exception] = {
        "https://example.org/offline": OSError("name resolution failed"),
        "https://example.org/busy": _HttpError(503),
        "https://example.org/gone": _HttpError(404),
    }

    def scrape(url: str) -> dict[str, Any]:
        raise errors[url]

    assert backfill(conn, scrape) == 0
    assert sorted(rid for rid, _ in missing_ids(conn)) == ["busy", "offline"]


def test_backfill_stops_when_its_time_is_up(tmp_path: Path) -> None:
    conn = sqlite3.connect(str(tmp_path / "r.db"))
    create_schema(conn)
    for i in range(3):
        _store(conn, f"r{i}")
    ticks = iter([0.0, 0.0, 10.0, 50.0, 50.0])

    found = backfill(
        conn, lambda url: {"servings": 2}, budget_seconds=45, clock=lambda: next(ticks)
    )

    assert found == 2
    assert len(missing_ids(conn)) == 1
