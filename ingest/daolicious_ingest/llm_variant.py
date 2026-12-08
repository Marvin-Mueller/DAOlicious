"""llm_variant.py -- Claude side of written recipe variants (see write_variant.py).

One request per recipe and set of substitutes, structured JSON output, answers cached in
``llm-variant-cache.sqlite`` next to the DB, a time budget per process, and a graceful
fallback: API errors, refusals and answers that do not fit the recipe give no variant and
never raise. Ingest only: the runtime never calls an LLM (CLAUDE.md, ADR 0001, ADR 0034).
"""

from __future__ import annotations

import hashlib
import json
import time
from collections.abc import Callable, Mapping
from dataclasses import dataclass
from typing import TYPE_CHECKING, Any, Protocol

from daolicious_ingest.llm_client import (
    BudgetedClaude,
    ClaudeOptions,
    SqliteAnswerCache,
    setup_from_env,
    warn,
)
from daolicious_ingest.llm_translate import RecipeSource

if TYPE_CHECKING:
    import anthropic

DEFAULT_MODEL = "claude-opus-5-5"

# Bump whenever the prompt or schema changes, so cached answers are not reused.
PROMPT_VERSION = 1

# Kinds of change, as listed to the household for review (ADR 0034, decision 5).
CHANGE_KINDS: tuple[str, ...] = ("ingredient", "new_ingredient", "step", "time")

_TIME_KEYS: tuple[str, ...] = (
    "prep_time_minutes",
    "cook_time_minutes",
    "rest_time_minutes",
    "total_time_minutes",
)

_OPTIONS = ClaudeOptions(
    switch="DAOLICIOUS_VARIANTS",
    prefix="DAOLICIOUS_VARIANTS",
    cache_file_name="llm-variant-cache.sqlite",
    default_model=DEFAULT_MODEL,
    default_budget_s=180.0,
    timeout_s=90.0,
    max_retries=0,
    without_package="no written variant",
)

_SYSTEM_PROMPT = """\
You adapt German home recipes for a recipe app used by people with food intolerances \
(histamine, lactose, fructose, allergies). The household has already chosen which \
ingredients to replace and with what. Your job is only what that swap means for cooking.

Rules:
- Replace exactly the given ingredients with the given substitutes, nothing else. Never \
swap, drop or add an ingredient for taste, and never add an ingredient that the recipe's \
concerns would forbid.
- Adjust an amount, a step or a cooking time only where the substitute really cooks \
differently (e.g. oat cream thickens less than cream when baked, lactose-free cheese \
melts differently). If it behaves the same, change only the ingredient line and name the \
substitute in the steps.
- You may add at most two small helper ingredients (e.g. 1 TL Maisstärke) when the \
substitute needs them; mark them as new.
- Write in the recipe's language and style, keep every other line and step word for word, \
same order. Keep amounts as numbers and the recipe's units.
- List every change with a short reason a home cook understands (one sentence, German). \
No medical claims, no promises about tolerance."""

_LINE_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "text": {"type": "string"},
        "replaces": {"type": "integer"},
    },
    "required": ["text", "replaces"],
    "additionalProperties": False,
}

_CHANGE_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "kind": {"type": "string", "enum": list(CHANGE_KINDS)},
        "where": {
            "type": "integer",
            "description": "Index in the returned ingredients (ingredient, new_ingredient), "
            "step index (step) or -1 (time).",
        },
        "reason": {"type": "string"},
    },
    "required": ["kind", "where", "reason"],
    "additionalProperties": False,
}

_OUTPUT_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "ingredients": {"type": "array", "items": _LINE_SCHEMA},
        "instructions": {"type": "array", "items": {"type": "string"}},
        "times": {
            "type": "object",
            "properties": {key: {"type": ["integer", "null"]} for key in _TIME_KEYS},
            "required": list(_TIME_KEYS),
            "additionalProperties": False,
        },
        "changes": {"type": "array", "items": _CHANGE_SCHEMA},
    },
    "required": ["ingredients", "instructions", "times", "changes"],
    "additionalProperties": False,
}

_MAX_NEW_LINES = 2


# ─── Data types ───────────────────────────────────────────────────────────────


@dataclass(frozen=True)
class Swap:
    """One substitute the runtime picked for the party: line index, original, substitute."""

    line: int
    original: str
    substitute: str


@dataclass(frozen=True)
class VariantSource:
    """What the variant is written from: the base text, its times and the chosen swaps."""

    recipe: RecipeSource
    times: tuple[int | None, ...]  # in the order of _TIME_KEYS
    swaps: tuple[Swap, ...]


@dataclass(frozen=True)
class Change:
    """One listed change. ``where`` is a line index (ingredients), step index or -1 (time)."""

    kind: str
    where: int
    reason: str


@dataclass(frozen=True)
class WrittenVariant:
    """The adapted text. ``replaces`` per line: index of the base line, or -1 for a new one."""

    ingredients: tuple[tuple[str, int], ...]
    instructions: tuple[str, ...]
    times: tuple[int | None, ...]
    changes: tuple[Change, ...]

    def to_json(self) -> str:
        """The answer as stored in the cache (same shape as the model's output)."""
        return json.dumps(
            {
                "ingredients": [{"text": t, "replaces": r} for t, r in self.ingredients],
                "instructions": list(self.instructions),
                "times": dict(zip(_TIME_KEYS, self.times, strict=True)),
                "changes": [
                    {"kind": c.kind, "where": c.where, "reason": c.reason} for c in self.changes
                ],
            },
            ensure_ascii=False,
        )


class VariantWriter(Protocol):
    """Writes one adapted variant; None when it could not (never raises for API problems)."""

    def write(self, source: VariantSource) -> WrittenVariant | None: ...


# ─── Prompt and parsing ───────────────────────────────────────────────────────


def build_prompt(source: VariantSource) -> str:
    """User message for one recipe and set of swaps (kept separate for tests)."""
    payload = {
        "title": source.recipe.title,
        "ingredients": list(source.recipe.ingredient_lines),
        "instructions": list(source.recipe.instructions),
        "times": dict(zip(_TIME_KEYS, source.times, strict=True)),
        "swaps": [
            {"line": s.line, "original": s.original, "substitute": s.substitute}
            for s in source.swaps
        ],
    }
    return (
        "Adapt this recipe for the given swaps. Return every ingredient line with 'replaces' = "
        "index of the original line it stands for (-1 for a new helper ingredient), exactly "
        f"{len(source.recipe.instructions)} instructions, the times (null where unknown) and "
        "every change: every step you changed ('step'), every new helper line ('new_ingredient'), "
        "any changed time ('time'). 'where' is the index of the line in YOUR ingredient list for "
        "ingredient and new_ingredient changes, the step index for step changes and -1 for time "
        "changes. An answer that changes something without listing it is discarded.\n\n"
        + json.dumps(payload, ensure_ascii=False, indent=1)
    )


def parse_variant(text: str, source: VariantSource) -> WrittenVariant | None:
    """Validate an answer against the base; None when it does not fit or hides a change.

    Every base line comes back exactly once and in order, the swapped lines changed and the
    others stay word for word; steps keep their number; at most two new lines. And nothing
    changes unlisted (transparency, ADR 0034 decision 5): every step that differs has a
    ``step`` change, changed times a ``time`` change, every new line a ``new_ingredient``
    change; ``ingredient`` changes point at a swapped line. Every change has a reason.
    """
    data = json.loads(text)
    lines = tuple(
        (str(entry.get("text", "")).strip(), int(entry.get("replaces", -1)))
        for entry in data.get("ingredients", [])
    )
    steps = tuple(str(step).strip() for step in data.get("instructions", []))
    raw_times = data.get("times") or {}
    times = tuple(_minutes(raw_times.get(key)) for key in _TIME_KEYS)
    changes = tuple(
        Change(
            str(entry.get("kind", "")),
            int(entry.get("where", -1)),
            str(entry.get("reason", "")).strip(),
        )
        for entry in data.get("changes", [])
    )
    variant = WrittenVariant(lines, steps, times, changes)
    if not _fits_base(variant, source) or not _lists_every_change(variant, source):
        return None
    return variant


def _fits_base(variant: WrittenVariant, source: VariantSource) -> bool:
    """Lines and steps line up with the base, swaps made, untouched lines word for word."""
    base = source.recipe
    if any(not t for t, _ in variant.ingredients) or any(not s for s in variant.instructions):
        return False
    if len(variant.instructions) != len(base.instructions):
        return False
    kept = [r for _, r in variant.ingredients if r >= 0]
    if kept != list(range(len(base.ingredient_lines))):
        return False
    if len(variant.ingredients) - len(kept) > _MAX_NEW_LINES:
        return False
    swapped = {s.line for s in source.swaps}
    return all(
        (text == base.ingredient_lines[replaces]) != (replaces in swapped)
        for text, replaces in variant.ingredients
        if replaces >= 0
    )


def _lists_every_change(variant: WrittenVariant, source: VariantSource) -> bool:
    """Every change has a known kind, a valid place and a reason, and none is left out."""
    swapped = {s.line for s in source.swaps}
    new_lines = {i for i, (_, r) in enumerate(variant.ingredients) if r < 0}
    swap_lines = {i for i, (_, r) in enumerate(variant.ingredients) if r in swapped}
    places: dict[str, set[int]] = {kind: set() for kind in CHANGE_KINDS}
    for change in variant.changes:
        if change.kind not in CHANGE_KINDS or not change.reason:
            return False
        valid = {
            "ingredient": swap_lines,
            "new_ingredient": new_lines,
            "step": set(range(len(variant.instructions))),
            "time": {-1},
        }[change.kind]
        if change.where not in valid:
            return False
        places[change.kind].add(change.where)
    changed_steps = {
        i
        for i, (step, before) in enumerate(
            zip(variant.instructions, source.recipe.instructions, strict=True)
        )
        if step != before
    }
    return (
        bool(variant.changes)
        and changed_steps <= places["step"]
        and new_lines <= places["new_ingredient"]
        and (variant.times == source.times or bool(places["time"]))
    )


def _minutes(value: object) -> int | None:
    return value if isinstance(value, int) and value >= 0 else None


# ─── Cache ────────────────────────────────────────────────────────────────────


class VariantCache(SqliteAnswerCache):
    """Written variants per recipe text and swaps, see :class:`SqliteAnswerCache`."""

    def __init__(self, path: str) -> None:
        super().__init__(path, "variant_cache", "answer")

    def get(self, key: str, source: VariantSource) -> WrittenVariant | None:
        """The cached variant, or None on a miss or any cache problem."""
        return self._get_text(key, lambda text: parse_variant(text, source))

    def put(self, key: str, variant: WrittenVariant) -> None:
        """Store a variant; a cache problem is reported and otherwise ignored."""
        self._put_text(key, variant.to_json())


def cache_key(model: str, source: VariantSource) -> str:
    """Stable key over everything that influences the answer."""
    payload = json.dumps(
        {
            "v": PROMPT_VERSION,
            "model": model,
            "source": source.recipe.source_hash(),
            "times": list(source.times),
            "swaps": [[s.line, s.original, s.substitute] for s in source.swaps],
        },
        sort_keys=True,
        ensure_ascii=False,
    )
    return hashlib.sha256(payload.encode("utf-8")).hexdigest()


# ─── Claude writer ────────────────────────────────────────────────────────────


class ClaudeVariantWriter(BudgetedClaude[VariantCache]):
    """One request per recipe and swaps, cached, within a time budget."""

    def __init__(
        self,
        client: anthropic.Anthropic,
        cache: VariantCache,
        model: str = DEFAULT_MODEL,
        time_budget_s: float = _OPTIONS.default_budget_s,
        clock: Callable[[], float] = time.monotonic,
    ) -> None:
        super().__init__(client, cache, model, time_budget_s, clock)

    def write(self, source: VariantSource) -> WrittenVariant | None:
        key = cache_key(self._model, source)
        cached = self._cache.get(key, source)
        if cached is not None or self.budget_spent:
            return cached
        started = self._clock()
        text = self._ask_json(
            what="Written variant",
            system=_SYSTEM_PROMPT,
            prompt=build_prompt(source),
            schema=_OUTPUT_SCHEMA,
            max_tokens=16000,
        )
        self._budget_left -= self._clock() - started
        if text is None:
            return None
        try:
            variant = parse_variant(text, source)
        except (json.JSONDecodeError, AttributeError, TypeError, ValueError) as exc:
            warn(f"Written variant not readable: {exc}")
            return None
        if variant is None:
            warn("Written variant does not fit the recipe line by line, discarded.")
            return None
        self._cache.put(key, variant)
        return variant


def default_writer(
    db_path: str | None, env: Mapping[str, str] | None = None
) -> VariantWriter | None:
    """Create the Claude writer if configured, else return None. Never raises."""
    setup = setup_from_env(env, db_path, _OPTIONS)
    if setup is None:
        return None
    return ClaudeVariantWriter(
        setup.client,
        VariantCache(setup.cache_path),
        model=setup.model,
        time_budget_s=setup.time_budget_s,
    )
