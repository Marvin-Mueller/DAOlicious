"""servings.py -- How many portions a recipe makes, and filling it in for older rows.

The app scales amounts to the people cooked for (docs/plans/portions.md): factor =
people / servings. That needs the recipe's own number of portions, read once at
ingest from schema.org ``recipeYield`` (or the draft) and stored in ``recipes.servings``.

Only counts of portions or people are kept. A yield in pieces ("12 Stück", "1 Blech",
"1 Kuchen") is not a number of portions: scaling a cake by people would be wrong,
so it stays unknown (NULL) and the app shows the recipe's own amounts.

Older rows were imported before the column existed. ``backfill`` reads the yield of
a few of them per run from their web page (polite: robots.txt and rate limit of the
scrapers, a bounded number per run, each row tried once).
"""

from __future__ import annotations

import re
import sqlite3
from collections.abc import Callable
from typing import Any

#: Largest plausible number of portions; anything above is a misread (e.g. grams).
MAX_SERVINGS = 50

#: Rows the backfill tries per run (each one is a page fetch with rate limit).
BACKFILL_LIMIT = 30

#: Seconds between two page fetches of the backfill (polite to the source sites).
PAUSE_SECONDS = 2.0

#: ``ingest_meta`` key prefix: a row whose yield could not be read is not tried again.
_TRIED_PREFIX = "servings_tried:"

# A yield in these units is a count of pieces, not of portions.
_PIECES = re.compile(
    r"\b(st(ü|ue)ck|stk|pieces?|items?|blech|bleche|form|formen|kuchen|torten?|brot|"
    r"br(ö|oe)tchen|gl(ä|ae)s(er)?|jars?|cookies?|kekse?|muffins?|scheiben|slices?|"
    r"liter|l|ml|g|kg|loaf|loaves|cake|tray|pan)\b",
    re.IGNORECASE,
)
_PORTIONS = re.compile(r"(portion|person|pers\.|serving|porci|raci)", re.IGNORECASE)
_NUMBER = re.compile(r"\d+")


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
    match = _NUMBER.search(text)
    if not text or _is_pieces(text) or match is None:
        return None
    return _plausible(int(match.group()))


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


def backfill(
    conn: sqlite3.Connection,
    scrape: Callable[[str], dict[str, Any]],
    *,
    limit: int = BACKFILL_LIMIT,
    skip: Callable[[str], bool] | None = None,
    pause: Callable[[], None] | None = None,
) -> int:
    """Read the yield of up to *limit* older web rows; returns how many got servings.

    Every tried row is marked, found or not, so a page without a yield (or one that is
    gone) is fetched once and never again. Only the ``servings`` column changes: no
    re-rating, the rest of the row stays as it is.
    """
    found = 0
    for index, (recipe_id, url) in enumerate(missing_ids(conn, limit)):
        servings: int | None = None
        if skip is None or not skip(recipe_id):
            if index > 0 and pause is not None:
                pause()  # rate limit between page fetches
            try:
                servings = parse_servings(scrape(url).get("servings"))
            except Exception:  # offline, robots.txt, page gone: try once, then leave it
                servings = None
        if servings is not None:
            conn.execute("UPDATE recipes SET servings = ? WHERE id = ?", (servings, recipe_id))
            found += 1
        conn.execute(
            "INSERT OR REPLACE INTO ingest_meta (key, value) VALUES (?, ?)",
            (_TRIED_PREFIX + recipe_id, "1"),
        )
        conn.commit()  # per row: a stopped machine resumes where it left off
    return found
