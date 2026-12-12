"""categories_backfill.py -- The portal's categories for web recipes imported before schema 16.

Since schema 16 an import stores the page's own categories and keywords
(``recipes.source_categories_json``), so the scorer can settle a generic cut's species
from them when the title names none ("Brustfilet" in a recipe filed under "Geflügel").
Older rows have NULL there and rate as before. ``backfill`` reads them from a few of those
pages per quiet start (page_backfill.py: robots.txt, pause, time budget, each row once).

A row that got categories loses its rules stamp, so the next start re-rates it from its
stored lines with the categories, as an import would. A page without categories leaves
the row as it is (NULL, nothing to re-rate).
"""

from __future__ import annotations

import json
import sqlite3
from typing import Any

from daolicious_ingest import page_backfill

#: ``ingest_meta`` key prefix: a row whose page was read is not fetched again.
_TRIED_PREFIX = "categories_tried:"


def _apply(conn: sqlite3.Connection, recipe_id: str, page: dict[str, Any]) -> bool:
    categories = [str(c).strip() for c in page.get("source_categories") or [] if str(c).strip()]
    if not categories:
        return False
    # NULL stamp: the next start's re-rating settles generic cuts with the categories.
    conn.execute(
        "UPDATE recipes SET source_categories_json = ?, rules_stamp = NULL WHERE id = ?",
        (json.dumps(categories, ensure_ascii=False), recipe_id),
    )
    return True


_PAGES = page_backfill.PageBackfill("source_categories_json", _TRIED_PREFIX, _apply)

#: (id, url) of web rows still lacking the column that were not tried yet.
missing_ids = _PAGES.missing_ids

#: Read the page of up to ``limit`` older web rows; returns how many got the value.
backfill = _PAGES.backfill
