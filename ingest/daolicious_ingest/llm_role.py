"""llm_role.py -- Optional LLM tie-breaker for borderline structural roles.

The structural-role heuristic (``structural_role.py``) decides most ingredients
on its own. Only when its score lies close to the 'defining' threshold
(``structural_role.is_borderline``) do we ask Claude whether the ingredient
carries the dish. The answer can turn a Yellow recipe into a Red one (or back),
which is why this boundary is the only one worth paying for.

Design constraints (CLAUDE.md):
  - Ingest only. The runtime path never imports this module.
  - Costs stay low: one request per recipe (all borderline ingredients at once),
    no request at all when nothing is borderline, and every answer is cached on
    disk so re-imports and ``--refresh-all`` never ask twice.
  - Graceful fallback: without ``ANTHROPIC_API_KEY`` (or with
    ``DAOLICIOUS_LLM_ROLES=off``) no classifier is created and the heuristic
    result stands. API errors, refusals and malformed answers also fall back to
    the heuristic; they are reported on stderr and never abort an import.
  - Determinism: once cached, the same recipe always gets the same roles.

Configuration (environment variables):
  ANTHROPIC_API_KEY        Enables the classifier.
  DAOLICIOUS_LLM_ROLES     ``off`` disables it even when a key is present.
  DAOLICIOUS_LLM_MODEL     Model id (default ``claude-opus-5-5``).
  DAOLICIOUS_LLM_BUDGET_S  Seconds per process spent waiting for Claude (default 90).
  DAOLICIOUS_LLM_CACHE     Path of the SQLite cache file
                           (default: ``llm-role-cache.sqlite`` next to the DB).
"""

from __future__ import annotations

import hashlib
import json
import os
import sqlite3
import time
from collections.abc import Callable, Mapping, Sequence
from dataclasses import dataclass
from pathlib import Path
from typing import TYPE_CHECKING, Any, Protocol

from daolicious_ingest.logs import get_logger

_log = get_logger(__name__)

if TYPE_CHECKING:
    import anthropic

DEFAULT_MODEL = "claude-opus-5-5"

# Bump whenever the prompt or schema changes, so cached answers to the old
# question are not reused for the new one.
PROMPT_VERSION = 1

_CACHE_FILE_NAME = "llm-role-cache.sqlite"
_VALID_ROLES = frozenset({"defining", "supporting", "garnish"})

# Keep a single import well inside the web app's 60 s import timeout:
# one attempt, short timeout. A failed call simply leaves the heuristic.
_REQUEST_TIMEOUT_S = 15.0
_MAX_RETRIES = 0

# Total time one process may spend waiting for Claude. Protects the web app's
# refresh-all (300 s timeout): once spent, the remaining recipes keep their
# heuristic roles and get classified on a later refresh (answers are cached).
DEFAULT_TIME_BUDGET_S = 90.0

_SYSTEM_PROMPT = """\
You classify the structural role of ingredients in a recipe. The result feeds a \
filter for people with histamine and lactose intolerance: if an ingredient they \
cannot eat is 'defining', the recipe is hidden; otherwise they cook it without \
that ingredient or with a substitute.

Roles:
- defining: the dish loses its identity without it (tomato in shakshuka, \
cheese in cheese fondue, the fish in a fish curry). Leaving it out or swapping \
it would make a different dish.
- supporting: clearly contributes to taste or texture, but the dish stays \
recognisably the same without it or with a substitute (onion in a stew, \
a splash of wine in a sauce).
- garnish: decoration or a finishing touch that can simply be left off.

Judge from the title, the full ingredient list and the instructions. Be \
conservative with 'defining': choose it only when the dish clearly depends on \
the ingredient. Answer for every ingredient you are asked about, using the \
ingredient name exactly as given."""

_OUTPUT_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "roles": {
            "type": "array",
            "items": {
                "type": "object",
                "properties": {
                    "ingredient": {"type": "string"},
                    "role": {"type": "string", "enum": sorted(_VALID_ROLES)},
                },
                "required": ["ingredient", "role"],
                "additionalProperties": False,
            },
        }
    },
    "required": ["roles"],
    "additionalProperties": False,
}


# ─── Data types ───────────────────────────────────────────────────────────────


@dataclass(frozen=True)
class RecipeContext:
    """Everything the classifier gets to see about one recipe."""

    title: str
    ingredient_lines: Sequence[str]
    instructions: Sequence[str]


class RoleClassifier(Protocol):
    """Decides the structural role of borderline ingredients of one recipe."""

    def classify(self, recipe: RecipeContext, names: Sequence[str]) -> dict[str, str]:
        """Return ``{name: role}`` for the given names.

        Names missing from the result keep their heuristic role. Implementations
        must not raise for API problems; they return ``{}`` instead.
        """
        ...


# ─── Cache ────────────────────────────────────────────────────────────────────


class RoleCache:
    """Tiny SQLite key/value store for classifier answers.

    Kept in its own file (not in recipes.db) so the runtime database stays a
    pure read model and the cache survives a rebuilt recipe DB.
    """

    def __init__(self, path: str) -> None:
        self._path = path

    def _connect(self) -> sqlite3.Connection:
        Path(self._path).parent.mkdir(parents=True, exist_ok=True)
        conn = sqlite3.connect(self._path)
        conn.execute(
            "CREATE TABLE IF NOT EXISTS role_cache (key TEXT PRIMARY KEY, roles TEXT NOT NULL)"
        )
        return conn

    def get(self, key: str) -> dict[str, str] | None:
        """Return the cached answer, or None on a miss or any cache problem."""
        try:
            conn = self._connect()
            try:
                row = conn.execute("SELECT roles FROM role_cache WHERE key = ?", (key,)).fetchone()
            finally:
                conn.close()
            if row is None:
                return None
            loaded = json.loads(row[0])
            return {str(k): str(v) for k, v in loaded.items()}
        except (sqlite3.Error, OSError, ValueError, AttributeError) as exc:
            _warn(f"Cache not readable, ignored: {exc}")
            return None

    def put(self, key: str, roles: Mapping[str, str]) -> None:
        """Store an answer; a cache problem is reported and otherwise ignored."""
        try:
            conn = self._connect()
            try:
                conn.execute(
                    "INSERT OR REPLACE INTO role_cache (key, roles) VALUES (?, ?)",
                    (key, json.dumps(dict(roles), sort_keys=True, ensure_ascii=False)),
                )
                conn.commit()
            finally:
                conn.close()
        except (sqlite3.Error, OSError) as exc:
            _warn(f"Cache not writable, answer not stored: {exc}")


def cache_key(model: str, recipe: RecipeContext, names: Sequence[str]) -> str:
    """Stable key over everything that influences the answer."""
    payload = json.dumps(
        {
            "v": PROMPT_VERSION,
            "model": model,
            "title": recipe.title,
            "ingredients": list(recipe.ingredient_lines),
            "instructions": list(recipe.instructions),
            "names": sorted(set(names)),
        },
        ensure_ascii=False,
        sort_keys=True,
    )
    return hashlib.sha256(payload.encode("utf-8")).hexdigest()


# ─── Claude classifier ────────────────────────────────────────────────────────


def build_prompt(recipe: RecipeContext, names: Sequence[str]) -> str:
    """User message for one recipe (kept separate for tests)."""
    ingredients = "\n".join(f"- {line}" for line in recipe.ingredient_lines)
    instructions = "\n".join(recipe.instructions) or "(no instructions)"
    asked = "\n".join(f"- {name}" for name in names)
    return (
        f"Recipe: {recipe.title}\n\n"
        f"Ingredients:\n{ingredients}\n\n"
        f"Instructions:\n{instructions}\n\n"
        f"Classify the role of these ingredients:\n{asked}"
    )


def parse_roles(text: str, names: Sequence[str]) -> dict[str, str]:
    """Extract valid roles for the requested names from the JSON answer."""
    data = json.loads(text)
    by_folded = {name.casefold().strip(): name for name in names}
    result: dict[str, str] = {}
    for entry in data.get("roles", []):
        name = by_folded.get(str(entry.get("ingredient", "")).casefold().strip())
        role = entry.get("role")
        if name is not None and role in _VALID_ROLES:
            result[name] = role
    return result


class ClaudeRoleClassifier:
    """Asks Claude (one request per recipe) and caches the answer."""

    def __init__(
        self,
        client: anthropic.Anthropic,
        cache: RoleCache,
        model: str = DEFAULT_MODEL,
        time_budget_s: float = DEFAULT_TIME_BUDGET_S,
        clock: Callable[[], float] = time.monotonic,
    ) -> None:
        self._client = client
        self._cache = cache
        self._model = model
        self._budget_left = time_budget_s
        self._clock = clock

    def classify(self, recipe: RecipeContext, names: Sequence[str]) -> dict[str, str]:
        if not names:
            return {}
        key = cache_key(self._model, recipe, names)
        cached = self._cache.get(key)
        if cached is not None:
            return cached

        if self._budget_left <= 0:
            return {}  # budget spent: heuristic now, classified on a later import

        started = self._clock()
        roles = self._ask(recipe, names)
        self._budget_left -= self._clock() - started
        if roles is None:
            return {}  # failure: heuristic stands, nothing cached -> retried next import
        if set(roles) == set(names):
            # Only complete answers are cached, so a partial one is asked again.
            self._cache.put(key, roles)
        else:
            missing = sorted(set(names) - set(roles))
            _warn(f"LLM answer incomplete (missing: {', '.join(missing)}), not cached.")
        return roles

    def _ask(self, recipe: RecipeContext, names: Sequence[str]) -> dict[str, str] | None:
        import anthropic  # noqa: PLC0415 -- only needed when a key is configured

        try:
            response = self._client.beta.messages.create(
                model=self._model,
                max_tokens=4096,
                system=_SYSTEM_PROMPT,
                messages=[{"role": "user", "content": build_prompt(recipe, names)}],
                output_config={
                    "effort": "low",
                    "format": {"type": "json_schema", "schema": _OUTPUT_SCHEMA},
                },
                betas=["server-side-fallback-2026-07-01"],
                fallbacks="default",
            )
        except anthropic.APIError as exc:
            _warn(f"LLM role classification failed ({type(exc).__name__}): {exc}")
            return None

        if response.stop_reason != "end_turn":
            _warn(f"LLM role classification without result (stop_reason={response.stop_reason}).")
            return None

        text = next((b.text for b in response.content if b.type == "text"), "")
        try:
            return parse_roles(text, names)
        except (json.JSONDecodeError, AttributeError, TypeError) as exc:
            _warn(f"LLM answer not readable: {exc}")
            return None


# ─── Wiring ───────────────────────────────────────────────────────────────────


def default_role_classifier(
    db_path: str | None,
    env: Mapping[str, str] | None = None,
) -> RoleClassifier | None:
    """Create the Claude classifier if configured, else return None.

    Never raises: a missing key, ``DAOLICIOUS_LLM_ROLES=off`` or a missing
    ``anthropic`` package all mean "heuristic only".
    """
    environ = os.environ if env is None else env
    if environ.get("DAOLICIOUS_LLM_ROLES", "").strip().lower() in {"off", "0", "false", "no"}:
        return None
    api_key = environ.get("ANTHROPIC_API_KEY", "").strip()
    if not api_key:
        return None
    try:
        import anthropic  # noqa: PLC0415 -- optional at runtime
    except ImportError:
        _warn("ANTHROPIC_API_KEY set, but package 'anthropic' is missing; heuristic only.")
        return None

    cache_path = environ.get("DAOLICIOUS_LLM_CACHE") or str(
        Path(db_path or "data/recipes.db").parent / _CACHE_FILE_NAME
    )
    client = anthropic.Anthropic(
        api_key=api_key, timeout=_REQUEST_TIMEOUT_S, max_retries=_MAX_RETRIES
    )
    model = environ.get("DAOLICIOUS_LLM_MODEL", "").strip() or DEFAULT_MODEL
    try:
        budget = float(environ.get("DAOLICIOUS_LLM_BUDGET_S", "") or DEFAULT_TIME_BUDGET_S)
    except ValueError:
        budget = DEFAULT_TIME_BUDGET_S
    return ClaudeRoleClassifier(client, RoleCache(cache_path), model=model, time_budget_s=budget)


def _warn(message: str) -> None:
    _log.warning(message)
