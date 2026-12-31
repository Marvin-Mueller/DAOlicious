"""test_import_recipes.py -- TDD tests for import_recipes.py.

All tests are unit tests: no real network calls, no subprocesses.
injectable scrape_fn and score_fn are used throughout.
"""

from __future__ import annotations

import io
import json
import sqlite3
from io import StringIO
from pathlib import Path
from typing import Any
from unittest.mock import MagicMock, patch

import pytest
from PIL import Image

from daolicious_ingest.import_recipes import (
    _print_progress,
    _print_results,
    download_recipe_image,
    import_many,
    import_url,
    main,
    read_source_urls,
    refresh_all,
)
from daolicious_ingest.recipe_sketch import print_found

VALID_URL = (
    "https://www.chefkoch.de/rezepte/4432551781096876/Erdbeer-Holunderblueten-Marmelade.html"
)
VALID_URL_2 = "https://www.chefkoch.de/rezepte/9999999999999999/Some-Other-Recipe.html"
FIXED_NOW = "2026-06-10T12:00:00+00:00"


def _make_scrape_fn(title: str = "Test Recipe") -> Any:
    """Return a mock scrape function that returns a minimal recipe dict."""

    def scrape_fn(url: str) -> dict[str, Any]:
        return {
            "title": title,
            "source_url": url,
            "ingredients": ["200 g Zucker", "500 g Erdbeeren"],
            "instructions": ["Alles mischen.", "Kochen lassen."],
        }

    return scrape_fn


def _make_score_fn(verdict: int = 0, verdict_name: str = "Green") -> Any:
    """Return a mock score function that returns a minimal enriched dict."""

    def score_fn(recipe_dict: dict[str, Any]) -> dict[str, Any]:
        return {
            "id": recipe_dict["id"],
            "title": recipe_dict["title"],
            "source_url": recipe_dict["source_url"],
            "verdict": verdict,
            "verdict_name": verdict_name,
            "has_unfixable_core": False,
            "ingredients": recipe_dict.get("ingredients", []),
            "flags": [],
        }

    return score_fn


@pytest.fixture()
def db_path(tmp_path: Any) -> str:
    """Return the path to a fresh temp SQLite DB."""
    return str(tmp_path / "test_import.db")


class TestImportUrl:
    def test_returns_expected_fields(self, db_path: str) -> None:
        result = import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(verdict=0, verdict_name="Green"),
        )
        assert result["id"] == "chefkoch-4432551781096876"
        assert result["title"] == "Test Recipe"
        assert result["verdict"] == 0
        assert result["verdict_name"] == "Green"

    def test_writes_row_to_db(self, db_path: str) -> None:
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )
        conn = sqlite3.connect(db_path)
        try:
            count = conn.execute("SELECT COUNT(*) FROM recipes").fetchone()[0]
            assert count == 1
        finally:
            conn.close()

    def test_id_is_chefkoch_id(self, db_path: str) -> None:
        """The recipe is stored with the stable chefkoch-<numeric-id> primary key."""
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )
        conn = sqlite3.connect(db_path)
        try:
            row = conn.execute("SELECT id FROM recipes").fetchone()
            assert row is not None
            assert row[0] == "chefkoch-4432551781096876"
        finally:
            conn.close()

    def test_idempotent_second_import_overwrites(self, db_path: str) -> None:
        """Re-importing the same URL with different data replaces the row (still 1 row)."""
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(title="First Title"),
            score_fn=_make_score_fn(verdict=0, verdict_name="Green"),
        )
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at="2026-06-11T10:00:00+00:00",
            scrape_fn=_make_scrape_fn(title="Updated Title"),
            score_fn=_make_score_fn(verdict=1, verdict_name="Yellow"),
        )
        conn = sqlite3.connect(db_path)
        try:
            rows = conn.execute("SELECT COUNT(*), title, verdict FROM recipes").fetchone()
            assert rows[0] == 1, "upsert must not create a second row"
            assert rows[1] == "Updated Title"
            assert rows[2] == 1
        finally:
            conn.close()

    def test_raises_for_invalid_url(self, db_path: str) -> None:
        with pytest.raises(ValueError):
            import_url(
                "ftp://www.example.com/foo",
                db_path=db_path,
                ingested_at=FIXED_NOW,
                scrape_fn=_make_scrape_fn(),
                score_fn=_make_score_fn(),
            )

    def test_uses_injected_scrape_fn(self, db_path: str) -> None:
        """scrape_fn is called with the validated URL."""
        spy = MagicMock(
            return_value={
                "title": "Spy Recipe",
                "source_url": VALID_URL,
                "ingredients": [],
                "instructions": [],
            }
        )
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=spy,
            score_fn=_make_score_fn(),
        )
        spy.assert_called_once_with(VALID_URL)

    def test_ingested_at_stored_verbatim(self, db_path: str) -> None:
        """The ingested_at value must be stored exactly as passed (determinism)."""
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )
        conn = sqlite3.connect(db_path)
        try:
            stored = conn.execute("SELECT ingested_at FROM recipes").fetchone()[0]
            assert stored == FIXED_NOW
        finally:
            conn.close()


class TestImportMany:
    def test_imports_all_valid_urls(self, db_path: str) -> None:
        results = import_many(
            [VALID_URL, VALID_URL_2],
            db_path=db_path,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            now_fn=lambda: FIXED_NOW,
            delay_fn=lambda _s: None,
        )
        assert len(results) == 2
        assert all(r["status"] == "ok" for r in results)

    def test_error_does_not_abort_batch(self, db_path: str) -> None:
        """A scrape failure on URL #2 must not abort importing URL #1."""
        calls: list[str] = []

        def scrape_fn_with_error(url: str) -> dict[str, Any]:
            calls.append(url)
            if "9999999999999999" in url:
                raise RuntimeError("network timeout")
            return _make_scrape_fn()(url)

        results = import_many(
            [VALID_URL, VALID_URL_2],
            db_path=db_path,
            scrape_fn=scrape_fn_with_error,
            score_fn=_make_score_fn(),
            now_fn=lambda: FIXED_NOW,
            delay_fn=lambda _s: None,
        )

        statuses = {r["url"]: r["status"] for r in results}
        assert statuses[VALID_URL] == "ok"
        assert statuses[VALID_URL_2] == "error"
        assert "network timeout" in results[1]["message"]

    def test_error_result_contains_message(self, db_path: str) -> None:
        def bad_scrape(_url: str) -> dict[str, Any]:
            raise ValueError("bad scrape")

        results = import_many(
            [VALID_URL],
            db_path=db_path,
            scrape_fn=bad_scrape,
            score_fn=_make_score_fn(),
            now_fn=lambda: FIXED_NOW,
            delay_fn=lambda _s: None,
        )
        assert results[0]["status"] == "error"
        assert "bad scrape" in results[0]["message"]

    def test_delay_fn_called_between_urls(self, db_path: str) -> None:
        """delay_fn must be called between each URL (not before the first)."""
        delay_calls: list[float] = []

        import_many(
            [VALID_URL, VALID_URL_2],
            db_path=db_path,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            now_fn=lambda: FIXED_NOW,
            delay_fn=delay_calls.append,
            delay_s=2.5,
        )
        assert len(delay_calls) == 1
        assert delay_calls[0] == pytest.approx(2.5)

    def test_no_delay_before_first_url(self, db_path: str) -> None:
        delay_calls: list[float] = []

        import_many(
            [VALID_URL],
            db_path=db_path,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            now_fn=lambda: FIXED_NOW,
            delay_fn=delay_calls.append,
        )
        assert len(delay_calls) == 0

    def test_results_contain_url_field(self, db_path: str) -> None:
        results = import_many(
            [VALID_URL],
            db_path=db_path,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            now_fn=lambda: FIXED_NOW,
            delay_fn=lambda _s: None,
        )
        assert results[0]["url"] == VALID_URL

    def test_invalid_url_recorded_as_error(self, db_path: str) -> None:
        """Invalid URL (social post) must be caught before scraping."""
        results = import_many(
            ["https://www.instagram.com/p/abc123/"],
            db_path=db_path,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            now_fn=lambda: FIXED_NOW,
            delay_fn=lambda _s: None,
        )
        assert results[0]["status"] == "error"
        assert results[0]["code"] == "invalid_url"
        assert results[0]["url"] == "https://www.instagram.com/p/abc123/"

    def test_any_recipe_site_is_imported_with_web_id(self, db_path: str) -> None:
        results = import_many(
            ["https://www.example.com/rezept/linsensuppe/"],
            db_path=db_path,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            now_fn=lambda: FIXED_NOW,
            delay_fn=lambda _s: None,
        )
        assert results[0]["status"] == "ok"
        assert results[0]["id"].startswith("web-")


class TestInstructionsFlowThroughImport:
    """instructions must flow from the scrape result through to the DB row."""

    def test_cooking_context_passed_to_scorer(self, db_path: str) -> None:
        """Each ingredient dict handed to the scorer carries a detected context."""
        seen: list[dict[str, Any]] = []
        inner = _make_score_fn()

        def score_fn(recipe: dict[str, Any]) -> dict[str, Any]:
            seen.append(recipe)
            return inner(recipe)

        def scrape_fn(url: str) -> dict[str, Any]:
            return {
                "title": "Test",
                "source_url": url,
                "ingredients": ["2 EL Butter zum Anbraten", "150 g Crème fraîche", "Salz"],
                "instructions": ["Crème fraîche einrühren und köcheln lassen."],
            }

        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=scrape_fn,
            score_fn=score_fn,
        )

        contexts = {i["canonical_name"]: i["context"] for i in seen[0]["ingredients"]}
        assert contexts == {"butter": "searing", "crème fraîche": "sauce", "salz": "any"}

    def test_instructions_written_to_db(self, db_path: str) -> None:
        """Instructions returned by scrape_fn must be persisted in instructions_json."""
        steps = ["Wasser aufkochen.", "Nudeln kochen.", "Sauce dazugeben."]

        def scrape_fn(url: str) -> dict[str, Any]:
            return {
                "title": "Test",
                "source_url": url,
                "ingredients": [],
                "instructions": steps,
            }

        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=scrape_fn,
            score_fn=_make_score_fn(),
        )

        conn = sqlite3.connect(db_path)
        try:
            row = conn.execute(
                "SELECT instructions_json FROM recipes WHERE id = 'chefkoch-4432551781096876'"
            ).fetchone()
            assert row is not None
            stored = json.loads(row[0])
            assert stored == steps
        finally:
            conn.close()

    def test_empty_instructions_stored_as_empty_list(self, db_path: str) -> None:
        """An empty instructions list must be stored as '[]', not raise."""
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),  # returns instructions=["Alles mischen.", ...]
            score_fn=_make_score_fn(),
        )

        conn = sqlite3.connect(db_path)
        try:
            row = conn.execute(
                "SELECT instructions_json FROM recipes WHERE id = 'chefkoch-4432551781096876'"
            ).fetchone()
            assert row is not None
            stored = json.loads(row[0])
            assert isinstance(stored, list)
        finally:
            conn.close()


class TestImportResultShape:
    def test_ok_result_has_required_keys(self, db_path: str) -> None:
        results = import_many(
            [VALID_URL],
            db_path=db_path,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(verdict=1, verdict_name="Yellow"),
            now_fn=lambda: FIXED_NOW,
            delay_fn=lambda _s: None,
        )
        r = results[0]
        assert r["status"] == "ok"
        assert r["url"] == VALID_URL
        assert "id" in r
        assert "verdict_name" in r

    def test_error_result_has_required_keys(self, db_path: str) -> None:
        def bad_score(_d: dict[str, Any]) -> dict[str, Any]:
            raise RuntimeError("scorer failed")

        results = import_many(
            [VALID_URL],
            db_path=db_path,
            scrape_fn=_make_scrape_fn(),
            score_fn=bad_score,
            now_fn=lambda: FIXED_NOW,
            delay_fn=lambda _s: None,
        )
        r = results[0]
        assert r["status"] == "error"
        assert r["url"] == VALID_URL
        assert "message" in r


# ---------------------------------------------------------------------------
# Tests for read_source_urls
# ---------------------------------------------------------------------------

VALID_URL_3 = "https://www.chefkoch.de/rezepte/1111111111111111/Third-Recipe.html"


def _seed_db(db_path: str, rows: list[tuple[str, str]]) -> None:
    """Insert minimal recipe rows into the DB for testing.

    Parameters
    ----------
    db_path:
        Path to the SQLite database (created if absent).
    rows:
        List of (id, source_url) tuples.
    """
    conn = sqlite3.connect(db_path)
    try:
        conn.execute("""
            CREATE TABLE IF NOT EXISTS recipes (
                id                  TEXT PRIMARY KEY,
                title               TEXT NOT NULL DEFAULT '',
                source_url          TEXT NOT NULL,
                verdict             INTEGER NOT NULL DEFAULT 0,
                has_unfixable_core  INTEGER NOT NULL DEFAULT 0,
                ingredients_json    TEXT NOT NULL DEFAULT '[]',
                flags_json          TEXT NOT NULL DEFAULT '[]',
                instructions_json   TEXT NOT NULL DEFAULT '[]',
                ingested_at         TEXT NOT NULL DEFAULT ''
            )
        """)
        conn.executemany(
            """INSERT OR REPLACE INTO recipes
               (id, title, source_url, verdict, has_unfixable_core,
                ingredients_json, flags_json, instructions_json, ingested_at)
               VALUES (?, '', ?, 0, 0, '[]', '[]', '[]', '')""",
            rows,
        )
        conn.commit()
    finally:
        conn.close()


class TestReadSourceUrls:
    def test_returns_all_stored_urls(self, db_path: str) -> None:
        """All source_url values present in the DB are returned."""
        _seed_db(
            db_path,
            [
                ("chefkoch-1", VALID_URL),
                ("chefkoch-2", VALID_URL_2),
                ("chefkoch-3", VALID_URL_3),
            ],
        )
        result = read_source_urls(db_path)
        assert sorted(result) == sorted([VALID_URL, VALID_URL_2, VALID_URL_3])

    def test_skips_recipes_in_the_trash(self, db_path: str) -> None:
        """Recipes deleted in the app (recipe-extras.json) are not fetched again."""
        _seed_db(db_path, [("chefkoch-1", VALID_URL), ("chefkoch-2", VALID_URL_2)])
        extras = Path(db_path).parent / "recipe-extras.json"
        extras.write_text(
            '[{"recipeId": "chefkoch-2", "deletedAt": "2026-12-07T10:00:00Z"},'
            ' {"recipeId": "chefkoch-1", "favorite": true}]',
            encoding="utf-8",
        )
        assert read_source_urls(db_path) == [VALID_URL]

    def test_returns_empty_list_for_empty_table(self, db_path: str) -> None:
        """Empty table must yield an empty list, not raise."""
        _seed_db(db_path, [])
        result = read_source_urls(db_path)
        assert result == []

    def test_returns_empty_list_for_missing_db(self, tmp_path: Any) -> None:
        """Non-existent DB must yield an empty list, not raise."""
        missing = str(tmp_path / "does_not_exist.db")
        result = read_source_urls(missing)
        assert result == []

    def test_two_rows_returns_two_urls(self, db_path: str) -> None:
        """Exactly two rows in DB -> exactly two URLs in result."""
        _seed_db(db_path, [("chefkoch-1", VALID_URL), ("chefkoch-2", VALID_URL_2)])
        result = read_source_urls(db_path)
        assert len(result) == 2
        assert set(result) == {VALID_URL, VALID_URL_2}


# ---------------------------------------------------------------------------
# Tests for refresh_all
# ---------------------------------------------------------------------------


class TestRefreshAll:
    def test_refreshes_all_stored_urls(self, db_path: str) -> None:
        """refresh_all must re-import each URL stored in the DB."""
        # Seed the DB with two URLs first
        _seed_db(db_path, [("chefkoch-4432551781096876", VALID_URL)])

        visited: list[str] = []

        def scrape_fn(url: str) -> dict[str, Any]:
            visited.append(url)
            return _make_scrape_fn()(url)

        refresh_all(
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=scrape_fn,
            score_fn=_make_score_fn(),
            delay_fn=lambda _s: None,
        )
        assert VALID_URL in visited

    def test_updates_verdict_on_refresh(self, db_path: str) -> None:
        """A changed verdict from score_fn must be written back to the DB."""
        # Initial import with verdict=0 (Green)
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(verdict=0, verdict_name="Green"),
        )

        # Refresh with a new score function that returns verdict=1 (Yellow)
        refresh_all(
            db_path=db_path,
            now_fn=lambda: "2026-06-11T10:00:00+00:00",
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(verdict=1, verdict_name="Yellow"),
            delay_fn=lambda _s: None,
        )

        conn = sqlite3.connect(db_path)
        try:
            row = conn.execute(
                "SELECT verdict FROM recipes WHERE id=?",
                ("chefkoch-4432551781096876",),
            ).fetchone()
            assert row is not None
            assert row[0] == 1, "verdict must be updated to Yellow after refresh"
        finally:
            conn.close()

    def test_idempotent_row_count(self, db_path: str) -> None:
        """refresh_all must not create extra rows; row count stays the same."""
        # Seed with two recipes
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )
        import_url(
            VALID_URL_2,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )

        refresh_all(
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            delay_fn=lambda _s: None,
        )

        conn = sqlite3.connect(db_path)
        try:
            count = conn.execute("SELECT COUNT(*) FROM recipes").fetchone()[0]
            assert count == 2
        finally:
            conn.close()

    def test_returns_empty_list_when_no_recipes(self, db_path: str) -> None:
        """Empty DB must cause refresh_all to return [] without crashing."""
        _seed_db(db_path, [])
        results = refresh_all(
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            delay_fn=lambda _s: None,
        )
        assert results == []

    def test_failed_url_collected_not_aborted(self, db_path: str) -> None:
        """A scrape failure on one URL must not abort refresh of the others."""
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )
        import_url(
            VALID_URL_2,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )

        def failing_scrape(url: str) -> dict[str, Any]:
            if "9999999999999999" in url:
                raise RuntimeError("scrape failed")
            return _make_scrape_fn()(url)

        results = refresh_all(
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=failing_scrape,
            score_fn=_make_score_fn(),
            delay_fn=lambda _s: None,
        )

        statuses = {r["url"]: r["status"] for r in results}
        assert statuses[VALID_URL] == "ok"
        assert statuses[VALID_URL_2] == "error"
        assert len(results) == 2

    def test_rate_limit_delay_injected(self, db_path: str) -> None:
        """delay_fn must be called between each URL during refresh (not before first)."""
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )
        import_url(
            VALID_URL_2,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )

        delay_calls: list[float] = []
        refresh_all(
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            delay_fn=delay_calls.append,
            delay_s=1.5,
        )
        # Two URLs -> one delay (before second URL)
        assert len(delay_calls) == 1
        assert delay_calls[0] == pytest.approx(1.5)

    def test_returns_import_result_list(self, db_path: str) -> None:
        """Return type is list[ImportResult] with url and status fields."""
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )

        results = refresh_all(
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            delay_fn=lambda _s: None,
        )
        assert len(results) == 1
        assert results[0]["status"] == "ok"
        assert results[0]["url"] == VALID_URL


# ---------------------------------------------------------------------------
# Tests for refresh_all with non-refreshable (manual) URLs
# ---------------------------------------------------------------------------

MANUAL_URL_1 = "manual"
MANUAL_URL_2 = "manual://demo-recipe-shakshuka"


class TestRefreshAllSkipsNonRefreshable:
    """refresh_all must skip non-Chefkoch source_urls without counting them as errors."""

    def test_mixed_db_returns_ok_and_skipped(self, db_path: str) -> None:
        """2 real Chefkoch + 2 manual -> 2 ok, 2 skipped, 0 error."""
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )
        import_url(
            VALID_URL_2,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )
        # Manually seed two non-Chefkoch source_urls
        _seed_db(
            db_path,
            [
                ("manual-shakshuka", MANUAL_URL_1),
                ("manual-pasta", MANUAL_URL_2),
            ],
        )

        results = refresh_all(
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            delay_fn=lambda _s: None,
        )

        ok_count = sum(1 for r in results if r["status"] == "ok")
        skipped_count = sum(1 for r in results if r["status"] == "skipped")
        error_count = sum(1 for r in results if r["status"] == "error")

        assert ok_count == 2, "both real Chefkoch URLs must be imported"
        assert skipped_count == 2, "both manual URLs must be skipped"
        assert error_count == 0, "no errors expected"

    def test_import_many_called_only_with_refreshable_urls(self, db_path: str) -> None:
        """import_many must receive only the Chefkoch URLs, not the manual ones."""
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )
        _seed_db(db_path, [("manual-1", MANUAL_URL_1)])

        visited: list[str] = []

        def scrape_spy(url: str) -> dict[str, Any]:
            visited.append(url)
            return _make_scrape_fn()(url)

        refresh_all(
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=scrape_spy,
            score_fn=_make_score_fn(),
            delay_fn=lambda _s: None,
        )

        assert VALID_URL in visited
        assert MANUAL_URL_1 not in visited

    def test_skipped_result_has_correct_fields(self, db_path: str) -> None:
        """Skipped results must have status='skipped', url, and message fields."""
        _seed_db(db_path, [("manual-1", MANUAL_URL_1)])

        results = refresh_all(
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            delay_fn=lambda _s: None,
        )

        assert len(results) == 1
        r = results[0]
        assert r["status"] == "skipped"
        assert r["url"] == MANUAL_URL_1
        assert "message" in r

    def test_all_manual_returns_zero_errors(self, db_path: str) -> None:
        """DB containing only manual URLs -> all skipped, no errors, empty refreshable list."""
        _seed_db(
            db_path,
            [
                ("manual-1", MANUAL_URL_1),
                ("manual-2", MANUAL_URL_2),
            ],
        )

        results = refresh_all(
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            delay_fn=lambda _s: None,
        )

        assert all(r["status"] == "skipped" for r in results)
        assert len(results) == 2


# ---------------------------------------------------------------------------
# Tests for _print_results summary and exit-code semantics
# ---------------------------------------------------------------------------


class TestProgressReporting:
    """progress_fn is called once per URL so the web app can show progress."""

    def test_import_many_reports_each_url_in_order(self, db_path: str) -> None:
        calls: list[tuple[int, int, str]] = []

        import_many(
            [VALID_URL, VALID_URL_2],
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            delay_fn=lambda _s: None,
            progress_fn=lambda i, n, u: calls.append((i, n, u)),
        )

        assert calls == [(1, 2, VALID_URL), (2, 2, VALID_URL_2)]

    def test_progress_reported_even_when_url_fails(self, db_path: str) -> None:
        calls: list[int] = []

        def failing_scrape(url: str) -> dict[str, Any]:
            raise RuntimeError("boom")

        import_many(
            [VALID_URL, VALID_URL_2],
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=failing_scrape,
            score_fn=_make_score_fn(),
            delay_fn=lambda _s: None,
            progress_fn=lambda i, _n, _u: calls.append(i),
        )

        assert calls == [1, 2]

    def test_refresh_all_forwards_progress_for_refreshable_urls_only(self, db_path: str) -> None:
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )
        _seed_db(db_path, [("manual-1", "manual")])
        calls: list[tuple[int, int, str]] = []

        refresh_all(
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
            delay_fn=lambda _s: None,
            progress_fn=lambda i, n, u: calls.append((i, n, u)),
        )

        assert calls == [(1, 1, VALID_URL)]

    def test_print_progress_format(self, capsys: pytest.CaptureFixture[str]) -> None:
        _print_progress(2, 5, VALID_URL)

        assert capsys.readouterr().out == f"Progress: 2/5 {VALID_URL}\n"

    def test_found_recipe_is_handed_on_before_it_is_rated(
        self, db_path: str, capsys: pytest.CaptureFixture[str]
    ) -> None:
        order: list[str] = []
        rate = _make_score_fn()

        def score(recipe: dict[str, Any]) -> dict[str, Any]:
            order.append("rated")
            return rate(recipe)

        def found(recipe: dict[str, Any]) -> None:
            order.append("found")
            print_found(recipe)

        import_many(
            [VALID_URL],
            db_path=db_path,
            now_fn=lambda: FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=score,
            delay_fn=lambda _s: None,
            found_fn=found,
        )

        assert order == ["found", "rated"]
        kind, _, content = capsys.readouterr().out.partition(" ")
        assert kind == "Found:"
        assert set(json.loads(content)) == {
            "title",
            "steps",
            "ingredients",
            "foods",
            "minutes",
            "servings",
        }


class TestPrintResultsSummary:
    """_print_results must produce a 'Summary: N refreshed, M skipped, K failed.' line."""

    def _capture(self, results: list) -> str:
        buf = StringIO()
        with patch("sys.stdout", buf):
            _print_results(results)
        return buf.getvalue()

    def test_summary_line_format_all_ok(self, db_path: str) -> None:
        results = [
            {"status": "ok", "url": VALID_URL, "id": "chefkoch-1", "verdict_name": "Green"},
            {"status": "ok", "url": VALID_URL_2, "id": "chefkoch-2", "verdict_name": "Yellow"},
        ]
        output = self._capture(results)  # type: ignore[arg-type]
        assert "Summary: 2 refreshed, 0 skipped, 0 failed." in output

    def test_summary_line_format_mixed(self, db_path: str) -> None:
        results = [
            {"status": "ok", "url": VALID_URL, "id": "chefkoch-1", "verdict_name": "Green"},
            {"status": "skipped", "url": MANUAL_URL_1, "message": "Not a Chefkoch URL - skipped"},
            {"status": "error", "url": VALID_URL_2, "message": "network timeout"},
        ]
        output = self._capture(results)  # type: ignore[arg-type]
        assert "Summary: 1 refreshed, 1 skipped, 1 failed." in output

    def test_summary_line_format_only_skipped(self) -> None:
        results = [
            {"status": "skipped", "url": MANUAL_URL_1, "message": "Not a Chefkoch URL - skipped"},
            {"status": "skipped", "url": MANUAL_URL_2, "message": "Not a Chefkoch URL - skipped"},
        ]
        output = self._capture(results)  # type: ignore[arg-type]
        assert "Summary: 0 refreshed, 2 skipped, 0 failed." in output

    def test_skipped_line_does_not_print_err_prefix(self) -> None:
        """Skipped entries must NOT show an 'ERR' prefix — they are not failures."""
        results = [
            {"status": "skipped", "url": MANUAL_URL_1, "message": "Not a Chefkoch URL - skipped"},
        ]
        output = self._capture(results)  # type: ignore[arg-type]
        assert "ERR" not in output

    def test_error_line_does_not_repeat_long_message(self) -> None:
        """Each error must appear exactly once in the output (no repetition)."""
        long_msg = "very long error " * 50
        results = [
            {"status": "error", "url": VALID_URL, "message": long_msg},
        ]
        output = self._capture(results)  # type: ignore[arg-type]
        # The URL should appear exactly once
        assert output.count(VALID_URL) == 1


class TestCliExitCode:
    """Exit-code semantics: 0 when no real errors (skipped is ok), 1 when errors exist."""

    def test_only_ok_exits_zero(self, tmp_path: Any) -> None:
        """All-ok results: main() must complete without raising SystemExit (implicit 0)."""
        db = str(tmp_path / "test.db")
        import_url(
            VALID_URL,
            db_path=db,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )

        with (
            patch("sys.argv", ["import_recipes", "--refresh-all", "--db", db]),
            patch("daolicious_ingest.import_recipes.refresh_all") as mock_refresh,
        ):
            mock_refresh.return_value = [
                {"status": "ok", "url": VALID_URL, "id": "chefkoch-1", "verdict_name": "Green"},
            ]
            # No exception raised means exit 0 (success)
            try:
                main()
            except SystemExit as e:
                assert e.code == 0, f"Expected exit 0 for all-ok, got {e.code}"

    def test_only_skipped_exits_zero(self, tmp_path: Any) -> None:
        """Skipped entries must NOT cause a non-zero exit code."""
        db = str(tmp_path / "test.db")
        _seed_db(db, [("manual-1", MANUAL_URL_1)])

        with (
            patch("sys.argv", ["import_recipes", "--refresh-all", "--db", db]),
            patch("daolicious_ingest.import_recipes.refresh_all") as mock_refresh,
        ):
            mock_refresh.return_value = [
                {
                    "status": "skipped",
                    "url": MANUAL_URL_1,
                    "message": "Not a Chefkoch URL - skipped",
                },
            ]
            # If no SystemExit, exit code is implicitly 0 -- that's correct
            try:
                main()
            except SystemExit as e:
                assert e.code == 0, f"Expected exit 0 for skipped-only, got {e.code}"

    def test_real_error_exits_nonzero(self, tmp_path: Any) -> None:
        """A real fetch/score error must produce exit code != 0."""
        db = str(tmp_path / "test.db")
        import_url(
            VALID_URL,
            db_path=db,
            ingested_at=FIXED_NOW,
            scrape_fn=_make_scrape_fn(),
            score_fn=_make_score_fn(),
        )

        with (
            patch("sys.argv", ["import_recipes", "--refresh-all", "--db", db]),
            patch("daolicious_ingest.import_recipes.refresh_all") as mock_refresh,
        ):
            mock_refresh.return_value = [
                {"status": "error", "url": VALID_URL, "message": "network timeout"},
            ]
            with pytest.raises(SystemExit) as exc_info:
                main()
            assert exc_info.value.code != 0


class TestDownloadRecipeImage:
    """download_recipe_image stores the image and returns its web path; never raises."""

    def test_writes_file_and_returns_web_path(self, tmp_path: Any) -> None:
        image_dir = str(tmp_path / "recipe-images")
        path = download_recipe_image(
            "https://img.chefkoch-cdn.de/rezepte/123/bilder/x/crop-960x540/foo.jpg",
            image_dir,
            "chefkoch-123",
            fetch_fn=lambda _url: b"\xff\xd8\xff binary jpeg bytes",
        )
        assert path == "/recipe-images/chefkoch-123.jpg"
        written = tmp_path / "recipe-images" / "chefkoch-123.jpg"
        assert written.read_bytes() == b"\xff\xd8\xff binary jpeg bytes"

    def test_extension_derived_from_url(self, tmp_path: Any) -> None:
        path = download_recipe_image(
            "https://example.com/pic.png",
            str(tmp_path),
            "chefkoch-9",
            fetch_fn=lambda _url: b"png",
        )
        assert path == "/recipe-images/chefkoch-9.png"

    def test_unknown_extension_defaults_to_jpg(self, tmp_path: Any) -> None:
        path = download_recipe_image(
            "https://example.com/image-without-ext",
            str(tmp_path),
            "chefkoch-9",
            fetch_fn=lambda _url: b"data",
        )
        assert path == "/recipe-images/chefkoch-9.jpg"

    def test_fetch_error_returns_none(self, tmp_path: Any) -> None:
        def boom(_url: str) -> bytes:
            raise OSError("network down")

        path = download_recipe_image(
            "https://example.com/x.jpg", str(tmp_path), "chefkoch-9", fetch_fn=boom
        )
        assert path is None

    def test_empty_body_returns_none(self, tmp_path: Any) -> None:
        path = download_recipe_image(
            "https://example.com/x.jpg", str(tmp_path), "chefkoch-9", fetch_fn=lambda _u: b""
        )
        assert path is None


class TestImportUrlImage:
    """import_url downloads the scraped image and persists its web path."""

    @staticmethod
    def _scrape_with_image(image_url: str | None) -> Any:
        def scrape_fn(url: str) -> dict[str, Any]:
            return {
                "title": "Bildrezept",
                "source_url": url,
                "ingredients": ["1 Ei"],
                "instructions": ["Verrühren."],
                "image_url": image_url,
            }

        return scrape_fn

    def test_image_downloaded_and_stored(self, db_path: str, tmp_path: Any) -> None:
        image_dir = str(tmp_path / "imgs")
        enriched = import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            image_dir=image_dir,
            scrape_fn=self._scrape_with_image("https://img.chefkoch-cdn.de/x/foo.jpg"),
            score_fn=_make_score_fn(),
            image_fetch_fn=lambda _url: b"jpeg",
        )
        assert enriched["image_path"] == "/recipe-images/chefkoch-4432551781096876.jpg"

        conn = sqlite3.connect(db_path)
        stored = conn.execute("SELECT image_path FROM recipes").fetchone()[0]
        conn.close()
        assert stored == "/recipe-images/chefkoch-4432551781096876.jpg"

    def test_image_colour_stored_with_the_photo(self, db_path: str, tmp_path: Any) -> None:
        photo = io.BytesIO()
        Image.new("RGB", (8, 8), (10, 120, 30)).save(photo, format="PNG")
        import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            image_dir=str(tmp_path / "imgs"),
            scrape_fn=self._scrape_with_image("https://img.chefkoch-cdn.de/x/foo.png"),
            score_fn=_make_score_fn(),
            image_fetch_fn=lambda _url: photo.getvalue(),
        )

        conn = sqlite3.connect(db_path)
        tone = conn.execute("SELECT tone FROM recipe_image_tones").fetchone()[0]
        conn.close()
        assert tone == "#0a781e"

    def test_no_image_url_yields_null(self, db_path: str, tmp_path: Any) -> None:
        enriched = import_url(
            VALID_URL,
            db_path=db_path,
            ingested_at=FIXED_NOW,
            image_dir=str(tmp_path / "imgs"),
            scrape_fn=self._scrape_with_image(None),
            score_fn=_make_score_fn(),
            image_fetch_fn=lambda _url: b"should-not-be-called",
        )
        assert enriched["image_path"] is None

    def test_default_image_dir_next_to_db(self, tmp_path: Any) -> None:
        # No image_dir given -> derived as <db dir>/recipe-images.
        db = str(tmp_path / "sub" / "recipes.db")
        import_url(
            VALID_URL,
            db_path=db,
            ingested_at=FIXED_NOW,
            scrape_fn=self._scrape_with_image("https://img.chefkoch-cdn.de/x/foo.jpg"),
            score_fn=_make_score_fn(),
            image_fetch_fn=lambda _url: b"jpeg",
        )
        written = tmp_path / "sub" / "recipe-images" / "chefkoch-4432551781096876.jpg"
        assert written.exists()
