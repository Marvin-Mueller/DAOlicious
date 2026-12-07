"""import_recipes.py -- On-demand recipe import: single URL or batch.

Provides a reusable, injectable API on top of the pipeline building blocks.
All network and subprocess activity is injectable so unit tests run without
any real I/O.

Design constraints (CLAUDE.md):
  - Ingest is expensive and offline; runtime is read-only -> all scoring/scraping
    stays here, not in the runtime query path.
  - ingested_at is always a parameter (determinism, no datetime.now() in core).
  - Rate-limiting between requests is enforced via an injectable delay_fn.
  - Validation of user-supplied URLs is strict and fast-fail (security: this
    will be called from a future web UI).
  - A failure on one URL in a batch must never abort the rest of the batch.
"""

from __future__ import annotations

import argparse
import sqlite3
import sys
import time
from collections.abc import Callable
from datetime import UTC, datetime
from pathlib import Path
from typing import Any, TypedDict
from urllib.parse import urlparse

from daolicious_ingest import translate_recipes as translation
from daolicious_ingest.cooking_context import detect_context
from daolicious_ingest.llm_role import RecipeContext, RoleClassifier, default_role_classifier
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.score_bridge import score_recipe as _default_score_fn
from daolicious_ingest.scrape_chefkoch import RobotsBlockedError
from daolicious_ingest.scrape_web import (
    RecipeNotFoundError,
    UnsafeUrlError,
    fetch_bytes,
    is_social_url,
    recipe_id_for_url,
    validate_recipe_url,
)
from daolicious_ingest.scrape_web import scrape_any as _default_scrape_fn
from daolicious_ingest.structural_role import (
    assign_role,
    build_ingredient_signals,
    is_borderline,
)
from daolicious_ingest.trash import deleted_recipe_ids
from daolicious_ingest.write_db import create_schema, upsert_recipe

# ---------------------------------------------------------------------------
# TypedDicts for structured return values
# ---------------------------------------------------------------------------

# NOTE: TypedDict fields are intentionally broad (Any) because the 'ok' and
# 'error' variants have different optional fields.  A discriminated union
# (Literal["ok"] / Literal["error"]) is used at the 'status' key.


class ImportResult(TypedDict, total=False):
    """Result of a single import attempt.

    Always present: url, status.
    On success (status == "ok"):  id, title, verdict, verdict_name.
    On failure (status == "error"): message.
    On skip   (status == "skipped"): message (reason for skipping).
    """

    url: str
    status: str  # "ok" | "error" | "skipped"
    code: str  # on error: robots | no_recipe | invalid_url | unreachable | failed
    id: str
    title: str
    verdict: int
    verdict_name: str
    message: str


# ---------------------------------------------------------------------------
# Image download (ingest-side; runtime only serves the stored file)
# ---------------------------------------------------------------------------

#: Web path prefix under which the Web app serves the downloaded images
#: (see DAOlicious.Web Program.cs StaticFiles mount on data/recipe-images).
_IMAGE_WEB_PREFIX = "/recipe-images"

#: Sub-directory (next to the DB) where downloaded images are stored.
_IMAGE_DIR_NAME = "recipe-images"

_ALLOWED_IMAGE_EXTENSIONS = frozenset({".jpg", ".jpeg", ".png", ".webp", ".gif"})


def _image_extension(url: str) -> str:
    """Return a safe image file extension derived from *url*, defaulting to .jpg."""
    suffix = Path(urlparse(url).path).suffix.lower()
    return suffix if suffix in _ALLOWED_IMAGE_EXTENSIONS else ".jpg"


#: Recipe images larger than this are not stored (the volume is small).
_MAX_IMAGE_BYTES = 10 * 1024 * 1024


def _default_image_fetch(url: str) -> bytes:
    """Fetch an image over the same SSRF-safe path as recipe pages (public
    http(s) hosts only, also after redirects, size-capped)."""
    data, _charset = fetch_bytes(url, _MAX_IMAGE_BYTES, "image/*")
    return data


def download_recipe_image(
    image_url: str,
    image_dir: str,
    recipe_id: str,
    *,
    fetch_fn: Callable[[str], bytes] | None = None,
) -> str | None:
    """Download *image_url* into *image_dir* as ``<recipe_id><ext>`` and return its web path.

    Returns the runtime web path (e.g. ``/recipe-images/chefkoch-123.jpg``) on
    success, or ``None`` on any failure (network error, empty body, write error).
    A missing or broken image must never abort an import — it is optional metadata.

    ``fetch_fn`` is injectable so tests never touch the network.
    """
    effective_fetch = fetch_fn if fetch_fn is not None else _default_image_fetch
    try:
        data = effective_fetch(image_url)
    except Exception:  # an image must never break an import
        return None
    if not data:
        return None

    filename = f"{recipe_id}{_image_extension(image_url)}"
    dest_dir = Path(image_dir)
    try:
        dest_dir.mkdir(parents=True, exist_ok=True)
        (dest_dir / filename).write_bytes(data)
    except OSError:
        return None

    return f"{_IMAGE_WEB_PREFIX}/{filename}"


# ---------------------------------------------------------------------------
# Core pipeline helpers (shared with pipeline.py, no duplication)
# ---------------------------------------------------------------------------


def _build_recipe_dict(
    url: str,
    recipe_id: str,
    raw_recipe: dict[str, Any],
    role_classifier: RoleClassifier | None = None,
) -> dict[str, Any]:
    """Parse ingredients, assign roles + cooking contexts, build the scorer-ready dict.

    This is the same logic as in ``pipeline.run_pipeline`` but extracted so
    both ``run_pipeline`` (via pipeline.py) and ``import_url`` can call it
    without duplicating code.

    Parameters
    ----------
    url:
        The original recipe URL (used as fallback for source_url).
    recipe_id:
        Pre-computed stable ID (``chefkoch-<digits>``).
    raw_recipe:
        Dict as returned by the scrape function (title, source_url,
        ingredients, instructions keys).
    role_classifier:
        Optional LLM tie-breaker (see ``llm_role``). Asked once, only about
        ingredients whose heuristic score is borderline; ``None`` keeps the
        pure heuristic.

    Returns
    -------
    dict[str, Any]
        Recipe dict suitable for passing to the score function.
    """
    raw_ingredient_lines: list[str] = raw_recipe.get("ingredients", [])
    parsed = [parse_ingredient(line) for line in raw_ingredient_lines]
    recipe_title: str = raw_recipe.get("title", "")

    total_amount = sum(p.amount for p in parsed if p.amount is not None) or 1.0
    total_ingredients = len(parsed)

    instructions: list[str] = raw_recipe.get("instructions", [])
    instructions_text = " ".join(instructions).lower() if instructions else ""

    ingredient_dicts = []
    borderline_names: list[str] = []
    borderline_indices: list[int] = []
    for idx, p in enumerate(parsed):
        signals = build_ingredient_signals(
            p, idx, total_ingredients, total_amount, recipe_title, instructions_text
        )
        role = assign_role(signals)
        cooking_context = detect_context(p.raw, p.name, instructions)
        if p.name and is_borderline(signals):
            borderline_indices.append(idx)
            if p.name not in borderline_names:
                borderline_names.append(p.name)
        ingredient_dicts.append(
            {
                "raw": p.raw,
                "canonical_name": p.name,
                "amount": p.amount,
                "unit": p.unit,
                "role": role,
                "context": cooking_context,
            }
        )

    if role_classifier is not None and borderline_names:
        context = RecipeContext(
            title=recipe_title,
            ingredient_lines=raw_ingredient_lines,
            instructions=instructions,
        )
        llm_roles = role_classifier.classify(context, borderline_names)
        # Only the borderline lines change; a second, clear-cut line with the
        # same ingredient (e.g. butter for the pan) keeps its heuristic role.
        for idx in borderline_indices:
            llm_role = llm_roles.get(parsed[idx].name)
            if llm_role is not None:
                ingredient_dicts[idx]["role"] = llm_role

    return {
        "id": recipe_id,
        "title": recipe_title,
        "source_url": raw_recipe.get("source_url", url),
        "ingredients": ingredient_dicts,
        "instructions": instructions,
        # Preparation times (minutes) carried through from the scraper; absent
        # values stay None.  See scrape_chefkoch.extract_preparation_times.
        "prep_time_minutes": raw_recipe.get("prep_time_minutes"),
        "cook_time_minutes": raw_recipe.get("cook_time_minutes"),
        "rest_time_minutes": raw_recipe.get("rest_time_minutes"),
        "total_time_minutes": raw_recipe.get("total_time_minutes"),
        # Portions the amounts are for (servings.py); None = unknown, no scaling.
        "servings": raw_recipe.get("servings"),
        # Source image URL; the actual download happens in import_url.
        "image_url": raw_recipe.get("image_url"),
    }


# ---------------------------------------------------------------------------
# Public API: import_url
# ---------------------------------------------------------------------------


def import_url(  # noqa: PLR0913 -- all parameters are distinct injection points; no sensible grouping
    url: str,
    *,
    db_path: str,
    ingested_at: str,
    image_dir: str | None = None,
    scrape_fn: Callable[[str], dict[str, Any]] | None = None,
    score_fn: Callable[[dict[str, Any]], dict[str, Any]] | None = None,
    image_fetch_fn: Callable[[str], bytes] | None = None,
    role_classifier: RoleClassifier | None = None,
    translator: translation.RecipeTranslator | None = None,
) -> dict[str, Any]:
    """Validate, scrape, score, and persist a single recipe URL (any website).

    This function is the primary building block used by the CLI and batch
    importer.  All external I/O is injectable for deterministic unit tests.

    Parameters
    ----------
    url:
        Recipe URL.  Must pass ``scrape_web.validate_recipe_url``; Chefkoch
        URLs use the dedicated Chefkoch scraper, all others schema.org/Recipe.
    db_path:
        Path to the SQLite database (created if it does not exist).
    ingested_at:
        ISO-8601 timestamp string.  Always passed by the caller; never
        generated internally (CLAUDE.md determinism constraint).
    image_dir:
        Directory the recipe image is downloaded into.  Defaults to a
        ``recipe-images`` folder next to the database, which the Web app serves
        as static files.  A failed image download never aborts the import.
    scrape_fn:
        Callable ``(url) -> raw_recipe_dict``.  Defaults to
        ``scrape_web.scrape_any``.  Inject a mock in tests.
    score_fn:
        Callable ``(recipe_dict) -> enriched_dict``.  Defaults to
        ``score_bridge.score_recipe``.  Inject a mock in tests.
    image_fetch_fn:
        Callable ``(url) -> bytes`` used to download the image.  Defaults to a
        urllib-based fetch.  Inject a mock in tests to avoid network I/O.
    role_classifier:
        LLM tie-breaker for borderline structural roles.  Defaults to
        ``llm_role.default_role_classifier`` (``None`` without an API key, i.e.
        heuristic only).
    translator:
        Translates the stored recipe (``translate_recipes``); never fails the import.

    Returns
    -------
    dict[str, Any]
        The enriched recipe dict (id, title, source_url, verdict,
        verdict_name, has_unfixable_core, ingredients, flags, image_path).

    Raises
    ------
    ValueError
        When *url* fails ``validate_recipe_url`` or is an Instagram/TikTok link.
    """
    validate_recipe_url(url)
    if is_social_url(url):
        raise UnsafeUrlError("Instagram and TikTok posts are read from their caption, not scraped.")
    recipe_id = recipe_id_for_url(url)

    effective_scrape = scrape_fn if scrape_fn is not None else _default_scrape_fn
    effective_score = score_fn if score_fn is not None else _default_score_fn

    effective_classifier = (
        role_classifier if role_classifier is not None else default_role_classifier(db_path)
    )

    raw_recipe = effective_scrape(url)
    recipe_dict = _build_recipe_dict(url, recipe_id, raw_recipe, effective_classifier)
    enriched = effective_score(recipe_dict)

    enriched["origin"] = "chefkoch" if recipe_id.startswith("chefkoch-") else "web"
    # The page's own categories help the category suggestion (write_db, categorize.py).
    enriched["source_categories"] = raw_recipe.get("source_categories", [])

    # Overwrite id with the stable URL-derived key so that the DB row
    # is always keyed consistently, regardless of what score_fn returns.
    enriched["id"] = recipe_id

    # Preserve instructions from the recipe_dict: the scorer does not touch them,
    # so we must carry them forward explicitly into the enriched dict that is
    # passed to upsert_recipe.
    if "instructions" not in enriched:
        enriched["instructions"] = recipe_dict.get("instructions", [])

    # Carry preparation times forward if the scorer did not echo them back
    # (e.g. a mocked score_fn in tests); the scorer never modifies them.
    for time_key in (
        "prep_time_minutes",
        "cook_time_minutes",
        "rest_time_minutes",
        "total_time_minutes",
        "servings",
    ):
        if time_key not in enriched:
            enriched[time_key] = recipe_dict.get(time_key)

    # Download the recipe image (ingest-side I/O) and store its web path.
    # Defaults to a recipe-images folder next to the DB; failure -> None.
    effective_image_dir = (
        image_dir if image_dir is not None else str(Path(db_path).parent / _IMAGE_DIR_NAME)
    )
    image_url = recipe_dict.get("image_url")
    enriched["image_path"] = (
        download_recipe_image(image_url, effective_image_dir, recipe_id, fetch_fn=image_fetch_fn)
        if image_url
        else None
    )

    effective_translator = translation.resolve(translator, db_path)

    conn = sqlite3.connect(db_path)
    try:
        create_schema(conn)
        upsert_recipe(conn, enriched, ingested_at)
        conn.commit()
        if effective_translator is not None:
            translation.translate_after_import(conn, recipe_id, effective_translator)
    finally:
        conn.close()

    return enriched


# ---------------------------------------------------------------------------
# Public API: import_many
# ---------------------------------------------------------------------------


def import_many(  # noqa: PLR0913 -- 9 parameters are all distinct injection points; no sensible grouping
    urls: list[str],
    *,
    db_path: str,
    now_fn: Callable[[], str] | None = None,
    scrape_fn: Callable[[str], dict[str, Any]] | None = None,
    score_fn: Callable[[dict[str, Any]], dict[str, Any]] | None = None,
    delay_s: float = 2.0,
    delay_fn: Callable[[float], None] | None = None,
    progress_fn: Callable[[int, int, str], None] | None = None,
    role_classifier: RoleClassifier | None = None,
    translator: translation.RecipeTranslator | None = None,
) -> list[ImportResult]:
    """Import multiple recipe URLs, collecting errors per URL.

    A failure on any single URL is caught and recorded in the result list;
    processing continues with the remaining URLs.  This ensures a batch job
    never loses successfully imported recipes because one URL is broken.

    Parameters
    ----------
    urls:
        List of recipe URLs to import.
    db_path:
        Path to the SQLite database (created if it does not exist).
    now_fn:
        Callable ``() -> str`` returning the current UTC timestamp as ISO-8601.
        Injected for determinism in tests.  Defaults to UTC now.
    scrape_fn:
        Injectable scrape function (forwarded to ``import_url``).
    score_fn:
        Injectable score function (forwarded to ``import_url``).
    delay_s:
        Number of seconds to wait between requests.  Default 2.0 s.
    delay_fn:
        Injectable sleep function ``(seconds) -> None``.  Defaults to
        ``time.sleep``.  Inject a no-op in tests to avoid real sleeps.
    progress_fn:
        Optional callback ``(index, total, url) -> None``, called before each
        URL is processed (``index`` counts from 1).  The CLI uses it to print
        ``Progress:`` lines that the web app shows as a progress indicator.
    role_classifier:
        Forwarded to ``import_url``; resolved once for the whole batch.
    translator:
        Forwarded to ``import_url``; resolved once for the whole batch.

    Returns
    -------
    list[ImportResult]
        One entry per URL.  Each entry has at minimum ``url`` and ``status``
        (``"ok"`` or ``"error"``).  On success: ``id``, ``title``,
        ``verdict``, ``verdict_name``.  On failure: ``message``.
    """
    if now_fn is None:

        def now_fn() -> str:
            return datetime.now(UTC).replace(microsecond=0).isoformat()

    effective_delay = delay_fn if delay_fn is not None else time.sleep
    effective_classifier = (
        role_classifier if role_classifier is not None else default_role_classifier(db_path)
    )
    effective_translator = translation.resolve(translator, db_path)

    results: list[ImportResult] = []

    for i, url in enumerate(urls):
        # Rate-limit: delay before every URL except the first
        if i > 0:
            effective_delay(delay_s)

        if progress_fn is not None:
            progress_fn(i + 1, len(urls), url)

        try:
            enriched = import_url(
                url,
                db_path=db_path,
                ingested_at=now_fn(),
                scrape_fn=scrape_fn,
                score_fn=score_fn,
                role_classifier=effective_classifier,
                translator=effective_translator,
            )
            results.append(
                ImportResult(
                    url=url,
                    status="ok",
                    id=enriched["id"],
                    title=enriched.get("title", ""),
                    verdict=enriched.get("verdict", -1),
                    verdict_name=enriched.get("verdict_name", ""),
                )
            )
        except Exception as exc:  # intentional: collect all per-URL errors; batch must not abort
            results.append(
                ImportResult(
                    url=url,
                    status="error",
                    code=error_code(exc),
                    message=str(exc),
                )
            )

    return results


def error_code(exc: BaseException) -> str:
    """Map an import exception to a stable code the web app turns into a message."""
    if isinstance(exc, RobotsBlockedError):
        return "robots"
    if isinstance(exc, RecipeNotFoundError):
        return "no_recipe"
    if isinstance(exc, ValueError):
        return "invalid_url"
    if isinstance(exc, OSError):  # URLError, HTTPError, timeouts
        return "unreachable"
    return "failed"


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

    conn = sqlite3.connect(db_path)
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
        )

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
            )
            results.append(
                ImportResult(
                    url=url,
                    status="ok",
                    id=enriched["id"],
                    title=enriched.get("title", ""),
                    verdict=enriched.get("verdict", -1),
                    verdict_name=enriched.get("verdict_name", ""),
                )
            )
        except Exception as exc:  # one broken row must not stop the refresh
            results.append(ImportResult(url=url, status="error", code="failed", message=str(exc)))
    return results


# ---------------------------------------------------------------------------
# CLI helpers
# ---------------------------------------------------------------------------


def _build_url_list(
    positional: list[str],
    file_path: str | None,
    read_stdin: bool,
) -> list[str]:
    """Collect URLs from CLI positional args, --file, and/or stdin.

    Lines starting with ``#`` are treated as comments and ignored.
    Blank lines are skipped.
    """
    urls: list[str] = list(positional)

    if file_path is not None:
        with Path(file_path).open() as fh:
            for line in fh:
                stripped = line.strip()
                if stripped and not stripped.startswith("#"):
                    urls.append(stripped)

    if read_stdin:
        for line in sys.stdin:
            stripped = line.strip()
            if stripped and not stripped.startswith("#"):
                urls.append(stripped)

    return urls


# ---------------------------------------------------------------------------
# CLI entry point
# ---------------------------------------------------------------------------


def _print_progress(index: int, total: int, url: str) -> None:
    """Print a machine-parseable progress line and flush it immediately.

    Format: ``Progress: <index>/<total> <url>``.  The C# web app reads stdout
    line by line while the process runs and turns these lines into a
    progress indicator.  Flushing matters: stdout is a pipe, not a TTY.
    """
    print(f"Progress: {index}/{total} {url}", flush=True)


def _print_results(results: list[ImportResult]) -> None:
    """Print one result row per ImportResult and a structured summary line.

    Output format per entry:
      OK      <id>  verdict=<name>  <url>
      SKIPPED <url>
      ERR     <url>  -- <one-line reason>

    The last line is always:
      Summary: N refreshed, M skipped, K failed.

    This summary line is machine-parseable by the C# caller: it extracts
    the counts for the web UI without touching stderr.
    """
    for r in results:
        status = r["status"]
        if status == "ok":
            print(f"  OK      {r['id']}  verdict={r['verdict_name']}  {r['url']}")
        elif status == "skipped":
            print(f"  SKIPPED {r['url']}")
        else:
            # Truncate to a single line to avoid repetitive multi-line stderr dumps
            msg = r.get("message", "")
            first_line = msg.splitlines()[0] if msg else ""
            print(f"  ERR     {r['url']}  -- {first_line}")
            # Machine-readable reason for the web app (see RecipeImportHelper).
            print(f"Error-Code: {r.get('code', 'failed')}")

    ok_count = sum(1 for r in results if r["status"] == "ok")
    skipped_count = sum(1 for r in results if r["status"] == "skipped")
    err_count = sum(1 for r in results if r["status"] == "error")
    print(f"\nSummary: {ok_count} refreshed, {skipped_count} skipped, {err_count} failed.")


def main() -> None:
    """CLI entry point: import one or more recipe URLs into SQLite.

    Modes
    -----
    Normal import (default):
        ``python -m daolicious_ingest.import_recipes URL [URL ...] [--file F]``
        Accepts positional URLs, a --file of URLs, or reads from stdin.

    Batch refresh (--refresh-all):
        ``python -m daolicious_ingest.import_recipes --refresh-all [--db DB] [--delay S]``
        Re-imports every recipe already stored in the database.  No positional
        URLs or --file are required (and must not be supplied alongside
        --refresh-all).
    """
    parser = argparse.ArgumentParser(
        prog="python -m daolicious_ingest.import_recipes",
        description=(
            "DAOlicious on-demand import: recipe URL(s) -> SQLite.  "
            "Supports single URL, multiple URLs, a --file of URLs, stdin, "
            "or --refresh-all to re-import every stored recipe."
        ),
    )
    parser.add_argument(
        "urls",
        nargs="*",
        metavar="URL",
        help="One or more recipe URLs (Chefkoch or any site with schema.org/Recipe).",
    )
    parser.add_argument(
        "--file",
        "-f",
        dest="file",
        metavar="PATH",
        default=None,
        help="Path to a file with one URL per line (# = comment).",
    )
    parser.add_argument(
        "--db",
        default="data/recipes.db",
        help="Path to the SQLite database (default: data/recipes.db).",
    )
    parser.add_argument(
        "--delay",
        type=float,
        default=2.0,
        metavar="SECONDS",
        help="Minimum delay between requests in seconds (default: 2.0).",
    )
    parser.add_argument(
        "--refresh-all",
        action="store_true",
        default=False,
        help=(
            "Re-import every recipe already stored in the database.  "
            "Cannot be combined with positional URLs or --file."
        ),
    )
    args = parser.parse_args()

    if args.refresh_all:
        # Guard: --refresh-all is mutually exclusive with URL inputs
        if args.urls or args.file is not None:
            parser.error("--refresh-all cannot be combined with positional URLs or --file.")

        results = refresh_all(
            db_path=args.db,
            now_fn=lambda: datetime.now(UTC).replace(microsecond=0).isoformat(),
            delay_s=args.delay,
            progress_fn=_print_progress,
        )

        if not results:
            print("No recipes found in the database.  Nothing to refresh.")
            return

        _print_results(results)

        err_count = sum(1 for r in results if r["status"] == "error")
        if err_count > 0:
            sys.exit(1)

        return

    # Normal import mode
    # Determine whether to read from stdin: when no URLs and no --file given.
    read_stdin = not args.urls and args.file is None

    all_urls = _build_url_list(args.urls, args.file, read_stdin)

    if not all_urls:
        parser.error(
            "No URLs provided (positional args, --file, stdin, or --refresh-all required)."
        )

    results = import_many(
        all_urls,
        db_path=args.db,
        delay_s=args.delay,
        progress_fn=_print_progress,
    )

    _print_results(results)

    err_count = sum(1 for r in results if r["status"] == "error")
    if err_count > 0:
        sys.exit(1)


if __name__ == "__main__":
    main()
