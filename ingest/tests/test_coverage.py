"""Tests for the knowledge coverage count (coverage.py, features/unknown-lines.md stage 1b)."""

from __future__ import annotations

import json
import sqlite3
from pathlib import Path
from typing import Any

from daolicious_ingest import coverage
from daolicious_ingest.write_db import create_schema, upsert_recipe

NOW = "2026-12-09T10:00:00+00:00"


def _flag(name: str, gap: str | None, role: str = "supporting") -> dict[str, Any]:
    flag: dict[str, Any] = {"display_name": name.title(), "canonical_name": name, "role": role}
    if gap is not None:
        flag["gap"] = gap
    return flag


def _store(
    conn: sqlite3.Connection,
    recipe_id: str,
    flags: list[dict[str, Any]],
    *,
    verdict: int = 0,
    version: int = 7,
) -> None:
    upsert_recipe(
        conn,
        {
            "id": recipe_id,
            "title": "Geheimes Rezept",
            "source_url": f"https://example.org/{recipe_id}",
            "verdict": verdict,
            "has_unfixable_core": False,
            "ingredients": [{"raw": "1 Zutat"}, {"raw": "2 Zutaten"}, {"raw": " "}],
            "flags": flags,
            "instructions": ["Kochen."],
            "flags_version": version,
        },
        NOW,
    )


def _db(tmp_path: Path) -> sqlite3.Connection:
    conn = sqlite3.connect(str(tmp_path / "recipes.db"))
    create_schema(conn)
    return conn


def test_counts_gaps_per_kind_and_role(tmp_path: Path) -> None:
    conn = _db(tmp_path)
    _store(conn, "a", [_flag("yuzu", "unknown", "defining"), _flag("sumach", "histamine")])
    _store(conn, "b", [_flag("yuzu", "unknown", "garnish"), _flag("tomate", None)], verdict=1)
    _store(conn, "c", [_flag("sumach", "histamine", "defining")], verdict=1)
    _store(conn, "d", [])

    result = coverage.compute(conn)

    assert result["recipes"] == 4
    assert result["recipes_rated_with_gaps"] == 4
    assert result["recipes_green"] == 2
    assert result["lines"] == 8  # blank lines do not count
    assert result["gap_lines"] == {"unknown": 2, "histamine": 2, "allergens": 0}
    # The garnish gap of "b" does not count: it could be left out (plan, design step 8).
    assert result["recipes_with_gap"] == {"unknown": 1, "histamine": 2, "allergens": 0}
    assert result["green_with_gap"] == {"unknown": 1, "histamine": 1, "allergens": 0}
    assert result["top_gaps"] == [
        {"kind": "histamine", "name": "sumach", "count": 2},
        {"kind": "unknown", "name": "yuzu", "count": 2},
    ]


def test_rows_before_flags_version_7_are_left_out(tmp_path: Path) -> None:
    conn = _db(tmp_path)
    _store(conn, "old", [_flag("yuzu", "unknown")], version=6)

    result = coverage.compute(conn)

    assert (result["recipes"], result["recipes_rated_with_gaps"], result["lines"]) == (1, 0, 0)
    assert result["top_gaps"] == []


def test_deleted_recipes_are_skipped_and_the_list_is_capped(tmp_path: Path) -> None:
    conn = _db(tmp_path)
    _store(conn, "gone", [_flag("yuzu", "unknown")])
    _store(conn, "many", [_flag(f"name-{i:02d}", "unknown") for i in range(60)])

    result = coverage.compute(conn, skip={"gone"})

    assert result["recipes"] == 1
    assert len(result["top_gaps"]) == coverage.TOP_NAMES
    assert all(g["name"] != "yuzu" for g in result["top_gaps"])


def test_write_stores_names_and_counts_only(tmp_path: Path) -> None:
    conn = _db(tmp_path)
    _store(conn, "a", [_flag("yuzu", "unknown")])

    coverage.write(conn, now_fn=lambda: NOW)

    value = conn.execute(
        "SELECT value FROM ingest_meta WHERE key = ?", (coverage.COVERAGE_KEY,)
    ).fetchone()[0]
    stored = json.loads(value)
    assert stored["computed_at"] == NOW
    assert stored["top_gaps"] == [{"kind": "unknown", "name": "yuzu", "count": 1}]
    assert "Geheimes" not in value  # no recipe text or titles
    assert "example.org" not in value


def test_refresh_recounts_from_the_file(tmp_path: Path) -> None:
    conn = _db(tmp_path)
    _store(conn, "a", [_flag("yuzu", "unknown")])
    conn.commit()
    conn.close()

    result = coverage.refresh(str(tmp_path / "recipes.db"))

    assert result is not None
    assert result["gap_lines"]["unknown"] == 1


def test_broken_flags_do_not_stop_the_count(tmp_path: Path) -> None:
    conn = _db(tmp_path)
    _store(conn, "a", [])
    conn.execute("UPDATE recipes SET flags_json = 'nope', ingredients_json = '{' WHERE id = 'a'")

    result = coverage.compute(conn)

    assert result["recipes_rated_with_gaps"] == 1
    assert result["lines"] == 0


def test_unnamed_gap_lines_are_counted_without_text(tmp_path: Path) -> None:
    conn = _db(tmp_path)
    raw = "2 EL Sosse nach Hausart"
    _store(
        conn,
        "a",
        [{"display_name": raw, "canonical_name": "", "gap": "unknown", "role": "defining"}],
    )
    coverage.write(conn, now_fn=lambda: NOW)

    value = conn.execute(
        "SELECT value FROM ingest_meta WHERE key = ?", (coverage.COVERAGE_KEY,)
    ).fetchone()[0]
    stored = json.loads(value)
    assert stored["unnamed"] == {"unknown": 1, "histamine": 0, "allergens": 0}
    assert stored["gap_lines"]["unknown"] == 1
    assert stored["top_gaps"] == []
    assert "Hausart" not in value


def test_refresh_creates_no_db(tmp_path: Path) -> None:
    db = tmp_path / "recipes.db"

    assert coverage.refresh(str(db)) is None
    assert not db.exists()


def test_a_bad_numeric_value_skips_only_its_row(tmp_path: Path) -> None:
    conn = _db(tmp_path)
    _store(conn, "a", [_flag("yuzu", "unknown")])
    _store(conn, "b", [_flag("sumach", "histamine")])
    conn.execute("UPDATE recipes SET verdict = 'x' WHERE id = 'a'")
    conn.execute("UPDATE recipes SET flags_version = 'y' WHERE id = 'b'")
    _store(conn, "c", [_flag("yuzu", "unknown")])

    result = coverage.compute(conn)

    assert (result["recipes"], result["recipes_rated_with_gaps"]) == (3, 1)
    assert result["top_gaps"] == [{"kind": "unknown", "name": "yuzu", "count": 1}]
