"""Tests for translate_recipes.py -- no network: a fake client stands in for Claude."""

from __future__ import annotations

import json
import sqlite3
from types import SimpleNamespace
from typing import Any

import pytest

from daolicious_ingest import translate_recipes
from daolicious_ingest.import_recipes import import_url
from daolicious_ingest.translate_recipes import (
    ClaudeRecipeTranslator,
    RecipeSource,
    Translation,
    TranslationCache,
    build_prompt,
    cache_key,
    default_translator,
    parse_translation,
    to_german,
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


def test_german_prompt_converts_us_measures_only_for_german() -> None:
    german = build_prompt(SOURCE, "de")
    assert "German" in german
    assert "Cups of solid food become grams" in german
    assert "tbsp -> EL" in german
    assert "Cups of solid food" not in build_prompt(SOURCE, "en")


def test_german_prompt_names_cup_conventions_and_the_source_address() -> None:
    page = RecipeSource("Pavlova", ("1 cup sugar",), ("Bake.",), origin="https://example.com.au/p")
    german = build_prompt(page, "de")
    assert "cup 250 ml" in german
    assert "Australian tablespoon is 20 ml" in german
    assert "rice cup (合, gō) 180 ml" in german
    assert "take US measures" in german
    assert "Source address: https://example.com.au/p" in german
    assert "Source address" not in build_prompt(page, "en")


def test_origin_changes_only_the_german_cache_key() -> None:
    a = RecipeSource("T", ("1 cup",), ("x",), origin="https://a.co.uk/")
    b = RecipeSource("T", ("1 cup",), ("x",), origin="https://b.com/")
    assert cache_key("m", a, "de") != cache_key("m", b, "de")
    assert cache_key("m", a, "en") == cache_key("m", b, "en")
    assert cache_key("m", a, "en") == cache_key("m", RecipeSource("T", ("1 cup",), ("x",)), "en")


# ─── Pages in other languages (ADR 0080) ─────────────────────────────────────


_ENGLISH_PAGE = {
    "title": "Egg noodles",
    "ingredients": ["1 cup mushrooms", "1 tbsp soy sauce"],
    "instructions": ["Boil the noodles."],
    "language": "en-US",
}


@pytest.mark.parametrize("language", [None, "", "de", "de-CH", "de_DE", "German", "Deutsch", "x1"])
def test_german_or_unknown_page_stays_as_it_is(language: str | None) -> None:
    translator = FakeTranslator()
    page = {**_ENGLISH_PAGE, "language": language}
    assert to_german(page, translator) is page
    assert translator.calls == []


def test_foreign_page_becomes_german_line_by_line() -> None:
    translator = FakeTranslator()
    german = to_german(_ENGLISH_PAGE, translator)
    assert translator.calls == [("de",)]
    assert german["title"] == "Egg noodles [de]"
    assert german["ingredients"] == ["1 cup mushrooms [de]", "1 tbsp soy sauce [de]"]
    assert german["instructions"] == ["Boil the noodles. [de]"]
    assert german["translated_from"] == "en"


@pytest.mark.parametrize(
    ("name", "code"), [("Italiano", "it"), ("Français", "fr"), ("Dutch", "nl")]
)
def test_native_language_names_count_as_foreign(name: str, code: str) -> None:
    german = to_german({**_ENGLISH_PAGE, "language": name}, FakeTranslator())
    assert german["translated_from"] == code


def test_foreign_page_without_translator_or_answer_stays_in_its_language() -> None:
    assert to_german(_ENGLISH_PAGE, None) is _ENGLISH_PAGE

    class NoAnswer:
        def translate(self, source: RecipeSource, languages: Any) -> dict[str, Translation]:
            return {}

    assert to_german(_ENGLISH_PAGE, NoAnswer()) is _ENGLISH_PAGE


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


def test_import_url_stores_a_foreign_page_in_german(tmp_path: Any) -> None:
    db = str(tmp_path / "import.db")
    scored: list[dict[str, Any]] = []

    def score(d: dict[str, Any]) -> dict[str, Any]:
        scored.append(d)
        green = {"verdict": 0, "verdict_name": "Green", "has_unfixable_core": False, "flags": []}
        return {**d, **green}

    import_url(
        "https://example.com/egg-noodles",
        db_path=db,
        ingested_at="2026-12-12T00:00:00+00:00",
        scrape_fn=lambda u: {**_ENGLISH_PAGE, "source_url": u},
        score_fn=score,
        image_fetch_fn=lambda _u: b"",
        translator=FakeTranslator(),
    )

    # The rating already reads the German lines.
    assert [i["raw"] for i in scored[0]["ingredients"]] == [
        "1 cup mushrooms [de]",
        "1 tbsp soy sauce [de]",
    ]
    conn = sqlite3.connect(db)
    assert conn.execute("SELECT title FROM recipes").fetchone()[0] == "Egg noodles [de]"


@pytest.mark.parametrize(("translator", "said"), [(FakeTranslator(), True), (None, False)])
def test_a_translation_left_for_later_is_said_only_when_one_can_be_made(
    translator: FakeTranslator | None,
    said: bool,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
) -> None:
    monkeypatch.setattr(translate_recipes, "default_translator", lambda _db: translator)
    translate_recipes.say_later("recipes.db")
    assert ("Translation: later" in capsys.readouterr().out) is said
