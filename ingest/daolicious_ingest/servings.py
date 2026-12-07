"""servings.py -- How many portions a recipe makes, and filling it in for older rows.

The app scales amounts to the people cooked for (docs/plans/portions.md): factor =
people / servings. That needs the recipe's own number of portions, read once at
ingest from schema.org ``recipeYield`` (or the draft) and stored in ``recipes.servings``.

Only counts of portions or people are kept. A yield in pieces ("12 Stück", "1 Blech",
"1 Kuchen") is not a number of portions: scaling a cake by people would be wrong,
so it stays unknown (NULL) and the app shows the recipe's own amounts.

Older rows were imported before the column existed. ``backfill`` reads the yield of
a few of them per run from their web page (polite: robots.txt of the scrapers, a pause
between pages, a time budget per run, each row read once). It runs after the startup
re-rating, and only on a start where there was nothing to re-rate (ADR 0019 addendum).
"""

from __future__ import annotations

import re
import sqlite3
import time
from collections.abc import Callable
from typing import Any

#: Largest plausible number of portions; anything above is a misread (e.g. grams).
MAX_SERVINGS = 50

#: Rows the backfill tries per run (each one is a page fetch with rate limit).
BACKFILL_LIMIT = 30

#: Seconds one run may spend on the backfill, so an import queued behind it waits little.
BUDGET_SECONDS = 45.0

#: Seconds between two page fetches of the backfill (polite to the source sites).
PAUSE_SECONDS = 2.0

#: ``ingest_meta`` key prefix: a row whose yield could not be read is not tried again.
_TRIED_PREFIX = "servings_tried:"

# A yield in these units is a count of pieces, not of portions. Words that end German
# compounds ("Backblech", "Springform", "Rührkuchen") match as suffixes.
_PIECES = re.compile(
    r"\b(st(ü|ue)ck|stk|pieces?|items?|jars?|cookies?|kekse?|muffins?|scheiben|slices?|"
    r"liter|l|ml|g|kg|loaf|loaves|cake|tray|pan)\b"
    r"|\w*(blech|bleche|form|formen|kuchen|torte|torten|brot|br(ö|oe)tchen|glas|gl(ä|ae)ser)\b",
    re.IGNORECASE,
)
_PORTIONS = re.compile(r"(portion|person|pers\.|serving|porci|raci)", re.IGNORECASE)
# Sizes ("26 cm") are never the number of portions.
_SIZE = re.compile(r"\d+(?:[.,]\d+)?\s*(cm|mm|zoll|inch|in\.|\")", re.IGNORECASE)
_NUMBER = re.compile(r"\d+")
# "Für 4 Personen", "4 Portionen", "serves 4": the number next to the portion word.
_NEAR_PORTIONS = re.compile(
    r"(\d+)\s*(?:-\s*\d+\s*)?(?:portion|person|pers\.|serving|porci|raci)"
    r"|(?:portion\w*|person\w*|serves|servings?|raciones?|porciones?)\D{0,3}(\d+)",
    re.IGNORECASE,
)


def parse_servings(value: Any) -> int | None:  # noqa: ANN401 -- JSON-LD gives str, int or list
    """Portions from a yield value: ``"4 Portionen"`` -> 4, ``"12 Stück"`` -> None.

    A range ("4-6 Portionen") counts by its first number. Lists (JSON-LD often has
    ``["4", "4 Portionen"]``) use the first entry that gives a number, unless one entry
    names pieces ("12 Stück" next to "12").
    """
    if isinstance(value, bool) or value is None:
        return None
    if isinstance(value, int | float):
        return _plausible(int(value))
    if isinstance(value, list | tuple):
        return _from_list(value)
    return _from_text(str(value).strip())


def _plausible(number: int) -> int | None:
    return number if 1 <= number <= MAX_SERVINGS else None


def _is_pieces(text: str) -> bool:
    """ "12 Stück" or "1 Blech" is pieces; "4 Portionen à 250 g" is portions."""
    return bool(_PIECES.search(text)) and not _PORTIONS.search(text)


def _from_list(values: list[Any] | tuple[Any, ...]) -> int | None:
    if any(isinstance(v, str) and _is_pieces(v) for v in values):
        return None
    parsed = (parse_servings(v) for v in values)
    return next((p for p in parsed if p is not None), None)


def _from_text(text: str) -> int | None:
    if not text or _is_pieces(text):
        return None
    text = _SIZE.sub(" ", text)
    near = _NEAR_PORTIONS.search(text)
    if near is not None:
        return _plausible(int(near.group(1) or near.group(2)))
    match = _NUMBER.search(text)
    return _plausible(int(match.group())) if match is not None else None


def servings_from_scraper(scraper: Any) -> int | None:  # noqa: ANN401 -- duck-typed scraper
    """Portions from a recipe-scrapers object: raw schema.org yield, else ``yields()``.

    The raw value is preferred because ``yields()`` turns "12 Stück" into "12 servings".
    """
    schema = getattr(scraper, "schema", None)
    data = getattr(schema, "data", None)
    if isinstance(data, dict):
        raw = data.get("recipeYield") or data.get("yield")
        if raw:
            return parse_servings(raw)
    getter = getattr(scraper, "yields", None)
    if not callable(getter):
        return None
    try:
        return parse_servings(getter())
    except Exception:  # recipe-scrapers raises many kinds for missing fields
        return None


def missing_ids(conn: sqlite3.Connection, limit: int = BACKFILL_LIMIT) -> list[tuple[str, str]]:
    """(id, url) of web rows without servings that were not tried yet."""
    rows = conn.execute(
        "SELECT r.id, r.source_url FROM recipes r LEFT JOIN ingest_meta m ON m.key = ? || r.id "
        "WHERE r.servings IS NULL AND m.key IS NULL "
        "AND (r.origin IN ('chefkoch', 'web') OR (r.origin IS NULL AND r.source_url LIKE 'http%')) "
        "ORDER BY r.id LIMIT ?",
        (_TRIED_PREFIX, limit),
    ).fetchall()
    return [(str(r[0]), str(r[1])) for r in rows]


def _is_transient(exc: BaseException) -> bool:
    """Offline, DNS, timeout or a busy server: worth another try on a later start.

    A page that answered (404, no recipe, robots.txt says no) is final.
    """
    code = getattr(exc, "code", None)
    if not isinstance(code, int):
        code = getattr(getattr(exc, "response", None), "status_code", None)
    if isinstance(code, int):
        return code == 429 or code >= 500  # noqa: PLR2004 -- HTTP status codes
    return isinstance(exc, OSError)


def backfill(  # noqa: PLR0913 -- keyword-only injection points
    conn: sqlite3.Connection,
    scrape: Callable[[str], dict[str, Any]],
    *,
    limit: int = BACKFILL_LIMIT,
    skip: Callable[[str], bool] | None = None,
    pause: Callable[[], None] | None = None,
    budget_seconds: float | None = None,
    clock: Callable[[], float] = time.monotonic,
) -> int:
    """Read the yield of up to *limit* older web rows; returns how many got servings.

    A row is marked once its page answered, with or without a yield, or is gone, so it is
    fetched once and never again. Network trouble (offline, timeout, 5xx) leaves it for a
    later start. Stops when *budget_seconds* are used up. Only the ``servings`` column
    changes: no re-rating, the rest of the row stays as it is.
    """
    deadline = clock() + budget_seconds if budget_seconds is not None else None
    found = 0
    for index, (recipe_id, url) in enumerate(missing_ids(conn, limit)):
        if deadline is not None and clock() >= deadline:
            break
        servings: int | None = None
        if skip is None or not skip(recipe_id):
            if index > 0 and pause is not None:
                pause()  # rate limit between page fetches
            try:
                servings = parse_servings(scrape(url).get("servings"))
            except Exception as exc:  # page gone, robots.txt, no recipe: final unless transient
                if _is_transient(exc):
                    continue
        if servings is not None:
            conn.execute("UPDATE recipes SET servings = ? WHERE id = ?", (servings, recipe_id))
            found += 1
        conn.execute(
            "INSERT OR REPLACE INTO ingest_meta (key, value) VALUES (?, ?)",
            (_TRIED_PREFIX + recipe_id, "1"),
        )
        conn.commit()  # per row: a stopped machine resumes where it left off
    return found
