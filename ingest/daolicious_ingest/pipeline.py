"""pipeline.py -- Orchestrates the complete ingest for a Chefkoch URL.

Steps per recipe:
  1. scrape   -> raw recipe dict (via scrape_chefkoch)
  2. parse    -> list of ParsedIngredient (via parse_ingredients)
  3. role     -> role string per ingredient (via structural_role)
  4. score    -> enriched dict (via score_bridge -> C# CLI)
  5. write_db -> SQLite row (via write_db)

Network and subprocess parts are injectable (for tests/mocking).
"""

from __future__ import annotations

import argparse
from collections.abc import Callable
from datetime import UTC, datetime
from typing import Any

from daolicious_ingest.llm_role import RoleClassifier, default_role_classifier
from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.score_bridge import score_recipe
from daolicious_ingest.scrape_chefkoch import scrape_recipe as scrape_chefkoch
from daolicious_ingest.scrape_web import recipe_id_for_url
from daolicious_ingest.write_db import (
    HOME_HOUSEHOLD,
    add_membership,
    connect,
    create_schema,
    upsert_recipe,
)

# ---------------------------------------------------------------------------
# Public pipeline function
# ---------------------------------------------------------------------------


def run_pipeline(  # noqa: PLR0913 -- distinct injection points, mirrors import_url
    url: str,
    db_path: str,
    *,
    scrape_fn: Callable[[str], dict[str, Any]] | None = None,
    score_fn: Callable[[dict[str, Any]], dict[str, Any]] | None = None,
    now_fn: Callable[[], str] | None = None,
    role_classifier: RoleClassifier | None = None,
) -> dict[str, Any]:
    """Process a Chefkoch URL end-to-end and write the result to the DB.

    Parameters
    ----------
    url:
        Full Chefkoch recipe URL.
    db_path:
        Path to the SQLite database (created if it does not exist).
    scrape_fn:
        Injectable scrape function (default: scrape_chefkoch / scrape_recipe).
        Expects a URL; returns a dict with title, source_url, ingredients (raw strings).
    score_fn:
        Injectable score function (default: score_recipe).
        Expects a recipe_dict; returns an enriched dict.
    now_fn:
        Injectable timestamp function (default: UTC now as ISO-8601 string).
        No datetime.now() in the core -- CLAUDE.md determinism constraint.
    role_classifier:
        LLM tie-breaker for borderline roles (default: from environment,
        ``None`` without an API key).

    Returns
    -------
    dict
        The enriched recipe dict (as returned by score_fn / score_bridge).
    """
    # Defaults
    if scrape_fn is None:
        scrape_fn = scrape_chefkoch
    if score_fn is None:
        score_fn = score_recipe
    if now_fn is None:

        def now_fn() -> str:
            return datetime.now(UTC).replace(microsecond=0).isoformat()

    # 1. Scraping
    raw_recipe = scrape_fn(url)

    # 2. Parse ingredients, assign roles, and build the scorer-ready dict.
    #    Delegated to recipe_build.build_recipe_dict to avoid duplication.
    recipe_id = recipe_id_for_url(url)
    if role_classifier is None:
        role_classifier = default_role_classifier(db_path)
    recipe_dict = build_recipe_dict(url, recipe_id, raw_recipe, role_classifier)

    # 3. Scoring via C# CLI
    enriched = score_fn(recipe_dict)
    # Portions are not part of the scorer contract: carried like import_url does.
    enriched.setdefault("servings", recipe_dict.get("servings"))
    # The page's own categories: category suggestion and, on re-rating, the meat species.
    enriched.setdefault("source_categories", recipe_dict.get("source_categories", []))

    # 4. Write to DB
    ingested_at = now_fn()
    conn = connect(db_path)
    try:
        create_schema(conn)
        upsert_recipe(conn, enriched, ingested_at)
        add_membership(conn, recipe_id, HOME_HOUSEHOLD, ingested_at)
        conn.commit()
    finally:
        conn.close()

    return enriched


# ---------------------------------------------------------------------------
# CLI entry point
# ---------------------------------------------------------------------------


def main() -> None:
    """argparse entry point for the pipeline."""
    parser = argparse.ArgumentParser(
        description="DAOlicious Ingest Pipeline: Chefkoch URL -> SQLite"
    )
    parser.add_argument("url", help="Full Chefkoch recipe URL")
    parser.add_argument(
        "--db",
        default="data/recipes.db",
        help="Path to the SQLite database (default: data/recipes.db)",
    )
    args = parser.parse_args()

    enriched = run_pipeline(args.url, args.db)
    print(f"Done: {enriched['id']} -> verdict={enriched['verdict_name']}")


if __name__ == "__main__":
    main()
