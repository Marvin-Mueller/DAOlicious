"""Tests for the automatic re-rating after updates (rules_stamp.py, rerate.py)."""

from __future__ import annotations

import json
import sqlite3
from pathlib import Path
from typing import Any

import pytest

from daolicious_ingest import rerate as rerate_module
from daolicious_ingest.rerate import rerate_stale, stale_ids
from daolicious_ingest.rules_stamp import compute_stamp, current_stamp
from daolicious_ingest.write_db import create_schema, upsert_recipe

NOW = "2026-12-07T10:00:00+00:00"
LATER = "2026-12-08T10:00:00+00:00"


class _NoRoles:
    def classify(self, recipe: Any, names: Any) -> dict[str, str]:
        return {}


class _Scorer:
    """Fake scorer: verdict 2 for every recipe, counts CLI starts."""

    def __init__(self, fail_on: str | None = None) -> None:
        self.calls = 0
        self.fail_on = fail_on
        self.inputs: list[dict[str, Any]] = []

    def __call__(self, recipes: list[dict[str, Any]]) -> list[dict[str, Any]]:
        self.calls += 1
        self.inputs.extend(recipes)
        if any(r["id"] == self.fail_on for r in recipes):
            raise RuntimeError("scorer exploded")
        return [
            {
                **r,
                "verdict": 2,
                "verdict_name": "Red",
                "has_unfixable_core": True,
                "flags": [{"canonical_name": "tomate"}],
                "flags_version": 4,
            }
            for r in recipes
        ]


class _CountingTranslator:
    def __init__(self) -> None:
        self.calls = 0

    def translate(self, source: Any, languages: Any) -> dict[str, Any]:
        self.calls += 1
        return {}


def _store(db: str, recipe_id: str, *, stamp: str | None, origin: str = "web") -> None:
    conn = sqlite3.connect(db)
    create_schema(conn)
    upsert_recipe(
        conn,
        {
            "id": recipe_id,
            "title": "Shakshuka",
            "source_url": f"https://example.org/{recipe_id}",
            "verdict": 0,
            "has_unfixable_core": False,
            "ingredients": [
                {"raw": "4 Tomaten", "canonical_name": "tomate"},
                {"raw": "2 Eier", "canonical_name": "ei"},
            ],
            "flags": [],
            "instructions": ["Kochen."],
            "prep_time_minutes": 15,
            "servings": 4,
            "image_path": f"/recipe-images/{recipe_id}.jpg",
            "flags_version": 2,
            "origin": origin,
            "tags": ["fruehstueck"],
            "rules_stamp": stamp,
            "step_media": [{"image": f"/recipe-images/{recipe_id}-s1.jpg", "video": None}],
            "source_categories": ["Hauptspeise", "Geflügel"],
        },
        NOW,
    )
    conn.commit()
    if stamp is None:  # an older row from before stamps existed
        conn.execute("UPDATE recipes SET rules_stamp = NULL WHERE id = ?", (recipe_id,))
        conn.commit()
    conn.close()


def _row(db: str, recipe_id: str) -> sqlite3.Row:
    conn = sqlite3.connect(db)
    conn.row_factory = sqlite3.Row
    row = conn.execute("SELECT * FROM recipes WHERE id = ?", (recipe_id,)).fetchone()
    conn.close()
    return row


def _run(db: str, scorer: _Scorer, **kwargs: Any) -> rerate_module.RerateSummary:
    return rerate_stale(
        db,
        now_fn=lambda: LATER,
        stamp="new",
        score_many=scorer,
        role_classifier=_NoRoles(),
        **kwargs,
    )


# --- rules_stamp ----------------------------------------------------------------------


def test_stamp_changes_with_content_and_epoch(tmp_path: Path) -> None:
    data = tmp_path / "traits.json"
    data.write_text("{}")
    first = compute_stamp([data], tmp_path)
    assert compute_stamp([data], tmp_path) == first
    data.write_text('{"tomate": 1}')
    assert compute_stamp([data], tmp_path) != first
    assert compute_stamp([data], tmp_path, epoch=2) != compute_stamp([data], tmp_path)


def test_missing_file_still_gives_a_stamp(tmp_path: Path) -> None:
    assert len(compute_stamp([tmp_path / "sighi-cache.json"], tmp_path)) == 16


def test_current_stamp_is_stable_within_a_process() -> None:
    assert current_stamp() == current_stamp()


def test_new_rows_get_the_current_stamp(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    _store(db, "web-1", stamp="")  # empty -> upsert falls back to the installed rules
    assert _row(db, "web-1")["rules_stamp"] == current_stamp()


# --- rerate ---------------------------------------------------------------------------


def test_only_stale_rows_are_rerated(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    _store(db, "old", stamp="old")
    _store(db, "legacy", stamp=None)
    _store(db, "fresh", stamp="new")
    scorer = _Scorer()

    summary = _run(db, scorer)

    assert (summary.rerated, summary.failed) == (2, 0)
    assert scorer.calls == 1  # one CLI start for the whole batch
    assert _row(db, "fresh")["verdict"] == 0
    for rid in ("old", "legacy"):
        row = _row(db, rid)
        assert row["verdict"] == 2
        assert row["rules_stamp"] == "new"
        assert row["flags_version"] == 4


def test_rerating_keeps_image_origin_tags_and_first_import(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    _store(db, "photo-1", stamp="old", origin="photo")

    _run(db, _Scorer())

    row = _row(db, "photo-1")
    assert row["origin"] == "photo"
    assert row["image_path"] == "/recipe-images/photo-1.jpg"
    assert json.loads(row["tags_json"]) == ["fruehstueck"]
    assert row["first_ingested_at"] == NOW
    assert row["ingested_at"] == LATER
    assert row["prep_time_minutes"] == 15
    assert row["servings"] == 4
    assert json.loads(row["step_media_json"]) == [
        {"image": "/recipe-images/photo-1-s1.jpg", "video": None}
    ]
    assert [i["raw"] for i in json.loads(row["ingredients_json"])] == ["4 Tomaten", "2 Eier"]


def test_scorer_gets_the_servings_for_the_dose_per_serving(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    _store(db, "photo-1", stamp="old")
    scorer = _Scorer()

    _run(db, scorer)

    assert [r["servings"] for r in scorer.inputs] == [4]


def test_scorer_gets_the_stored_portal_categories_and_they_stay(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    _store(db, "web-1", stamp="old")
    scorer = _Scorer()

    _run(db, scorer)

    assert [r["source_categories"] for r in scorer.inputs] == [["Hauptspeise", "Geflügel"]]
    assert json.loads(_row(db, "web-1")["source_categories_json"]) == ["Hauptspeise", "Geflügel"]


def test_second_run_does_nothing(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    _store(db, "old", stamp="old")
    _run(db, _Scorer())
    scorer = _Scorer()

    summary = _run(db, scorer)

    assert summary.rerated == 0
    assert scorer.calls == 0


def test_one_broken_recipe_does_not_stop_the_others(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    _store(db, "a", stamp="old")
    _store(db, "b", stamp="old")

    summary = _run(db, _Scorer(fail_on="a"))

    assert (summary.rerated, summary.failed) == (1, 1)
    assert _row(db, "a")["rules_stamp"] == "old"


def test_failed_row_is_retried_only_after_the_next_rule_change(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    _store(db, "a", stamp="old")
    _run(db, _Scorer(fail_on="a"))

    again = _run(db, _Scorer(fail_on="a"))  # next start, same rules
    assert (again.rerated, again.failed) == (0, 0)
    assert stale_ids(sqlite3.connect(db), "new") == []

    newer = rerate_stale(
        db, now_fn=lambda: LATER, stamp="newer", score_many=_Scorer(), role_classifier=_NoRoles()
    )
    assert (newer.rerated, newer.failed) == (1, 0)
    conn = sqlite3.connect(db)
    markers = conn.execute("SELECT COUNT(*) FROM ingest_meta WHERE key LIKE 'rerate_failed:%'")
    assert markers.fetchone()[0] == 0


def test_batches_are_committed_separately(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    for i in range(5):
        _store(db, f"r{i}", stamp="old")
    scorer = _Scorer()

    summary = _run(db, scorer, batch_size=2)

    assert summary.rerated == 5
    assert scorer.calls == 3


def test_translations_are_filled_once_per_stamp(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    _store(db, "old", stamp="old")
    translator = _CountingTranslator()

    _run(db, _Scorer(), translator=translator)
    first = translator.calls
    _run(db, _Scorer(), translator=translator)

    assert first > 0
    assert translator.calls == first  # same stamp: no second attempt


class _SpentTranslator(_CountingTranslator):
    budget_spent = True


def test_backfill_that_ran_out_of_time_continues_on_the_next_run(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    _store(db, "old", stamp="old")
    translator = _SpentTranslator()

    _run(db, _Scorer(), translator=translator)
    first = translator.calls
    _run(db, _Scorer(), translator=translator)

    assert first > 0
    assert translator.calls > first  # budget ran out: not marked as done


def test_missing_database_is_a_no_op(tmp_path: Path) -> None:
    summary = _run(str(tmp_path / "none.db"), _Scorer())
    assert summary == rerate_module.RerateSummary(0, 0, 0)


def test_cli_prints_progress_and_summary(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    db = str(tmp_path / "recipes.db")
    _store(db, "old", stamp="old")
    conn = sqlite3.connect(db)
    conn.execute("UPDATE recipes SET servings = NULL")  # imported before servings existed
    conn.commit()
    conn.close()
    monkeypatch.setattr(rerate_module, "score_recipes", _Scorer())
    monkeypatch.setattr(rerate_module, "scrape_any", lambda url: {"servings": "4 Portionen"})
    monkeypatch.setattr(rerate_module.time, "sleep", lambda seconds: None)
    monkeypatch.setenv("DAOLICIOUS_TRANSLATE", "off")

    rerate_module.main(["--db", db])

    out = capsys.readouterr().out
    assert "Progress: 1/1 old" in out
    # After a re-rating the job's time belongs to it; the next quiet start reads portions.
    assert "Servings:" not in out
    assert _row(db, "old")["servings"] is None
    rerate_module.main(["--db", db])
    assert "Servings: 1 recipes got their number of portions." in capsys.readouterr().out
    assert _row(db, "old")["servings"] == 4
    assert "Summary: 1 refreshed, 0 skipped, 0 failed." in out
