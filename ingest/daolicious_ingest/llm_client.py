"""Shared plumbing for the optional Claude calls of the ingest (roles, translations).

Ingest only: the runtime never calls an LLM (CLAUDE.md). Everything here degrades
quietly: a missing key, a missing ``anthropic`` package, an API error or a broken
cache file only log a warning, and the caller falls back to its heuristic.
"""

from __future__ import annotations

import importlib.util
import os
import sqlite3
import time
from collections.abc import Callable, Mapping
from dataclasses import dataclass
from functools import cached_property
from pathlib import Path
from typing import TYPE_CHECKING, Any

from daolicious_ingest.logs import get_logger

if TYPE_CHECKING:
    import anthropic

_log = get_logger(__name__)

_OFF_VALUES = {"off", "0", "false", "no"}


def warn(message: str) -> None:
    """Log a warning of the LLM helpers (never raises)."""
    _log.warning(message)


# ─── Cache ────────────────────────────────────────────────────────────────────


class SqliteAnswerCache:
    """Tiny SQLite key/value store for LLM answers, in its own file next to the DB.

    Kept out of recipes.db so the runtime database stays a pure read model and the
    cache survives a rebuilt recipe DB. Every cache problem is logged and ignored.
    """

    def __init__(self, path: str, table: str, column: str) -> None:
        self._path = path
        self._table = table
        self._column = column

    def _connect(self) -> sqlite3.Connection:
        Path(self._path).parent.mkdir(parents=True, exist_ok=True)
        conn = sqlite3.connect(self._path)
        conn.execute(
            f"CREATE TABLE IF NOT EXISTS {self._table}"
            f" (key TEXT PRIMARY KEY, {self._column} TEXT NOT NULL)"
        )
        return conn

    def _get_text[T](self, key: str, parse: Callable[[str], T | None]) -> T | None:
        """The stored answer parsed with ``parse``; None on a miss or any cache problem."""
        try:
            conn = self._connect()
            try:
                row = conn.execute(
                    f"SELECT {self._column} FROM {self._table} WHERE key = ?",
                    (key,),
                ).fetchone()
            finally:
                conn.close()
            return None if row is None else parse(row[0])
        except (sqlite3.Error, OSError, ValueError, AttributeError) as exc:
            warn(f"Cache not readable, ignored: {exc}")
            return None

    def _put_text(self, key: str, value: str) -> None:
        """Store an answer; a cache problem is reported and otherwise ignored."""
        try:
            conn = self._connect()
            try:
                conn.execute(
                    f"INSERT OR REPLACE INTO {self._table} (key, {self._column}) VALUES (?, ?)",
                    (key, value),
                )
                conn.commit()
            finally:
                conn.close()
        except (sqlite3.Error, OSError) as exc:
            warn(f"Cache not writable, answer not stored: {exc}")


# ─── Client ───────────────────────────────────────────────────────────────────


class BudgetedClaude[C]:
    """Base of the Claude helpers: client, cache, model and a time budget per run."""

    def __init__(
        self,
        client: anthropic.Anthropic,
        cache: C,
        model: str,
        time_budget_s: float,
        clock: Callable[[], float] = time.monotonic,
    ) -> None:
        self._client = client
        self._cache = cache
        self._model = model
        self._budget_left = time_budget_s
        self._clock = clock

    @property
    def budget_spent(self) -> bool:
        """True once the time budget is used up: what is left waits for a later run."""
        return self._budget_left <= 0

    def _ask_json(
        self, *, what: str, system: str, prompt: str, schema: dict[str, Any], max_tokens: int
    ) -> str | None:
        """One structured request; the answer text, or None (logged) on any failure."""
        import anthropic  # noqa: PLC0415 -- heavy, see LazyClaude

        try:
            response = self._client.beta.messages.create(
                model=self._model,
                max_tokens=max_tokens,
                system=system,
                messages=[{"role": "user", "content": prompt}],
                output_config={
                    "effort": "low",
                    "format": {"type": "json_schema", "schema": schema},
                },
                betas=["server-side-fallback-2026-07-01"],
                fallbacks="default",
            )
        except anthropic.APIError as exc:
            warn(f"{what} failed ({type(exc).__name__}): {exc}")
            return None

        if response.stop_reason != "end_turn":
            warn(f"{what} without result (stop_reason={response.stop_reason}).")
            return None
        return next((b.text for b in response.content if b.type == "text"), "")


# ─── Configuration ────────────────────────────────────────────────────────────


class LazyClaude:
    """The part of ``anthropic.Anthropic`` the helpers use, created at the first request.

    The package takes about 60 MB. Most jobs find every answer in the cache, and they run
    next to the web app on a small machine (ADR 0003).
    """

    def __init__(self, *, api_key: str, timeout: float, max_retries: int) -> None:
        self._api_key = api_key
        self._timeout = timeout
        self._max_retries = max_retries

    @cached_property
    def beta(self) -> Any:  # noqa: ANN401 -- anthropic's own type, only known once loaded
        import anthropic  # noqa: PLC0415 -- see the class

        return anthropic.Anthropic(
            api_key=self._api_key, timeout=self._timeout, max_retries=self._max_retries
        ).beta


@dataclass(frozen=True)
class ClaudeSetup:
    """What a Claude helper needs, read from the environment."""

    client: Any
    cache_path: str
    model: str
    time_budget_s: float


@dataclass(frozen=True)
class ClaudeOptions:
    """Environment names and defaults of one Claude helper.

    ``switch`` turns it off (``off``, ``0``, ``false``, ``no``); ``prefix`` names
    ``<prefix>_CACHE``, ``<prefix>_MODEL`` and ``<prefix>_BUDGET_S``.
    """

    switch: str
    prefix: str
    cache_file_name: str
    default_model: str
    default_budget_s: float
    timeout_s: float
    max_retries: int
    without_package: str


def setup_from_env(
    environ: Mapping[str, str] | None, db_path: str | None, options: ClaudeOptions
) -> ClaudeSetup | None:
    """Read the Claude settings, or None when the helper is off or not configured.

    Never raises: a missing key, the switch set to off or a missing ``anthropic``
    package all mean "no LLM".
    """
    env = os.environ if environ is None else environ
    if env.get(options.switch, "").strip().lower() in _OFF_VALUES:
        return None
    api_key = env.get("ANTHROPIC_API_KEY", "").strip()
    if not api_key:
        return None
    if importlib.util.find_spec("anthropic") is None:
        warn(
            f"ANTHROPIC_API_KEY set, but package 'anthropic' is missing; {options.without_package}."
        )
        return None

    cache_path = env.get(f"{options.prefix}_CACHE") or str(
        Path(db_path or "data/recipes.db").parent / options.cache_file_name
    )
    client = LazyClaude(api_key=api_key, timeout=options.timeout_s, max_retries=options.max_retries)
    model = env.get(f"{options.prefix}_MODEL", "").strip() or options.default_model
    try:
        budget = float(env.get(f"{options.prefix}_BUDGET_S", "") or options.default_budget_s)
    except ValueError:
        budget = options.default_budget_s
    return ClaudeSetup(client, cache_path, model, budget)
