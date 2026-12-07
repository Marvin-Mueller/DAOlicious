"""llm_translate.py -- Claude side of recipe translation (see translate_recipes.py).

One request per recipe and language (in parallel), structured JSON output, answers cached
in ``llm-translation-cache.sqlite`` next to the DB, a time budget per process, and a
graceful fallback: API errors, refusals and answers that do not line up with the recipe
give no translation (retried on a later import) and never raise.
"""

from __future__ import annotations

import hashlib
import json
import os
import sqlite3
import time
from collections.abc import Callable, Mapping, Sequence
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from pathlib import Path
from typing import TYPE_CHECKING, Any, Protocol

from daolicious_ingest.logs import get_logger

_log = get_logger(__name__)

if TYPE_CHECKING:
    import anthropic

DEFAULT_MODEL = "claude-opus-5-5"

# The app's languages besides German (see src/DAOlicious.Web/Locales). Swiss Standard
# German (de-CH) shows the German original with Swiss spelling and needs no translation;
# the dialects get their own text.
TARGET_LANGUAGES: tuple[str, ...] = ("en", "es", "gsw-zh", "gsw-be")

# Bump whenever the prompt or schema changes, so cached answers are not reused.
PROMPT_VERSION = 1

_CACHE_FILE_NAME = "llm-translation-cache.sqlite"
_REQUEST_TIMEOUT_S = 45.0
_MAX_RETRIES = 0
DEFAULT_TIME_BUDGET_S = 120.0

_LANGUAGE_NAMES = {
    "en": "British English",
    "es": "Spanish as spoken in Spain",
    "gsw-zh": "Zurich German (Züritüütsch, written Swiss German dialect)",
    "gsw-be": "Bernese German (Bärndüütsch, written Swiss German dialect)",
}

# Extra guidance for the written dialects: there is no standard spelling, and people
# must still recognise every ingredient when shopping in a Swiss supermarket.
_DIALECT_RULES = """\

Dialect rules:
- Write the whole recipe in the dialect as people write it in messages, phonetically \
and consistently (e.g. Zurich: "Schnid d Zwible fii", Bern: "Schnyd d Zibele fyn"). \
No ß.
- Ingredients: use the word a Swiss shop sign or shopping list would use, in dialect \
form where that is still clear (Rahm, Rüebli, Peperoni, Poulet, Zucchetti, Härdöpfel). \
'item' is the plain shopping term, e.g. 'Rahm', 'Poulet-Schenkel', 'Basmatireis'.
- Keep units and their German abbreviations (g, ml, EL, TL, Prise)."""
_SYSTEM_PROMPT = """\
You translate recipes (usually German) for a recipe app used by people with histamine and \
lactose intolerance. Translate faithfully and naturally, as a good cookbook in the \
target language would phrase it. Never add, drop or merge information: every \
ingredient line and every step stays its own entry, in the same order.

Rules:
- Keep amounts as numbers. Translate units and their abbreviations into the usual \
ones of the target language (EL -> tbsp, TL -> tsp, Prise -> pinch), without \
converting quantities.
- Ingredient names must stay precise, because people check them for intolerances: \
lactose-free stays lactose-free, fresh stays fresh, aged stays aged.
- For each ingredient line also give 'item': only what to buy, as on a shopping \
list (no amount, no unit, no preparation such as 'finely chopped').
- Keep brand names and dish names that have no common translation."""

_LINE_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {"text": {"type": "string"}, "item": {"type": "string"}},
    "required": ["text", "item"],
    "additionalProperties": False,
}

_OUTPUT_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "title": {"type": "string"},
        "ingredients": {"type": "array", "items": _LINE_SCHEMA},
        "instructions": {"type": "array", "items": {"type": "string"}},
    },
    "required": ["title", "ingredients", "instructions"],
    "additionalProperties": False,
}


# ─── Data types ───────────────────────────────────────────────────────────────


@dataclass(frozen=True)
class RecipeSource:
    """The German text of one recipe as stored in recipes.db."""

    title: str
    ingredient_lines: tuple[str, ...]
    instructions: tuple[str, ...]

    def source_hash(self) -> str:
        """Hash over the text only: unchanged text means the stored translation still fits."""
        payload = json.dumps(
            [self.title, list(self.ingredient_lines), list(self.instructions)],
            ensure_ascii=False,
        )
        return hashlib.sha256(payload.encode("utf-8")).hexdigest()


@dataclass(frozen=True)
class Translation:
    """One recipe in one language; lists line up with the source."""

    title: str
    ingredients: tuple[tuple[str, str], ...]  # (text, item)
    instructions: tuple[str, ...]


class RecipeTranslator(Protocol):
    """Translates one recipe into several languages."""

    def translate(self, source: RecipeSource, languages: Sequence[str]) -> dict[str, Translation]:
        """Return the translations that succeeded; never raise for API problems."""
        ...


# ─── Parsing ──────────────────────────────────────────────────────────────────


def build_prompt(source: RecipeSource, language: str) -> str:
    """User message for one recipe and language (kept separate for tests)."""
    payload = {
        "title": source.title,
        "ingredients": list(source.ingredient_lines),
        "instructions": list(source.instructions),
    }
    name = _LANGUAGE_NAMES.get(language, language)
    rules = _DIALECT_RULES if language.startswith("gsw") else ""
    return (
        f"Translate this recipe into {name} (keep text that is already in {name}). Return exactly "
        f"{len(source.ingredient_lines)} ingredients and {len(source.instructions)} "
        f"instructions.{rules}\n\n{json.dumps(payload, ensure_ascii=False, indent=1)}"
    )


def parse_translation(text: str, source: RecipeSource) -> Translation | None:
    """Validate an answer: same number of lines and steps as the source, nothing empty."""
    data = json.loads(text)
    title = str(data.get("title", "")).strip()
    lines = [
        (str(entry.get("text", "")).strip(), str(entry.get("item", "")).strip())
        for entry in data.get("ingredients", [])
    ]
    steps = [str(step).strip() for step in data.get("instructions", [])]
    if (
        not title
        or len(lines) != len(source.ingredient_lines)
        or len(steps) != len(source.instructions)
    ):
        return None
    lines = [(line, item or line) for line, item in lines]
    return Translation(title=title, ingredients=tuple(lines), instructions=tuple(steps))


def _to_json(translation: Translation) -> str:
    return json.dumps(
        {
            "title": translation.title,
            "ingredients": [{"text": t, "item": i} for t, i in translation.ingredients],
            "instructions": list(translation.instructions),
        },
        ensure_ascii=False,
    )


# ─── Cache ────────────────────────────────────────────────────────────────────


class TranslationCache:
    """SQLite key/value store for answers, in its own file next to the DB."""

    def __init__(self, path: str) -> None:
        self._path = path

    def _connect(self) -> sqlite3.Connection:
        Path(self._path).parent.mkdir(parents=True, exist_ok=True)
        conn = sqlite3.connect(self._path)
        conn.execute(
            "CREATE TABLE IF NOT EXISTS translation_cache"
            " (key TEXT PRIMARY KEY, answer TEXT NOT NULL)"
        )
        return conn

    def get(self, key: str, source: RecipeSource) -> Translation | None:
        try:
            conn = self._connect()
            try:
                row = conn.execute(
                    "SELECT answer FROM translation_cache WHERE key = ?", (key,)
                ).fetchone()
            finally:
                conn.close()
            return None if row is None else parse_translation(row[0], source)
        except (sqlite3.Error, OSError, ValueError, AttributeError) as exc:
            _warn(f"Cache not readable, ignored: {exc}")
            return None

    def put(self, key: str, translation: Translation) -> None:
        try:
            conn = self._connect()
            try:
                conn.execute(
                    "INSERT OR REPLACE INTO translation_cache (key, answer) VALUES (?, ?)",
                    (key, _to_json(translation)),
                )
                conn.commit()
            finally:
                conn.close()
        except (sqlite3.Error, OSError) as exc:
            _warn(f"Cache not writable: {exc}")


def cache_key(model: str, source: RecipeSource, language: str) -> str:
    """Stable key over everything that influences the answer."""
    payload = json.dumps(
        {"v": PROMPT_VERSION, "model": model, "lang": language, "source": source.source_hash()},
        sort_keys=True,
    )
    return hashlib.sha256(payload.encode("utf-8")).hexdigest()


# ─── Claude translator ────────────────────────────────────────────────────────


class ClaudeRecipeTranslator:
    """One request per language (in parallel), cached, within a time budget."""

    def __init__(
        self,
        client: anthropic.Anthropic,
        cache: TranslationCache,
        model: str = DEFAULT_MODEL,
        time_budget_s: float = DEFAULT_TIME_BUDGET_S,
        clock: Callable[[], float] = time.monotonic,
    ) -> None:
        self._client = client
        self._cache = cache
        self._model = model
        self._budget_left = time_budget_s
        self._clock = clock

    @property
    def budget_spent(self) -> bool:
        """True once the time budget is used up: recipes left over wait for a later run."""
        return self._budget_left <= 0

    def translate(self, source: RecipeSource, languages: Sequence[str]) -> dict[str, Translation]:
        result: dict[str, Translation] = {}
        missing: list[str] = []
        for language in languages:
            cached = self._cache.get(cache_key(self._model, source, language), source)
            if cached is not None:
                result[language] = cached
            else:
                missing.append(language)

        if not missing or self._budget_left <= 0:
            return result  # budget spent: translated on a later import

        started = self._clock()
        with ThreadPoolExecutor(max_workers=len(missing)) as pool:
            answers = list(pool.map(lambda lang: self._ask(source, lang), missing))
        self._budget_left -= self._clock() - started

        for language, translation in zip(missing, answers, strict=True):
            if translation is not None:
                self._cache.put(cache_key(self._model, source, language), translation)
                result[language] = translation
        return result

    def _ask(self, source: RecipeSource, language: str) -> Translation | None:
        import anthropic  # noqa: PLC0415 -- only needed when a key is configured

        try:
            response = self._client.beta.messages.create(
                model=self._model,
                max_tokens=16000,
                system=_SYSTEM_PROMPT,
                messages=[{"role": "user", "content": build_prompt(source, language)}],
                output_config={
                    "effort": "low",
                    "format": {"type": "json_schema", "schema": _OUTPUT_SCHEMA},
                },
                betas=["server-side-fallback-2026-07-01"],
                fallbacks="default",
            )
        except anthropic.APIError as exc:
            _warn(f"Translation ({language}) failed ({type(exc).__name__}): {exc}")
            return None

        if response.stop_reason != "end_turn":
            _warn(f"Translation ({language}) without result (stop_reason={response.stop_reason}).")
            return None

        text = next((b.text for b in response.content if b.type == "text"), "")
        try:
            translation = parse_translation(text, source)
        except (json.JSONDecodeError, AttributeError, TypeError) as exc:
            _warn(f"Translation ({language}) not readable: {exc}")
            return None
        if translation is None:
            _warn(f"Translation ({language}) does not match the recipe line by line, discarded.")
        return translation


def default_translator(
    db_path: str | None,
    env: Mapping[str, str] | None = None,
) -> RecipeTranslator | None:
    """Create the Claude translator if configured, else return None. Never raises."""
    environ = os.environ if env is None else env
    if environ.get("DAOLICIOUS_TRANSLATE", "").strip().lower() in {"off", "0", "false", "no"}:
        return None
    api_key = environ.get("ANTHROPIC_API_KEY", "").strip()
    if not api_key:
        return None
    try:
        import anthropic  # noqa: PLC0415 -- optional at runtime
    except ImportError:
        _warn("ANTHROPIC_API_KEY set, but package 'anthropic' is missing; no translation.")
        return None

    cache_path = environ.get("DAOLICIOUS_TRANSLATE_CACHE") or str(
        Path(db_path or "data/recipes.db").parent / _CACHE_FILE_NAME
    )
    client = anthropic.Anthropic(
        api_key=api_key, timeout=_REQUEST_TIMEOUT_S, max_retries=_MAX_RETRIES
    )
    model = environ.get("DAOLICIOUS_TRANSLATE_MODEL", "").strip() or DEFAULT_MODEL
    try:
        budget = float(environ.get("DAOLICIOUS_TRANSLATE_BUDGET_S", "") or DEFAULT_TIME_BUDGET_S)
    except ValueError:
        budget = DEFAULT_TIME_BUDGET_S
    return ClaudeRecipeTranslator(
        client, TranslationCache(cache_path), model=model, time_budget_s=budget
    )


def resolve(translator: RecipeTranslator | None, db_path: str | None) -> RecipeTranslator | None:
    """The given translator, else the configured default (None without an API key)."""
    return translator if translator is not None else default_translator(db_path)


def _warn(message: str) -> None:
    _log.warning(message)
