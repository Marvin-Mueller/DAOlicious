"""importer.py -- Import recipes from URLs: one page or a batch.

The reusable, injectable core of ``import_recipes`` (the CLI). All network and
subprocess activity is injectable so unit tests run without any real I/O.

Design constraints (CLAUDE.md):
  - Ingest is expensive and offline; runtime is read-only -> all scoring/scraping
    stays here, not in the runtime query path.
  - ingested_at is always a parameter (determinism, no datetime.now() in core).
  - Rate-limiting between requests is enforced via an injectable delay_fn.
  - Validation of user-supplied URLs is strict and fast-fail.
  - A failure on one URL in a batch must never abort the rest of the batch.
"""

from __future__ import annotations

import time
from collections.abc import Callable
from datetime import UTC, datetime
from pathlib import Path
from typing import Any, TypedDict

from daolicious_ingest import step_media
from daolicious_ingest import translate_recipes as translation
from daolicious_ingest.cooking_context import detect_context
from daolicious_ingest.households import join_existing
from daolicious_ingest.llm_role import RecipeContext, RoleClassifier, default_role_classifier
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.recipe_images import _IMAGE_DIR_NAME, download_recipe_image
from daolicious_ingest.score_bridge import score_recipe as _default_score_fn
from daolicious_ingest.scrape_chefkoch import RobotsBlockedError
from daolicious_ingest.scrape_web import (
    RecipeNotFoundError,
    UnsafeUrlError,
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
from daolicious_ingest.write_db import (
    HOME_HOUSEHOLD,
    add_membership,
    connect,
    create_schema,
    upsert_recipe,
)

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


def _ok_result(url: str, enriched: dict[str, Any]) -> ImportResult:
    """The result of a successful import or refresh of ``url``."""
    return ImportResult(
        url=url,
        status="ok",
        id=enriched["id"],
        title=enriched.get("title", ""),
        verdict=enriched.get("verdict", -1),
        verdict_name=enriched.get("verdict_name", ""),
    )


# ---------------------------------------------------------------------------
# Core pipeline helpers (shared with pipeline.py, no duplication)
# ---------------------------------------------------------------------------


_TIMES = ("prep_time_minutes", "cook_time_minutes", "rest_time_minutes", "total_time_minutes")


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
    household: str | None = HOME_HOUSEHOLD,
    scrape_fn: Callable[[str], dict[str, Any]] | None = None,
    score_fn: Callable[[dict[str, Any]], dict[str, Any]] | None = None,
    image_fetch_fn: Callable[[str], bytes] | None = None,
    role_classifier: RoleClassifier | None = None,
    translator: translation.RecipeTranslator | None = None,
) -> dict[str, Any]:
    """Validate, scrape, score, and persist a single recipe URL (any website).

    *household* joins the recipe (ADR 0036, ``households.join_existing``); None re-stores it.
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
    if household is not None:
        stored = join_existing(db_path, recipe_id, household, ingested_at)
        if stored is not None:
            return stored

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

    # Carry steps, times and portions forward when the scorer did not echo them back
    # (e.g. a mocked score_fn in tests); the scorer never modifies them.
    for key in ("instructions", "servings", *_TIMES):
        if key not in enriched:
            enriched[key] = recipe_dict.get(key, [] if key == "instructions" else None)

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
    # Pictures per step next to it (docs/features/step-media.md); videos stay links. None = the page
    # has none.
    enriched["step_media"] = step_media.download(
        raw_recipe.get("step_media"), effective_image_dir, recipe_id, fetch_fn=image_fetch_fn
    )

    effective_translator = translation.resolve(translator, db_path)

    conn = connect(db_path)
    try:
        create_schema(conn)
        upsert_recipe(conn, enriched, ingested_at)
        if household is not None:
            add_membership(conn, recipe_id, household, ingested_at)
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
    household: str | None = HOME_HOUSEHOLD,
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
                household=household,
            )
            results.append(_ok_result(url, enriched))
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
