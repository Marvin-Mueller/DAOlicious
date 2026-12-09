"""Edits keep the structural roles of unchanged lines (recipe_build.kept_roles, #405)."""

from __future__ import annotations

import json
import sqlite3
from pathlib import Path
from typing import Any

from daolicious_ingest.import_draft import import_draft
from daolicious_ingest.recipe_build import build_recipe_dict, stored_roles
from daolicious_ingest.write_db import connect, create_schema, upsert_recipe
from daolicious_ingest.write_variant import WrittenVariant, variant_input

NOW = "2026-12-09T10:00:00+00:00"
LINES = ["4 Tomaten", "3 Eier", "1 Zwiebel", "1 EL Pflanzenöl"]
# Hand-set like the demo Shakshuka: the heuristic alone calls the tomato "supporting".
STORED = [
    {"raw": "4 Tomaten", "canonical_name": "tomate", "role": "Defining"},
    {"raw": "3 Eier", "canonical_name": "ei", "role": "Defining"},
    {"raw": "1 Zwiebel", "canonical_name": "gemüse allgemein", "role": "Supporting"},
    {"raw": "1 EL Pflanzenöl", "canonical_name": "pflanzenöl", "role": "Supporting"},
]


class _Recorder:
    """Role classifier that records what it is asked and calls every name 'garnish'."""

    def __init__(self) -> None:
        self.asked: list[list[str]] = []

    def classify(self, recipe: Any, names: Any) -> dict[str, str]:
        self.asked.append(list(names))
        return dict.fromkeys(names, "garnish")


def _score(recipe: dict[str, Any]) -> dict[str, Any]:
    return {**recipe, "verdict": 2, "verdict_name": "Red", "has_unfixable_core": True,
            "flags": []}  # fmt: skip


def _roles(recipe: dict[str, Any]) -> list[str]:
    return [line["role"] for line in recipe["ingredients"]]


def _seed(db: str) -> None:
    conn = connect(db)
    try:
        create_schema(conn)
        upsert_recipe(
            conn,
            {
                "id": "red-shakshuka",
                "title": "Shakshuka",
                "source_url": "manual",
                "verdict": 2,
                "has_unfixable_core": True,
                "ingredients": STORED,
                "flags": [],
                "instructions": ["Alles schmoren."],
                "origin": "edited",
            },
            NOW,
        )
        conn.commit()
    finally:
        conn.close()


def _stored_lines(db: str) -> list[dict[str, Any]]:
    conn = sqlite3.connect(db)
    try:
        row = conn.execute(
            "SELECT ingredients_json FROM recipes WHERE id = 'red-shakshuka'"
        ).fetchone()
    finally:
        conn.close()
    return json.loads(row[0])


def _edit(title: str, lines: list[str]) -> dict[str, Any]:
    return {"id": "red-shakshuka", "title": title, "ingredients": lines,
            "instructions": ["Alles schmoren."], "source_kind": "edited"}  # fmt: skip


# --- stored_roles --------------------------------------------------------------------------


def test_stored_roles_by_line_text_with_repeats() -> None:
    stored = json.dumps([
        {"raw": "50 g Butter", "role": "defining"},
        {"raw": " 50 g Butter ", "role": "garnish"},
        {"raw": "Salz"},
        {"raw": "", "role": "garnish"},
        "not a line",
    ])  # fmt: skip
    assert stored_roles(stored) == {"50 g Butter": ["defining", "garnish"]}


def test_stored_roles_of_nothing_or_broken_json() -> None:
    assert stored_roles(None) == {}
    assert stored_roles("{broken") == {}
    assert stored_roles('{"raw": "x"}') == {}


# --- build_recipe_dict ---------------------------------------------------------------------


def test_heuristic_alone_would_flip_the_tomato() -> None:
    """Guards the premise of the other tests: without kept roles the tomato changes."""
    built = build_recipe_dict("manual", "x", {"title": "Shakshuka", "ingredients": LINES})
    assert built["ingredients"][0]["role"] != "Defining"


def test_unchanged_lines_keep_their_role_and_are_not_sent_to_the_llm() -> None:
    clf = _Recorder()
    kept = stored_roles(json.dumps(STORED))
    raw = {"title": "Shakshuka am Sonntag", "ingredients": [*LINES, "1 Prise Kreuzkümmel"]}
    built = build_recipe_dict("manual", "x", raw, clf, kept)
    assert _roles(built)[:4] == ["Defining", "Defining", "Supporting", "Supporting"]
    # Only the new line can reach the tie-breaker, never a kept one.
    assert all(name not in {"tomate", "ei", "pflanzenöl"} for asked in clf.asked for name in asked)


def test_changed_line_gets_a_fresh_role() -> None:
    kept = stored_roles(json.dumps(STORED))
    raw = {"title": "Shakshuka", "ingredients": ["6 Tomaten", *LINES[1:]]}
    built = build_recipe_dict("manual", "x", raw, None, kept)
    assert built["ingredients"][0]["role"] != "Defining"  # edited line: detected afresh
    assert _roles(built)[1:] == ["Defining", "Supporting", "Supporting"]


def test_repeated_line_takes_stored_roles_in_order() -> None:
    kept = {"50 g Butter": ["defining", "garnish"]}
    raw = {"title": "Kuchen", "ingredients": ["50 g Butter", "200 g Mehl", "50 g Butter"]}
    built = build_recipe_dict("manual", "x", raw, None, kept)
    assert built["ingredients"][0]["role"] == "defining"
    assert built["ingredients"][2]["role"] == "garnish"


# --- import_draft --------------------------------------------------------------------------


def test_edit_of_title_keeps_the_hand_set_roles(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    _seed(db)
    import_draft(_edit("Shakshuka vom Blech", LINES), db_path=db, ingested_at=NOW,
                 draft_name="x", score_fn=_score, role_classifier=_Recorder(),
                 household=None, translate=False, keep_roles=True)  # fmt: skip
    assert [line["role"] for line in _stored_lines(db)] == [s["role"] for s in STORED]


def test_without_keep_roles_the_roles_are_detected_afresh(tmp_path: Path) -> None:
    """ "Refresh all" re-rates stored drafts without keep_roles, so new role rules apply."""
    db = str(tmp_path / "recipes.db")
    _seed(db)
    import_draft(_edit("Shakshuka", LINES), db_path=db, ingested_at=NOW, draft_name="x",
                 score_fn=_score, role_classifier=_Recorder(), household=None,
                 translate=False)  # fmt: skip
    assert _stored_lines(db)[0]["role"] != "Defining"


def test_keep_roles_on_a_new_recipe_changes_nothing(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    draft = {"title": "Shakshuka", "ingredients": LINES, "source_kind": "text"}
    out = import_draft(draft, db_path=db, ingested_at=NOW, draft_name="neu", score_fn=_score,
                       role_classifier=_Recorder(), translate=False, keep_roles=True)  # fmt: skip
    fresh = build_recipe_dict(
        "manual", "x", {"title": "Shakshuka", "ingredients": LINES}, _Recorder()
    )
    assert _roles(out) == _roles(fresh)


# --- written variants and own versions -----------------------------------------------------


def test_variant_keeps_the_base_roles_of_untouched_lines() -> None:
    row = {"id": "red-shakshuka", "title": "Shakshuka", "source_url": "manual",
           "servings": 2, "ingredients_json": json.dumps(STORED)}  # fmt: skip
    lines = (("4 Tomaten", None), ("3 Eier", None), ("1 Zwiebel", None), ("Olivenöl", "x"))
    variant = WrittenVariant(lines, ("Anders schmoren.",), (None, None, None, None), ())
    built = variant_input(row, variant, None)
    assert _roles(built)[:3] == ["Defining", "Defining", "Supporting"]
