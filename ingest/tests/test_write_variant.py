"""Tests for written recipe variants (llm_variant.py, write_variant.py; ADR 0034)."""

from __future__ import annotations

import json
import sqlite3
from typing import Any

import pytest

from daolicious_ingest import write_variant as write_variant_module
from daolicious_ingest.llm_translate import RecipeSource
from daolicious_ingest.llm_variant import (
    Change,
    Swap,
    VariantSource,
    WrittenVariant,
    build_prompt,
    cache_key,
    default_writer,
    parse_variant,
)
from daolicious_ingest.variant_refresh import (
    refresh_variants,
    stale_variants,
)
from daolicious_ingest.write_db import create_schema, upsert_recipe
from daolicious_ingest.write_variant import (
    swaps_for,
    swaps_key,
    write_variant,
)

NOW = "2026-12-08T10:00:00+00:00"

LINES = ("500 g Kartoffeln", "200 ml Sahne", "1 Prise Salz")
STEPS = ("Kartoffeln schneiden.", "Mit Sahne übergiessen und 40 Minuten backen.")
SOURCE = VariantSource(
    RecipeSource("Kartoffelgratin", LINES, STEPS),
    (15, 40, None, 55),
    (Swap(1, "sahne", "Hafersahne"),),
)


CHANGE_NEW = {"kind": "new_ingredient", "where": 2, "reason": "Hafersahne dickt weniger ein."}
CHANGE_STEP = {"kind": "step", "where": 1, "reason": "Stärke bindet die Hafersahne."}
CHANGE_TIME = {"kind": "time", "where": -1, "reason": "Braucht etwas länger."}


def _answer(**overrides: Any) -> str:
    answer: dict[str, Any] = {
        "ingredients": [
            {"text": "500 g Kartoffeln", "replaces": 0},
            {"text": "200 ml Hafersahne", "replaces": 1},
            {"text": "1 TL Maisstärke", "replaces": -1},
            {"text": "1 Prise Salz", "replaces": 2},
        ],
        "instructions": [
            "Kartoffeln schneiden.",
            "Hafersahne mit Maisstärke verrühren, darübergiessen und 45 Minuten backen.",
        ],
        "times": {
            "prep_time_minutes": 15,
            "cook_time_minutes": 45,
            "rest_time_minutes": None,
            "total_time_minutes": 60,
        },
        "changes": [
            {"kind": "new_ingredient", "where": 2, "reason": "Hafersahne dickt weniger ein."},
            {"kind": "step", "where": 1, "reason": "Stärke bindet die Hafersahne."},
            {"kind": "time", "where": -1, "reason": "Braucht etwas länger."},
        ],
    }
    answer.update(overrides)
    return json.dumps(answer, ensure_ascii=False)


# ─── Parsing ──────────────────────────────────────────────────────────────────


def test_a_fitting_answer_is_read_with_every_change():
    variant = parse_variant(_answer(), SOURCE)
    assert variant is not None
    assert variant.ingredients[2] == ("1 TL Maisstärke", -1)
    assert variant.times == (15, 45, None, 60)
    assert [c.kind for c in variant.changes] == ["new_ingredient", "step", "time"]


def test_round_trip_through_the_cache_format():
    variant = parse_variant(_answer(), SOURCE)
    assert variant is not None
    assert parse_variant(variant.to_json(), SOURCE) == variant


@pytest.mark.parametrize(
    "overrides",
    [
        # a base line is missing
        {"ingredients": [{"text": "500 g Kartoffeln", "replaces": 0}]},
        # the swap was not made
        {
            "ingredients": [
                {"text": "500 g Kartoffeln", "replaces": 0},
                {"text": "200 ml Sahne", "replaces": 1},
                {"text": "1 Prise Salz", "replaces": 2},
            ]
        },
        # an untouched line was rewritten
        {
            "ingredients": [
                {"text": "600 g Kartoffeln", "replaces": 0},
                {"text": "200 ml Hafersahne", "replaces": 1},
                {"text": "1 Prise Salz", "replaces": 2},
            ]
        },
        # lines out of order
        {
            "ingredients": [
                {"text": "200 ml Hafersahne", "replaces": 1},
                {"text": "500 g Kartoffeln", "replaces": 0},
                {"text": "1 Prise Salz", "replaces": 2},
            ]
        },
        # too many new lines
        {
            "ingredients": [
                {"text": "500 g Kartoffeln", "replaces": 0},
                {"text": "200 ml Hafersahne", "replaces": 1},
                {"text": "1 Prise Salz", "replaces": 2},
                {"text": "a", "replaces": -1},
                {"text": "b", "replaces": -1},
                {"text": "c", "replaces": -1},
            ]
        },
        # a step went missing
        {"instructions": ["Alles backen."]},
        # a change without reason, unknown kind, or out of place
        {"changes": [{"kind": "step", "where": 1, "reason": " "}]},
        {"changes": [{"kind": "taste", "where": 1, "reason": "Besser."}]},
        {"changes": [{"kind": "step", "where": 5, "reason": "Weg."}]},
        {"changes": [{"kind": "time", "where": 0, "reason": "Länger."}]},
        # nothing listed
        {"changes": []},
        # a changed step, a changed time or a new line left unlisted
        {"changes": [CHANGE_NEW, CHANGE_TIME]},
        {"changes": [CHANGE_NEW, CHANGE_STEP]},
        {"changes": [CHANGE_STEP, CHANGE_TIME]},
        # "ingredient" must point at a swapped line, "new_ingredient" at a new one
        {
            "changes": [
                CHANGE_NEW,
                CHANGE_STEP,
                CHANGE_TIME,
                {**CHANGE_NEW, "kind": "ingredient", "where": 0},
            ]
        },
        {"changes": [{**CHANGE_NEW, "where": 1}, CHANGE_STEP, CHANGE_TIME]},
    ],
)
def test_answers_that_do_not_fit_the_recipe_are_discarded(overrides):
    assert parse_variant(_answer(**overrides), SOURCE) is None


def test_negative_or_missing_times_are_unknown():
    times = {
        "prep_time_minutes": -5,
        "cook_time_minutes": "x",
        "rest_time_minutes": None,
        "total_time_minutes": 60,
    }
    variant = parse_variant(_answer(times=times), SOURCE)
    assert variant is not None
    assert variant.times == (None, None, None, 60)


def test_prompt_names_the_swaps_and_the_step_count():
    prompt = build_prompt(SOURCE)
    assert '"substitute": "Hafersahne"' in prompt
    assert "exactly 2 instructions" in prompt


def test_cache_key_changes_with_the_swaps_and_the_text():
    other_swap = VariantSource(
        SOURCE.recipe, SOURCE.times, (Swap(1, "sahne", "Laktosefreie Sahne"),)
    )
    other_text = VariantSource(
        RecipeSource("Kartoffelgratin", LINES, ("Anders.", STEPS[1])), SOURCE.times, SOURCE.swaps
    )
    key = cache_key("m", SOURCE)
    assert key == cache_key("m", SOURCE)
    assert key != cache_key("m", other_swap)
    assert key != cache_key("m", other_text)
    assert key != cache_key("other-model", SOURCE)


def test_no_writer_without_a_key_or_when_switched_off():
    assert default_writer(None, {}) is None
    assert default_writer(None, {"ANTHROPIC_API_KEY": "k", "DAOLICIOUS_VARIANTS": "off"}) is None


def test_swaps_key_lists_the_swaps_by_line():
    swaps = (Swap(4, "mehl", "Reismehl"), Swap(1, "sahne", "Hafersahne"))
    assert swaps_key(swaps) == "1=Hafersahne|4=Reismehl"


# ─── Job and storage ──────────────────────────────────────────────────────────


class _Writer:
    def __init__(self, answer: str | None) -> None:
        self.answer = answer
        self.sources: list[VariantSource] = []

    def write(self, source: VariantSource) -> WrittenVariant | None:
        self.sources.append(source)
        return None if self.answer is None else parse_variant(self.answer, source)


def _score(recipe: dict[str, Any]) -> dict[str, Any]:
    return {
        **recipe,
        "verdict": 0,
        "has_unfixable_core": False,
        "flags": [],
        "flags_version": 5,
    }


@pytest.fixture
def db(tmp_path):
    path = str(tmp_path / "recipes.db")
    conn = sqlite3.connect(path)
    create_schema(conn)
    upsert_recipe(
        conn,
        {
            "id": "gratin",
            "title": "Kartoffelgratin",
            "source_url": "https://example.org/gratin",
            "verdict": 1,
            "has_unfixable_core": False,
            "ingredients": [
                {"raw": LINES[0], "canonical_name": "kartoffel"},
                {"raw": LINES[1], "canonical_name": "sahne"},
                {"raw": LINES[2], "canonical_name": "salz"},
            ],
            "flags": [],
            "instructions": list(STEPS),
            "prep_time_minutes": 15,
            "cook_time_minutes": 40,
            "total_time_minutes": 55,
            "servings": 4,
        },
        NOW,
    )
    conn.commit()
    conn.close()
    return path


def _rows(db: str) -> list[dict[str, Any]]:
    conn = sqlite3.connect(db)
    conn.row_factory = sqlite3.Row
    try:
        return [dict(r) for r in conn.execute("SELECT * FROM recipe_variants")]
    finally:
        conn.close()


def test_a_written_variant_is_rated_and_stored(db):
    writer = _Writer(_answer())
    result = write_variant(
        db,
        "gratin",
        {1: "Hafersahne"},
        writer=writer,
        score_fn=_score,
        now_fn=lambda: NOW,
    )
    assert result == "written"
    assert writer.sources[0].swaps == (Swap(1, "sahne", "Hafersahne"),)
    assert writer.sources[0].times == (15, 40, None, 55)
    (row,) = _rows(db)
    assert (row["recipe_id"], row["base"], row["concerns"]) == (
        "gratin",
        "original",
        "1=Hafersahne",
    )
    assert row["verdict"] == 0
    assert row["cook_time_minutes"] == 45
    lines = json.loads(row["ingredients_json"])
    assert [line["replaces"] for line in lines] == [0, 1, -1, 2]
    assert json.loads(row["changes_json"])[0]["reason"] == "Hafersahne dickt weniger ein."
    assert row["source_hash"] == SOURCE.recipe.source_hash()
    assert stale_variants(sqlite3.connect(db)) == []


def test_nothing_is_stored_when_the_answer_does_not_fit(db):
    result = write_variant(db, "gratin", {1: "Hafersahne"}, writer=_Writer(None), score_fn=_score)
    assert result == "failed"
    assert _rows(db) == []


def test_missing_recipe_and_missing_writer(db, monkeypatch):
    monkeypatch.delenv("ANTHROPIC_API_KEY", raising=False)
    assert write_variant(db, "nope", {1: "x"}, writer=_Writer(None)) == "missing"
    assert write_variant(db, "gratin", {1: "x"}, score_fn=_score) == "off"


def test_a_swap_needs_a_line_the_recipe_has(db):
    conn = sqlite3.connect(db)
    conn.row_factory = sqlite3.Row
    row = dict(conn.execute("SELECT * FROM recipes").fetchone())
    with pytest.raises(ValueError, match="line 7"):
        swaps_for(row, {7: "Hafersahne"})


def test_a_variant_goes_stale_when_its_base_text_changes(db):
    write_variant(db, "gratin", {1: "Hafersahne"}, writer=_Writer(_answer()), score_fn=_score)
    conn = sqlite3.connect(db)
    conn.execute("UPDATE recipes SET instructions_json = ? WHERE id = 'gratin'", ('["Neu."]',))
    assert stale_variants(conn) == [("gratin", "original", "1=Hafersahne")]
    conn.close()


def test_change_is_a_plain_value():
    assert Change("time", -1, "x") == Change("time", -1, "x")


# ─── Re-rating ────────────────────────────────────────────────────────────────


def _write(db: str) -> None:
    result = write_variant(
        db, "gratin", {1: "Hafersahne"}, writer=_Writer(_answer()), score_fn=_score
    )
    assert result == "written"


def _many(score: Any) -> Any:
    calls: list[int] = []

    def score_many(recipes: list[dict[str, Any]]) -> list[dict[str, Any]]:
        calls.append(len(recipes))
        return [score(r) for r in recipes]

    score_many.calls = calls  # type: ignore[attr-defined]
    return score_many


class _Roles:
    """Role classifier stand-in that only records which names it was asked about."""

    def __init__(self) -> None:
        self.seen: list[str] = []

    def classify(self, recipe: Any, names: Any) -> dict[str, str]:
        self.seen.extend(names)
        return {}


def test_refresh_rerates_variants_of_older_rules_in_one_batch(db):
    _write(db)
    seen: list[dict[str, Any]] = []

    def score(recipe: dict[str, Any]) -> dict[str, Any]:
        seen.append(recipe)
        return {**_score(recipe), "verdict": 1}

    many = _many(score)
    conn = sqlite3.connect(db)
    assert refresh_variants(conn, "new-stamp", many) == (0, 1)
    conn.commit()
    assert many.calls == [1]
    assert [i["raw"] for i in seen[0]["ingredients"]][2] == "1 TL Maisstärke"
    (row,) = _rows(db)
    assert (row["verdict"], row["rules_stamp"]) == (1, "new-stamp")
    assert json.loads(row["changes_json"])[2]["kind"] == "time"
    assert [line["replaces"] for line in json.loads(row["ingredients_json"])] == [0, 1, -1, 2]
    # Same stamp again: nothing to do.
    assert refresh_variants(conn, "new-stamp", many) == (0, 0)
    conn.close()


def test_refresh_removes_variants_whose_recipe_changed(db):
    _write(db)
    conn = sqlite3.connect(db)
    conn.execute("UPDATE recipes SET title = 'Gratin neu' WHERE id = 'gratin'")
    assert refresh_variants(conn, "s", _many(_score)) == (1, 0)
    conn.commit()
    conn.close()
    assert _rows(db) == []


def test_refresh_removes_variants_of_an_unreadable_recipe(db):
    _write(db)
    conn = sqlite3.connect(db)
    conn.execute("UPDATE recipes SET ingredients_json = '[1, 2' WHERE id = 'gratin'")
    assert refresh_variants(conn, "s", _many(_score)) == (1, 0)
    conn.close()


def test_a_variant_that_fails_to_rerate_is_kept_and_not_retried_under_the_same_stamp(db):
    _write(db)

    def broken(recipe: dict[str, Any]) -> dict[str, Any]:
        raise RuntimeError("scorer down")

    many = _many(broken)
    conn = sqlite3.connect(db)
    assert refresh_variants(conn, "s", many) == (0, 0)
    assert refresh_variants(conn, "s", many) == (0, 0)
    assert many.calls == [1, 1]  # batch, then one by one; the second run skips it
    assert refresh_variants(conn, "s2", _many(_score)) == (0, 1)
    conn.close()
    assert len(_rows(db)) == 1


def test_an_edited_recipe_loses_its_variants_a_rerated_one_keeps_them(db):
    _write(db)
    conn = sqlite3.connect(db)
    base = {
        "id": "gratin",
        "title": "Kartoffelgratin",
        "source_url": "https://example.org/gratin",
        "verdict": 1,
        "has_unfixable_core": False,
        "ingredients": [{"raw": line} for line in LINES],
        "flags": [],
        "instructions": list(STEPS),
    }
    upsert_recipe(conn, base, NOW)  # same text (re-rating): kept
    conn.commit()
    assert len(_rows(db)) == 1
    upsert_recipe(conn, {**base, "instructions": ["Anders backen.", STEPS[1]]}, NOW)
    conn.commit()
    conn.close()
    assert _rows(db) == []


def test_the_role_classifier_reaches_the_variant(db, monkeypatch):
    roles = _Roles()
    seen: list[Any] = []
    real = write_variant_module.build_recipe_dict

    def spy(url: str, recipe_id: str, raw: dict[str, Any], classifier: Any,
            kept: Any = None, **more: Any) -> dict[str, Any]:  # fmt: skip
        seen.append(classifier)
        return real(url, recipe_id, raw, classifier, kept, **more)

    monkeypatch.setattr(write_variant_module, "build_recipe_dict", spy)
    result = write_variant(
        db,
        "gratin",
        {1: "Hafersahne"},
        writer=_Writer(_answer()),
        score_fn=_score,
        role_classifier=roles,
    )
    assert result == "written"
    assert seen == [roles]
    conn = sqlite3.connect(db)
    refresh_variants(conn, "new-stamp", _many(_score), roles)
    conn.close()
    assert seen == [roles, roles]


@pytest.mark.parametrize("substitute", ["Hafer|sahne", "Hafer=sahne"])
def test_a_substitute_may_not_hold_a_key_separator(db, substitute):
    conn = sqlite3.connect(db)
    conn.row_factory = sqlite3.Row
    row = dict(conn.execute("SELECT * FROM recipes").fetchone())
    with pytest.raises(ValueError, match="separator"):
        swaps_for(row, {1: substitute})
