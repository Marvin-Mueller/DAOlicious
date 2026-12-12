"""refresh.py -- Refresh every stored recipe: fetch web recipes again, re-rate the rest.

Web recipes are imported again from their source URL (rate-limited); recipes from
photos, text, posts or edits are re-rated from their stored lines.
"""

from __future__ import annotations

import sqlite3
from collections.abc import Callable
from pathlib import Path
from typing import Any

from daolicious_ingest import translate_recipes as translation
from daolicious_ingest.households import members, set_members
from daolicious_ingest.importer import ImportResult, _ok_result, import_many
from daolicious_ingest.scrape_web import (
    is_social_url,
    validate_recipe_url,
)
from daolicious_ingest.trash import deleted_recipe_ids
from daolicious_ingest.write_db import connect, create_schema


def is_refreshable_url(url: str) -> bool:
    """True when *url* can be fetched again: a public http(s) recipe page that is
    not an Instagram/TikTok post (those are never scraped)."""
    try:
        validate_recipe_url(url)
    except ValueError:
        return False
    return not is_social_url(url)


# ---------------------------------------------------------------------------
# Public API: read_source_urls
# ---------------------------------------------------------------------------


def read_source_urls(db_path: str) -> list[str]:
    """Return all ``source_url`` values stored in the recipes table.

    Safe to call on a non-existent or empty database — both cases return an
    empty list rather than raising.

    Parameters
    ----------
    db_path:
        Path to the SQLite database file.  Need not exist.

    Returns
    -------
    list[str]
        All stored ``source_url`` values, in arbitrary order.
        Returns ``[]`` when the file does not exist, the schema has not been
        created yet, or the table is empty.
    """
    if not Path(db_path).exists():
        return []

    conn = connect(db_path)
    try:
        # Rows from photos, text, social posts or edits are re-rated from their
        # stored lines (import_draft.stored_drafts), never fetched again.
        rows = conn.execute(
            "SELECT id, source_url FROM recipes"
            " WHERE origin IS NULL OR origin IN ('chefkoch', 'web')"
        ).fetchall()
    except sqlite3.OperationalError:
        try:  # older table without the origin column
            rows = conn.execute("SELECT id, source_url FROM recipes").fetchall()
        except sqlite3.OperationalError:
            return []  # table does not exist yet
    finally:
        conn.close()

    # Recipes in the household's trash are not fetched again (ADR 0013).
    deleted = deleted_recipe_ids(db_path)
    return [url for rid, url in rows if rid not in deleted]


# ---------------------------------------------------------------------------
# Public API: refresh_all
# ---------------------------------------------------------------------------


def refresh_all(  # noqa: PLR0913 -- injection parameters mirror import_many intentionally
    *,
    db_path: str,
    now_fn: Callable[[], str],
    scrape_fn: Callable[[str], dict[str, Any]] | None = None,
    score_fn: Callable[[dict[str, Any]], dict[str, Any]] | None = None,
    delay_s: float = 2.0,
    delay_fn: Callable[[float], None] | None = None,
    progress_fn: Callable[[int, int, str], None] | None = None,
    translator: translation.RecipeTranslator | None = None,
) -> list[ImportResult]:
    """Re-import every refreshable recipe that is already stored in the database.

    Reads all ``source_url`` values from the DB and partitions them:

    - **Refreshable**: a recipe web page (``is_refreshable_url``) — re-imported
      via :func:`import_many`.
    - **Non-refreshable**: anything else (e.g. ``"manual"`` or hand-crafted
      demo recipes) — returned immediately as ``status="skipped"`` entries.
      These are *not* counted as errors and do not affect the exit code.

    This keeps the refresh logic DRY — it is *exactly* ``read_source_urls``
    + partition + ``import_many`` with no duplicated pipeline code.

    Parameters
    ----------
    db_path:
        Path to the SQLite database.
    now_fn:
        Callable returning the current UTC timestamp as ISO-8601.
        Always injected; never generated internally (determinism).
    scrape_fn:
        Injectable scrape function forwarded to :func:`import_many`.
    score_fn:
        Injectable score function forwarded to :func:`import_many`.
    delay_s:
        Seconds to wait between requests.  Default 2.0 s.
    delay_fn:
        Injectable sleep function forwarded to :func:`import_many`.
    progress_fn:
        Optional progress callback forwarded to :func:`import_many`.
    translator:
        Shared by all re-imports, then fills missing translations of all recipes.

    Returns
    -------
    list[ImportResult]
        One entry per URL in the DB.  Skipped entries have
        ``status="skipped"``; successfully refreshed entries have
        ``status="ok"``; fetch/score errors have ``status="error"``.
        Returns an empty list when the DB is empty or does not exist.
    """
    urls = read_source_urls(db_path)
    owners_before = _owners_by_url(db_path)
    rerated = _rerate_stored_drafts(db_path, now_fn, score_fn)
    effective_translator = translation.resolve(translator, db_path)

    refreshable: list[str] = []
    skipped: list[ImportResult] = []

    for url in urls:
        if is_refreshable_url(url):
            refreshable.append(url)
        else:
            skipped.append(
                ImportResult(
                    url=url,
                    status="skipped",
                    message="Not a recipe web page - skipped",
                )
            )

    imported = []
    if refreshable:
        imported = import_many(
            refreshable,
            db_path=db_path,
            now_fn=now_fn,
            scrape_fn=scrape_fn,
            score_fn=score_fn,
            delay_s=delay_s,
            delay_fn=delay_fn,
            progress_fn=progress_fn,
            translator=effective_translator,
            household=None,  # re-storing changes how it is rated, not who has it
        )
        _carry_owners(db_path, imported, owners_before, now_fn())

    if effective_translator is not None:
        translation.translate_all(db_path, effective_translator)

    return rerated + skipped + imported


def _rerate_stored_drafts(
    db_path: str,
    now_fn: Callable[[], str],
    score_fn: Callable[[dict[str, Any]], dict[str, Any]] | None,
) -> list[ImportResult]:
    """Re-rate recipes from photos, text, posts or edits from their stored lines."""
    from daolicious_ingest.import_draft import import_draft, stored_drafts  # noqa: PLC0415 -- cycle

    results: list[ImportResult] = []
    for url, draft in stored_drafts(db_path):
        try:
            enriched = import_draft(
                draft,
                db_path=db_path,
                ingested_at=now_fn(),
                draft_name="",
                score_fn=score_fn,
                translate=False,
                household=None,
            )
            results.append(_ok_result(url, enriched))
        except Exception as exc:  # one broken row must not stop the refresh
            results.append(ImportResult(url=url, status="error", code="failed", message=str(exc)))
    return results


def _owners_by_url(db_path: str) -> dict[str, tuple[str, set[str]]]:
    """Source URL -> (stored id, households that have it), read before the refresh."""
    if not Path(db_path).exists():
        return {}
    conn = connect(db_path)
    try:
        create_schema(conn)
        conn.commit()
        # Only web imports: an own recipe may carry the same page as its source link.
        rows = conn.execute(
            "SELECT source_url, id FROM recipes"
            " WHERE origin IS NULL OR origin IN ('chefkoch', 'web')"
        ).fetchall()
        return {str(url): (str(rid), members(conn, str(rid))) for url, rid in rows}
    finally:
        conn.close()


def _carry_owners(
    db_path: str,
    imported: list[ImportResult],
    owners_before: dict[str, tuple[str, set[str]]],
    now: str,
) -> None:
    """A re-import that stored a recipe under a new id (the canonical URL changed) keeps its
    households: the new row belongs to exactly the households of the old one (ADR 0036)."""
    moved = [
        (result["id"], owners_before[result["url"]][1])
        for result in imported
        if result["status"] == "ok"
        and result["url"] in owners_before
        and result.get("id") != owners_before[result["url"]][0]
        and owners_before[result["url"]][1]
    ]
    if not moved:
        return
    conn = connect(db_path)
    try:
        known = {rid for rid, _ in owners_before.values()}
        for new_id, households in moved:
            # A row the refresh created belongs to exactly the old households (not to household
            # one by the backfill of a later create_schema); a row that existed keeps its own.
            kept = members(conn, new_id) if new_id in known else set()
            set_members(conn, new_id, households | kept, now)
        conn.commit()
    finally:
        conn.close()
