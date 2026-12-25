"""rerate.py -- Bring stored ratings up to date after an update, without fetching.

The web app runs this once after every start (``ReevaluateOnStartup``). It re-rates
only the rows whose ``rules_stamp`` differs from the installed rules
(``rules_stamp.current_stamp``), so a start without a rating-relevant change costs a
SQL query and nothing else.

Re-rating works from the stored recipe lines, as for photo and text recipes: no web
page is fetched again, images, origin, categories and the first import time stay.
Scanned products and label photos follow the same way (``product_rerate.py``).
The only fetching is the page backfill
(``page_backfill.py``, ADR 0019 addenda): on a start with nothing to re-rate, a few older
web recipes get their number of portions and their portal categories within a 45 s budget
(a row that got categories is re-rated on the next start). Costs stay low:
  - the C# scorer starts once per batch, not once per recipe;
  - structural roles come from the LLM role cache; Claude is asked only about
    borderline ingredients it has never seen (with the usual time budget);
  - missing translations are filled at most once per new stamp, so a failing
    translation is not retried on every start (the cache keeps finished ones).

CLI::

    python -m daolicious_ingest.rerate --db data/recipes.db

Prints ``Progress: i/n <id>`` lines and ``Summary: N refreshed, 0 skipped, K failed.``
like ``import_recipes --refresh-all``, so the web app reads both the same way.
"""

from __future__ import annotations

import argparse
import json
import sqlite3
import sys
import time
from collections.abc import Callable, Sequence
from dataclasses import dataclass
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from daolicious_ingest import (
    categories_backfill,
    coverage,
    homemade,
    image_tones,
    journey,
    page_backfill,
    product_rerate,
    servings,
    variant_refresh,
)
from daolicious_ingest import translate_recipes as translation
from daolicious_ingest.llm_role import RoleClassifier, default_role_classifier
from daolicious_ingest.logs import get_logger
from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.rules_stamp import current_stamp
from daolicious_ingest.score_bridge import score_each, score_recipes
from daolicious_ingest.scrape_web import scrape_any
from daolicious_ingest.trash import deleted_recipe_ids
from daolicious_ingest.write_db import connect, create_schema, upsert_recipe

_log = get_logger(__name__)

ScoreMany = Callable[[list[dict[str, Any]]], list[dict[str, Any]]]

_TIME_KEYS = ("prep_time_minutes", "cook_time_minutes", "rest_time_minutes", "total_time_minutes")
_COLUMNS = (
    "id, title, source_url, ingredients_json, instructions_json, origin, image_path, tags_json, "
    "servings, step_media_json, source_categories_json, " + ", ".join(_TIME_KEYS)
)
_TRANSLATIONS_KEY = "translations_stamp"
#: ``ingest_meta`` key prefix: a row that failed to re-rate under a stamp is not retried
#: (nor reported again) until the stamp changes.
_FAILED_PREFIX = "rerate_failed:"
BATCH_SIZE = 25


@dataclass(frozen=True)
class RerateSummary:
    """What one run did."""

    rerated: int
    failed: int
    translated: int
    #: Scanned products and label photos (product_rerate.py), apart from the recipes.
    products: int = 0


def stale_ids(conn: sqlite3.Connection, stamp: str) -> list[str]:
    """Ids of rows rated with other rules than *stamp* (or before stamps existed).

    Rows that already failed under *stamp* are left out: they are retried only after
    the next rule change, so a broken row is not reported as failed on every start.
    """
    rows = conn.execute(
        "SELECT r.id FROM recipes r LEFT JOIN ingest_meta m ON m.key = ? || r.id "
        "WHERE (r.rules_stamp IS NULL OR r.rules_stamp <> ?) "
        "AND (m.value IS NULL OR m.value <> ?) ORDER BY r.id",
        (_FAILED_PREFIX, stamp, stamp),
    ).fetchall()
    return [str(r[0]) for r in rows]


def _forget_old_failures(conn: sqlite3.Connection, stamp: str) -> None:
    """Drop failure markers of earlier stamps: those rows get a new attempt."""
    conn.execute(
        "DELETE FROM ingest_meta WHERE key LIKE ? AND value <> ?",
        (_FAILED_PREFIX + "%", stamp),
    )


def _mark_failed(conn: sqlite3.Connection, recipe_id: str, stamp: str, reason: object) -> None:
    _warn(f"{recipe_id}: {reason}")
    conn.execute(
        "INSERT OR REPLACE INTO ingest_meta (key, value) VALUES (?, ?)",
        (_FAILED_PREFIX + recipe_id, stamp),
    )


def _stored(conn: sqlite3.Connection, recipe_id: str) -> dict[str, Any] | None:
    conn.row_factory = sqlite3.Row
    try:
        row = conn.execute(f"SELECT {_COLUMNS} FROM recipes WHERE id = ?", (recipe_id,)).fetchone()
    finally:
        conn.row_factory = None
    return dict(row) if row is not None else None


def _scorer_input(row: dict[str, Any], classifier: RoleClassifier | None) -> dict[str, Any]:
    """Rebuild the scorer input from the stored lines (same path as an import)."""
    lines = [
        str(item.get("raw", "")).strip()
        for item in json.loads(row["ingredients_json"] or "[]")
        if isinstance(item, dict)
    ]
    lines = [line for line in lines if line]
    title = str(row["title"] or "").strip()
    if not title or not lines:
        raise ValueError("Stored recipe has no title or no ingredient lines.")
    raw = {
        "title": title,
        "source_url": row["source_url"],
        "ingredients": lines,
        "instructions": json.loads(row["instructions_json"] or "[]"),
        **{key: row[key] for key in _TIME_KEYS},
        # The scorer needs the portions for the dose per serving (ADR 0028).
        "servings": row["servings"],
        # The portal's categories settle a generic cut's species like at the import.
        "source_categories": json.loads(row["source_categories_json"] or "[]"),
    }
    return build_recipe_dict(str(row["source_url"]), str(row["id"]), raw, classifier)


def _merge(row: dict[str, Any], scorer_in: dict[str, Any], enriched: dict[str, Any]) -> None:
    """Keep what re-rating must not change: identity, text, image, origin, categories."""
    enriched["id"] = row["id"]
    enriched["title"] = row["title"]
    enriched["source_url"] = row["source_url"]
    enriched["origin"] = row["origin"]
    enriched["image_path"] = row["image_path"]
    enriched["servings"] = row["servings"]
    # Same steps, same pictures (docs/features/step-media.md): re-rating never refetches the page.
    if row["step_media_json"] is not None:
        enriched["step_media"] = json.loads(row["step_media_json"])
    enriched.setdefault("instructions", scorer_in["instructions"])
    for key in _TIME_KEYS:
        enriched.setdefault(key, row[key])
    if row["tags_json"] is not None:
        enriched["tags"] = json.loads(row["tags_json"])


def _translate_once(
    db_path: str, stamp: str, translator: translation.RecipeTranslator | None
) -> int:
    """Fill missing translations once per stamp (new language, failed earlier).

    A backfill that runs out of its time budget does not count as done, so the next
    run (every start) continues with the recipes still missing a translation.
    """
    conn = connect(db_path)
    try:
        row = conn.execute(
            "SELECT value FROM ingest_meta WHERE key = ?", (_TRANSLATIONS_KEY,)
        ).fetchone()
        if row is not None and row[0] == stamp:
            return 0
    finally:
        conn.close()

    effective = translation.resolve(translator, db_path)
    translated = translation.translate_all(db_path, effective) if effective is not None else 0
    if getattr(effective, "budget_spent", False):
        return translated  # not done yet (e.g. a new language): continue on the next run

    conn = connect(db_path)
    try:
        conn.execute(
            "INSERT OR REPLACE INTO ingest_meta (key, value) VALUES (?, ?)",
            (_TRANSLATIONS_KEY, stamp),
        )
        conn.commit()
    finally:
        conn.close()
    return translated


def rerate_stale(  # noqa: PLR0913 -- all keyword parameters are injection points
    db_path: str,
    *,
    now_fn: Callable[[], str],
    stamp: str | None = None,
    score_many: ScoreMany | None = None,
    role_classifier: RoleClassifier | None = None,
    translator: translation.RecipeTranslator | None = None,
    progress_fn: Callable[[int, int, str], None] | None = None,
    batch_size: int = BATCH_SIZE,
) -> RerateSummary:
    """Re-rate every row whose stamp differs from *stamp* (default: installed rules)."""
    if not Path(db_path).exists():
        return RerateSummary(0, 0, 0)
    effective_stamp = stamp if stamp is not None else current_stamp()
    effective_score = score_many if score_many is not None else score_recipes

    conn = connect(db_path)
    try:
        create_schema(conn)
        # Photos set before schema 15 or outside the import get their colour (cheap, local).
        image_tones.backfill(conn, Path(db_path).parent / "recipe-images")
        _forget_old_failures(conn, effective_stamp)
        conn.commit()
        ids = stale_ids(conn, effective_stamp)
        variants_due = variant_refresh.variants_due(conn, effective_stamp)
        classifier = (
            role_classifier
            if role_classifier is not None
            else default_role_classifier(db_path)
            if ids or variants_due
            else None
        )
        rerated, failed = _rerate_ids(
            conn,
            ids,
            stamp=effective_stamp,
            now_fn=now_fn,
            score_many=effective_score,
            classifier=classifier,
            progress_fn=progress_fn,
            batch_size=batch_size,
        )
        _refresh_variants(conn, effective_stamp, effective_score, classifier)
        _refresh_homemade(conn, db_path, effective_score)
        products = _refresh_products(conn, effective_stamp, effective_score)
    finally:
        conn.close()

    translated = _translate_once(db_path, effective_stamp, translator)
    # Every start passes here: the count is as of the last start or batch URL import.
    coverage.refresh(db_path)
    return RerateSummary(rerated, failed, translated, products)


def _refresh_variants(
    conn: sqlite3.Connection, stamp: str, score_many: ScoreMany, classifier: RoleClassifier | None
) -> None:
    """Written variants (ADR 0034) follow their recipe; a problem there never stops a start."""
    try:
        variant_refresh.refresh_variants(conn, stamp, score_many, classifier)
        conn.commit()
    except (sqlite3.Error, ValueError, TypeError) as exc:
        conn.rollback()
        _warn(f"written variants not refreshed: {exc}")


def _refresh_homemade(conn: sqlite3.Connection, db_path: str, score_many: ScoreMany) -> None:
    """Homemade overlays (ADR 0073) follow re-rated recipes; a problem never stops a start."""
    try:
        homemade.rebuild_all(conn, db_path, score_many)
        conn.commit()
    except (sqlite3.Error, ValueError, TypeError, RuntimeError) as exc:
        conn.rollback()
        _warn(f"homemade overlays not refreshed: {exc}")


def _refresh_products(conn: sqlite3.Connection, stamp: str, score_many: ScoreMany) -> int:
    """Scanned products follow the rules like recipes; a problem there never stops a start."""
    try:
        return product_rerate.rerate_products(conn, stamp, score_many)
    except sqlite3.Error as exc:
        conn.rollback()
        _warn(f"products not re-rated: {exc}")
        return 0


def _rerate_ids(  # noqa: PLR0913 -- internal helper, keyword-only
    conn: sqlite3.Connection,
    ids: Sequence[str],
    *,
    stamp: str,
    now_fn: Callable[[], str],
    score_many: ScoreMany,
    classifier: RoleClassifier | None,
    progress_fn: Callable[[int, int, str], None] | None,
    batch_size: int,
) -> tuple[int, int]:
    rerated = failed = 0
    total = len(ids)
    for start in range(0, total, batch_size):
        batch: list[tuple[dict[str, Any], dict[str, Any]]] = []
        for offset, recipe_id in enumerate(ids[start : start + batch_size], start=start + 1):
            if progress_fn is not None:
                progress_fn(offset, total, recipe_id)
            row = _stored(conn, recipe_id)
            if row is None:
                continue
            try:
                batch.append((row, _scorer_input(row, classifier)))
            except (ValueError, TypeError, json.JSONDecodeError) as exc:
                failed += 1
                _mark_failed(conn, recipe_id, stamp, exc)

        scored = score_each([scorer_in for _, scorer_in in batch], score_many)
        for (row, scorer_in), enriched in zip(batch, scored, strict=True):
            if isinstance(enriched, Exception):
                failed += 1
                _mark_failed(conn, str(row["id"]), stamp, enriched)
                continue
            _merge(row, scorer_in, enriched)
            enriched["rules_stamp"] = stamp
            upsert_recipe(conn, enriched, now_fn())
            rerated += 1
        conn.commit()  # per batch: a stopped machine resumes where it left off
    return rerated, failed


def _warn(message: str) -> None:
    _log.warning(message)


def _backfill_from_pages(db_path: str, clock: Callable[[], float] = time.monotonic) -> None:
    """Fill what a few older web recipes lack from their pages; never fails the run.

    Portions first, then the portal's categories, within one shared time budget
    (page_backfill.py, ADR 0019 addenda).
    """
    if not Path(db_path).exists():
        return
    deleted = deleted_recipe_ids(db_path)
    deadline = clock() + page_backfill.BUDGET_SECONDS
    conn = connect(db_path)
    try:
        create_schema(conn)
        for backfill, done in (
            (servings.backfill, "Servings: {} recipes got their number of portions."),
            (categories_backfill.backfill, "Categories: {} recipes got their portal categories."),
        ):
            found = backfill(
                conn,
                scrape_any,
                skip=lambda rid: rid in deleted,
                pause=lambda: time.sleep(page_backfill.PAUSE_SECONDS),
                budget_seconds=max(0.0, deadline - clock()),
                clock=clock,
            )
            if found:
                print(done.format(found), flush=True)
    except (sqlite3.Error, OSError) as exc:
        _warn(f"page backfill: {exc}")
    finally:
        conn.close()


def _translate_again(conn: sqlite3.Connection) -> None:
    """New texts have no translation yet: let this start fill them in."""
    conn.execute("DELETE FROM ingest_meta WHERE key = ?", (_TRANSLATIONS_KEY,))


def sync_journey(db_path: str, *, now: str, score_many: ScoreMany | None = None) -> int:
    """The culinary journey's recipes follow their file; a problem never stops a start."""
    Path(db_path).parent.mkdir(parents=True, exist_ok=True)  # a new install has no DB yet
    conn = connect(db_path)
    try:
        create_schema(conn)
        conn.commit()
        written = journey.sync(
            conn,
            now=now,
            score_many=score_many or score_recipes,
            on_batch=_translate_again,
            make_classifier=lambda: default_role_classifier(db_path),
        )
    except (sqlite3.Error, ValueError, TypeError, KeyError, RuntimeError, OSError) as exc:
        conn.rollback()
        _warn(f"journey recipes not stored: {exc}")
        return 0
    finally:
        conn.close()
    return written


def main(argv: Sequence[str] | None = None) -> None:
    """CLI: re-rate the stored recipes whose rating is older than the installed rules."""
    parser = argparse.ArgumentParser(description=__doc__.split("\n", 1)[0])
    parser.add_argument("--db", default="data/recipes.db", help="Path to recipes.db")
    args = parser.parse_args(argv)

    def now() -> str:
        return datetime.now(UTC).replace(microsecond=0).isoformat()

    if stored := sync_journey(args.db, now=now()):
        print(f"Journey: {stored} recipes stored.", flush=True)
    summary = rerate_stale(
        args.db,
        now_fn=now,
        progress_fn=lambda i, n, rid: print(f"Progress: {i}/{n} {rid}", flush=True),
    )
    print(f"Summary: {summary.rerated} refreshed, 0 skipped, {summary.failed} failed.")
    if summary.products:
        print(f"Products: {summary.products} re-rated.")
    if summary.rerated == 0 and summary.failed == 0 and summary.products == 0:
        # Fetching only on a quiet start: after a rule change the re-rating gets the job's time.
        _backfill_from_pages(args.db)
    if summary.failed:
        sys.exit(1)


if __name__ == "__main__":
    main()
