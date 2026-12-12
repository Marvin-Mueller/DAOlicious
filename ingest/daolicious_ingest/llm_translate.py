"""llm_translate.py -- Claude side of recipe translation (see translate_recipes.py).

One request per recipe and language (in parallel), structured JSON output, answers cached
in ``llm-translation-cache.sqlite`` next to the DB, a time budget per process, and a
graceful fallback: API errors, refusals and answers that do not line up with the recipe
give no translation (retried on a later import) and never raise.
"""

from __future__ import annotations

import hashlib
import json
import time
from collections.abc import Callable, Mapping, Sequence
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from typing import TYPE_CHECKING, Any, Protocol

from daolicious_ingest.llm_client import (
    BudgetedClaude,
    ClaudeOptions,
    SqliteAnswerCache,
    setup_from_env,
    warn,
)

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

_OPTIONS = ClaudeOptions(
    switch="DAOLICIOUS_TRANSLATE",
    prefix="DAOLICIOUS_TRANSLATE",
    cache_file_name=_CACHE_FILE_NAME,
    default_model=DEFAULT_MODEL,
    default_budget_s=DEFAULT_TIME_BUDGET_S,
    timeout_s=_REQUEST_TIMEOUT_S,
    max_retries=_MAX_RETRIES,
    without_package="no translation",
)

# German is the language every stored recipe is kept in, because the knowledge base matches
# German names (ADR 0080). It is a target only for recipes read in another language.
SOURCE_LANGUAGE = "de"

_LANGUAGE_NAMES = {
    "de": "German (Standard German, as a German cookbook writes it)",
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
# How a recipe from another language becomes a stored German one (ADR 0080): shared by the
# draft reading (extract_draft) and the translation of a foreign recipe page (to_german).
GERMAN_METRIC_RULES = """\
- Write in German, as a German cookbook would; translate text in any other language, \
keep German text as it is.
- Convert cup and imperial measures into metric ones the way a European cook would \
weigh or measure them, by the source's own convention. Tell it from the source \
address (.co.uk, .com.au, .co.nz, .ca, .jp), the language, the wording ("metric cup", \
"UK", 合) and the other amounts; when nothing points elsewhere, take US measures:
  - US: cup 240 ml, fl oz 30 ml, pint 475 ml.
  - UK and imperial: pint 570 ml, fl oz 28 ml; a cup in a UK recipe 250 ml.
  - Australia, New Zealand, Canada (metric cup): cup 250 ml. An Australian tablespoon \
is 20 ml: write it as 1 EL + 1 TL, or in ml for liquids.
  - Japan: cup 200 ml; rice cup (合, gō) 180 ml, about 150 g of rice.
  - Everywhere: oz 28 g, lb 450 g, a stick of butter 115 g, °F into °C (rounded to 5), \
inches into cm.
- Cups of solid food become grams with that food's typical weight for that cup size \
(a 240 ml cup: flour about 125 g, sugar 200 g, rice 190 g, sliced mushrooms 70 g, \
grated cheese 100 g), cups of liquid become ml. Round to sensible kitchen amounts and \
keep ranges.
- Spoons stay spoons: tbsp -> EL, tsp -> TL, pinch -> Prise. Pieces stay pieces \
("2 boiled eggs" -> "2 gekochte Eier"). Metric amounts stay as they are."""

# Bump when GERMAN_METRIC_RULES change, so cached German versions of foreign pages are redone
# (only German answers depend on it: the other languages keep their cache).
GERMAN_RULES_VERSION = 2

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
    # Where a page in another language came from: a hint for its measures (cup sizes differ
    # by country, ADR 0080). Not part of the text hash.
    origin: str = ""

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


# Language names a model may answer instead of a code.
_LANGUAGE_WORDS = {
    "german": "de", "deutsch": "de", "english": "en", "englisch": "en", "spanish": "es",
    "español": "es", "espanol": "es", "french": "fr", "français": "fr", "francais": "fr",
    "italian": "it", "italiano": "it", "dutch": "nl", "nederlands": "nl", "portuguese": "pt",
    "português": "pt", "portugues": "pt", "polish": "pl", "polski": "pl", "turkish": "tr",
    "türkçe": "tr", "swedish": "sv", "svenska": "sv", "danish": "da", "dansk": "da",
    "norwegian": "no", "norsk": "no", "greek": "el", "japanese": "ja", "chinese": "zh",
    "korean": "ko", "russian": "ru",
}  # fmt: skip


def language_code(language: object) -> str:
    """The base language of a ``lang`` value ("en-US" -> "en", "German" -> "de"), or ""."""
    text = str(language or "").strip().lower()
    if text in _LANGUAGE_WORDS:
        return _LANGUAGE_WORDS[text]
    code = text.replace("_", "-").split("-", 1)[0]
    return code if code.isascii() and code.isalpha() and len(code) in (2, 3) else ""


# ─── Parsing ──────────────────────────────────────────────────────────────────


def build_prompt(source: RecipeSource, language: str) -> str:
    """User message for one recipe and language (kept separate for tests)."""
    payload = {
        "title": source.title,
        "ingredients": list(source.ingredient_lines),
        "instructions": list(source.instructions),
    }
    name = _LANGUAGE_NAMES.get(language, language)
    rules = (
        _DIALECT_RULES
        if language.startswith("gsw")
        else f"\n\nRules for German (these replace the unit rule above):\n{GERMAN_METRIC_RULES}"
        if language == SOURCE_LANGUAGE
        else ""
    )
    if language == SOURCE_LANGUAGE and source.origin:
        rules += f"\nSource address: {source.origin}"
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


class TranslationCache(SqliteAnswerCache):
    """Translations per recipe and language, see :class:`SqliteAnswerCache`."""

    def __init__(self, path: str) -> None:
        super().__init__(path, "translation_cache", "answer")

    def get(self, key: str, source: RecipeSource) -> Translation | None:
        """The cached translation, or None on a miss or any cache problem."""
        return self._get_text(key, lambda text: parse_translation(text, source))

    def put(self, key: str, translation: Translation) -> None:
        """Store a translation; a cache problem is reported and otherwise ignored."""
        self._put_text(key, _to_json(translation))


def cache_key(model: str, source: RecipeSource, language: str) -> str:
    """Stable key over everything that influences the answer."""
    payload = json.dumps(
        {
            "v": PROMPT_VERSION,
            "model": model,
            "lang": language,
            "source": source.source_hash(),
            **(
                {"rules": GERMAN_RULES_VERSION, "origin": source.origin}
                if language == SOURCE_LANGUAGE
                else {}
            ),
        },
        sort_keys=True,
    )
    return hashlib.sha256(payload.encode("utf-8")).hexdigest()


# ─── Claude translator ────────────────────────────────────────────────────────


class ClaudeRecipeTranslator(BudgetedClaude[TranslationCache]):
    """One request per language (in parallel), cached, within a time budget."""

    def __init__(
        self,
        client: anthropic.Anthropic,
        cache: TranslationCache,
        model: str = DEFAULT_MODEL,
        time_budget_s: float = DEFAULT_TIME_BUDGET_S,
        clock: Callable[[], float] = time.monotonic,
    ) -> None:
        super().__init__(client, cache, model, time_budget_s, clock)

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
        text = self._ask_json(
            what=f"Translation ({language})",
            system=_SYSTEM_PROMPT,
            prompt=build_prompt(source, language),
            schema=_OUTPUT_SCHEMA,
            max_tokens=16000,
        )
        if text is None:
            return None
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
    setup = setup_from_env(env, db_path, _OPTIONS)
    if setup is None:
        return None
    return ClaudeRecipeTranslator(
        setup.client,
        TranslationCache(setup.cache_path),
        model=setup.model,
        time_budget_s=setup.time_budget_s,
    )


def resolve(translator: RecipeTranslator | None, db_path: str | None) -> RecipeTranslator | None:
    """The given translator, else the configured default (None without an API key)."""
    return translator if translator is not None else default_translator(db_path)


def _warn(message: str) -> None:
    warn(message)
