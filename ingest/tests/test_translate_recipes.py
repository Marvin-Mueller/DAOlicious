"""Tests for translate_recipes.py -- no network: a fake client stands in for Claude."""

from __future__ import annotations

import json
import sqlite3
from types import SimpleNamespace
from typing import Any

import pytest

from daolicious_ingest.import_recipes import import_url
from daolicious_ingest.translate_recipes import (
    ClaudeRecipeTranslator,
    RecipeSource,
    Translation,
    TranslationCache,
    build_prompt,
    default_translator,
    parse_translation,
    translate_all,
    translate_recipe,
)
from daolicious_ingest.write_db import create_schema, upsert_recipe

SOURCE = RecipeSource(
    title="Kartoffelgratin",
    ingredient_lines=("800 g Kartoffeln", "200 ml Sahne"),
    instructions=("Kartoffeln schneiden.", "Mit Sahne backen."),
)


def _answer(title: str = "Potato gratin", lines: int = 2, steps: int = 2) -> str:
    return json.dumps(
        {
            "title": title,
            "ingredients": [
                {"text": t, "item": i}
                for t, i in [("800 g potatoes", "potatoes"), ("200 ml cream", "cream")][:lines]
            ],
            "instructions": ["Slice the potatoes.", "Bake with the cream."][:steps],
        }
    )


class FakeClient:
    """Mimics client.beta.messages.create and records every call."""

    def __init__(
        self, text: str = "", stop_reason: str = "end_turn", error: Exception | None = None
    ):
        self.calls: list[dict[str, Any]] = []
        self._text = text
        self._stop_reason = stop_reason
        self._error = error
        self.beta = SimpleNamespace(messages=SimpleNamespace(create=self._create))

    def _create(self, **kwargs: Any) -> Any:
        self.calls.append(kwargs)
        if self._error is not None:
            raise self._error
        return SimpleNamespace(
            stop_reason=self._stop_reason,
            content=[SimpleNamespace(type="text", text=self._text)],
        )


class FakeTranslator:
    """Returns a fixed translation per asked language and counts calls."""

    def __init__(self) -> None:
        self.calls: list[tuple[str, ...]] = []

    def translate(self, source: RecipeSource, languages: Any) -> dict[str, Translation]:
        self.calls.append(tuple(languages))
        return {
            lang: Translation(
                title=f"{source.title} [{lang}]",
                ingredients=tuple(
                    (f"{line} [{lang}]", f"item [{lang}]") for line in source.ingredient_lines
                ),
                instructions=tuple(f"{s} [{lang}]" for s in source.instructions),
            )
            for lang in languages
        }


def _translator(tmp_path: Any, client: FakeClient, budget: float = 120.0) -> ClaudeRecipeTranslator:
    cache = TranslationCache(str(tmp_path / "cache.sqlite"))
    return ClaudeRecipeTranslator(client, cache, model="test-model", time_budget_s=budget)  # type: ignore[arg-type]


def _db_with_recipe(tmp_path: Any, title: str = "Kartoffelgratin") -> sqlite3.Connection:
    conn = sqlite3.connect(str(tmp_path / "recipes.db"))
    create_schema(conn)
    upsert_recipe(
        conn,
        {
            "id": "r1",
            "title": title,
            "source_url": "manual",
            "verdict": 1,
            "has_unfixable_core": False,
            "ingredients": [{"raw": line} for line in SOURCE.ingredient_lines],
            "flags": [],
            "instructions": list(SOURCE.instructions),
        },
        "2026-12-07T00:00:00+00:00",
    )
    conn.commit()
    return conn


# ─── Parsing and prompt ──────────────────────────────────────────────────────


def test_parse_accepts_matching_answer() -> None:
    translation = parse_translation(_answer(), SOURCE)
    assert translation is not None
    assert translation.title == "Potato gratin"
    assert translation.ingredients[1] == ("200 ml cream", "cream")


@pytest.mark.parametrize(("lines", "steps"), [(1, 2), (2, 1)])
def test_parse_rejects_answer_that_does_not_line_up(lines: int, steps: int) -> None:
    assert parse_translation(_answer(lines=lines, steps=steps), SOURCE) is None


def test_parse_rejects_empty_title() -> None:
    assert parse_translation(_answer(title=" "), SOURCE) is None


def test_prompt_names_language_and_counts() -> None:
    prompt = build_prompt(SOURCE, "es")
    assert "Spanish" in prompt
    assert "exactly 2 ingredients and 2 instructions" in prompt
    assert "200 ml Sahne" in prompt


def test_dialect_prompt_keeps_swiss_shopping_terms_and_units() -> None:
    zurich = build_prompt(SOURCE, "gsw-zh")
    assert "Zurich German" in zurich
    assert "Rahm" in zurich
    assert "EL, TL" in zurich
    assert "Bernese German" in build_prompt(SOURCE, "gsw-be")
    assert "Dialect rules" not in build_prompt(SOURCE, "en")


# ─── Claude translator ───────────────────────────────────────────────────────


def test_asks_once_per_language_and_serves_repeat_from_cache(tmp_path: Any) -> None:
    client = FakeClient(_answer())
    translator = _translator(tmp_path, client)

    first = translator.translate(SOURCE, ["en", "es"])
    second = translator.translate(SOURCE, ["en", "es"])

    assert set(first) == {"en", "es"}
    assert second == first
    assert len(client.calls) == 2


def test_request_uses_structured_output_and_low_effort(tmp_path: Any) -> None:
    client = FakeClient(_answer())
    _translator(tmp_path, client).translate(SOURCE, ["en"])

    call = client.calls[0]
    assert call["model"] == "test-model"
    assert call["output_config"]["effort"] == "low"
    assert call["output_config"]["format"]["type"] == "json_schema"
    assert call["fallbacks"] == "default"


def test_api_error_gives_nothing_and_is_not_cached(tmp_path: Any) -> None:
    anthropic = pytest.importorskip("anthropic")
    error = anthropic.APIConnectionError(request=SimpleNamespace())  # type: ignore[arg-type]
    failing = _translator(tmp_path, FakeClient(error=error))
    assert failing.translate(SOURCE, ["en"]) == {}

    working = FakeClient(_answer())
    assert "en" in _translator(tmp_path, working).translate(SOURCE, ["en"])
    assert len(working.calls) == 1


def test_refusal_and_garbage_give_nothing(tmp_path: Any) -> None:
    assert (
        _translator(tmp_path, FakeClient(_answer(), stop_reason="refusal")).translate(
            SOURCE, ["en"]
        )
        == {}
    )
    assert _translator(tmp_path, FakeClient("not json")).translate(SOURCE, ["en"]) == {}


def test_spent_budget_stops_further_calls(tmp_path: Any) -> None:
    client = FakeClient(_answer())
    translator = _translator(tmp_path, client, budget=0)
    assert translator.translate(SOURCE, ["en"]) == {}
    assert client.calls == []


def test_budget_spent_is_reported(tmp_path: Any) -> None:
    assert not _translator(tmp_path, FakeClient(_answer())).budget_spent
    assert _translator(tmp_path, FakeClient(_answer()), budget=0).budget_spent


def test_default_translator_needs_key_and_can_be_switched_off(tmp_path: Any) -> None:
    db = str(tmp_path / "recipes.db")
    assert default_translator(db, env={}) is None
    assert (
        default_translator(db, env={"ANTHROPIC_API_KEY": "k", "DAOLICIOUS_TRANSLATE": "off"})
        is None
    )
    pytest.importorskip("anthropic")
    assert default_translator(db, env={"ANTHROPIC_API_KEY": "k"}) is not None


# ─── Storage ─────────────────────────────────────────────────────────────────


def test_translate_recipe_stores_rows_that_line_up(tmp_path: Any) -> None:
    conn = _db_with_recipe(tmp_path)

    written = translate_recipe(conn, "r1", FakeTranslator())

    assert written == ["en", "es", "gsw-zh", "gsw-be"]
    title, ingredients, steps = conn.execute(
        "SELECT title, ingredients_json, instructions_json"
        " FROM recipe_translations WHERE lang = 'en'"
    ).fetchone()
    assert title == "Kartoffelgratin [en]"
    assert json.loads(ingredients)[1] == {"text": "200 ml Sahne [en]", "item": "item [en]"}
    assert len(json.loads(steps)) == 2


def test_unchanged_recipe_is_not_sent_again(tmp_path: Any) -> None:
    conn = _db_with_recipe(tmp_path)
    translator = FakeTranslator()
    translate_recipe(conn, "r1", translator)

    assert translate_recipe(conn, "r1", translator) == []
    assert len(translator.calls) == 1


def test_changed_recipe_is_translated_again(tmp_path: Any) -> None:
    conn = _db_with_recipe(tmp_path)
    translator = FakeTranslator()
    translate_recipe(conn, "r1", translator)
    conn.execute("UPDATE recipes SET title = 'Gratin neu' WHERE id = 'r1'")

    assert translate_recipe(conn, "r1", translator) == ["en", "es", "gsw-zh", "gsw-be"]
    assert (
        conn.execute("SELECT title FROM recipe_translations WHERE lang = 'es'").fetchone()[0]
        == "Gratin neu [es]"
    )


def test_translate_all_fills_gaps(tmp_path: Any) -> None:
    _db_with_recipe(tmp_path).close()
    assert translate_all(str(tmp_path / "recipes.db"), FakeTranslator()) == 1
    assert translate_all(str(tmp_path / "recipes.db"), FakeTranslator()) == 0


def test_new_language_is_added_without_redoing_the_others(tmp_path: Any) -> None:
    conn = _db_with_recipe(tmp_path)
    translator = FakeTranslator()
    translate_recipe(conn, "r1", translator, languages=["en", "es"])

    assert translate_recipe(conn, "r1", translator) == ["gsw-zh", "gsw-be"]


def test_import_url_translates_the_new_recipe(tmp_path: Any) -> None:
    db = str(tmp_path / "import.db")
    url = "https://www.chefkoch.de/rezepte/4432551781096876/Gratin.html"

    def scrape(u: str) -> dict[str, Any]:
        return {
            "title": "Gratin",
            "source_url": u,
            "ingredients": ["800 g Kartoffeln"],
            "instructions": ["Backen."],
        }

    def score(d: dict[str, Any]) -> dict[str, Any]:
        return {
            **d,
            "verdict": 0,
            "verdict_name": "Green",
            "has_unfixable_core": False,
            "flags": [],
        }

    import_url(
        url,
        db_path=db,
        ingested_at="2026-12-07T00:00:00+00:00",
        scrape_fn=scrape,
        score_fn=score,
        image_fetch_fn=lambda _u: b"",
        translator=FakeTranslator(),
    )

    conn = sqlite3.connect(db)
    langs = sorted(row[0] for row in conn.execute("SELECT lang FROM recipe_translations"))
    assert langs == ["en", "es", "gsw-be", "gsw-zh"]
