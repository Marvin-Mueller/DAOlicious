"""page_backfill.py -- Read a few older web recipes' pages once to fill a column they lack.

Rows imported before a column existed (``servings``, ``source_categories_json``) get it
from their web page, a few per quiet start (ADR 0019 addenda): polite (robots.txt of the
scrapers, a pause between pages, a time budget per run) and each row read once. A row is
marked ``<prefix><id>`` in ``ingest_meta`` once its page answered, with or without the
value, or is gone; network trouble (offline, timeout, 429/5xx) leaves it for a later start.
"""

from __future__ import annotations

import sqlite3
import time
from collections.abc import Callable
from dataclasses import dataclass
from typing import Any

#: Rows a backfill tries per run (each one is a page fetch with rate limit).
LIMIT = 30

#: Seconds all page backfills of one start may spend, so a queued import waits little.
BUDGET_SECONDS = 45.0

#: Seconds between two page fetches (polite to the source sites).
PAUSE_SECONDS = 2.0

#: Web rows: scraped from a portal or any recipe page, never photo, text or social.
WEB_ROWS = "(r.origin IN ('chefkoch', 'web') OR (r.origin IS NULL AND r.source_url LIKE 'http%'))"

#: Stores what a page gave for a row; returns True when the row got its value.
Apply = Callable[[sqlite3.Connection, str, dict[str, Any]], bool]


def is_transient(exc: BaseException) -> bool:
    """Offline, DNS, timeout or a busy server: worth another try on a later start.

    A page that answered (404, no recipe, robots.txt says no) is final.
    """
    code = getattr(exc, "code", None)
    if not isinstance(code, int):
        code = getattr(getattr(exc, "response", None), "status_code", None)
    if isinstance(code, int):
        return code == 429 or code >= 500  # noqa: PLR2004 -- HTTP status codes
    return isinstance(exc, OSError)


@dataclass(frozen=True)
class PageBackfill:
    """Fill *column* of older web rows from their page; *apply* stores what a page gave."""

    column: str
    tried_prefix: str
    apply: Apply

    def missing_ids(self, conn: sqlite3.Connection, limit: int = LIMIT) -> list[tuple[str, str]]:
        """(id, url) of web rows whose column is NULL and that were not tried yet."""
        rows = conn.execute(
            "SELECT r.id, r.source_url FROM recipes r "
            "LEFT JOIN ingest_meta m ON m.key = ? || r.id "
            f"WHERE r.{self.column} IS NULL AND m.key IS NULL AND {WEB_ROWS} "
            "ORDER BY r.id LIMIT ?",
            (self.tried_prefix, limit),
        ).fetchall()
        return [(str(r[0]), str(r[1])) for r in rows]

    def backfill(  # noqa: PLR0913 -- keyword-only injection points
        self,
        conn: sqlite3.Connection,
        scrape: Callable[[str], dict[str, Any]],
        *,
        limit: int = LIMIT,
        skip: Callable[[str], bool] | None = None,
        pause: Callable[[], None] | None = None,
        budget_seconds: float | None = None,
        clock: Callable[[], float] = time.monotonic,
    ) -> int:
        """Fetch the page of up to *limit* rows and apply it; returns how many got the value.

        Stops when *budget_seconds* are used up. Commits per row, so a stopped machine
        resumes where it left off.
        """
        deadline = clock() + budget_seconds if budget_seconds is not None else None
        found = 0
        for index, (recipe_id, url) in enumerate(self.missing_ids(conn, limit)):
            if deadline is not None and clock() >= deadline:
                break
            page: dict[str, Any] = {}
            if skip is None or not skip(recipe_id):
                if index > 0 and pause is not None:
                    pause()  # rate limit between page fetches
                try:
                    page = scrape(url)
                except Exception as exc:  # gone, robots.txt, no recipe: final unless transient
                    if is_transient(exc):
                        continue
            if page and self.apply(conn, recipe_id, page):
                found += 1
            conn.execute(
                "INSERT OR REPLACE INTO ingest_meta (key, value) VALUES (?, ?)",
                (self.tried_prefix + recipe_id, "1"),
            )
            conn.commit()
        return found
