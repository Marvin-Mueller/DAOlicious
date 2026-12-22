"""coverage.py -- Count how much of the stored recipes the knowledge base knows.

Stage 1b of ``docs/features/unknown-lines.md`` (ADR 0070): after an import or a re-rate the
ingest writes one ``ingest_meta`` row ``knowledge_coverage`` with the knowledge gaps the
scorer stored in ``flags_json`` (flags version 7 and later). The web app shows the row on
``/ops/status``; the idea agent turns the most frequent gap names into knowledge-base rows
with a source, and the numbers are the gate for stage 2 (``unknown-lines-verdict``).

Only canonical names and counts go into the row, never recipe text or titles: a gap line the
parser could not name carries its raw text as display name, so it is only counted
(``unnamed``), never listed.
"""

from __future__ import annotations

import json
import sqlite3
from collections import Counter
from collections.abc import Callable, Collection
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from daolicious_ingest.logs import get_logger
from daolicious_ingest.trash import deleted_recipe_ids
from daolicious_ingest.write_db import connect

_log = get_logger(__name__)

#: ``ingest_meta`` key of the coverage row.
COVERAGE_KEY = "knowledge_coverage"
#: First flags version whose rows carry gaps (ADR 0070); older rows are counted apart.
GAP_FLAGS_VERSION = 7
#: How many of the most frequent gap names the row keeps.
TOP_NAMES = 50
GAP_KINDS = ("unknown", "histamine", "allergens")
#: Roles whose gap would cap Green at Yellow in stage 2 (a garnish can be left out).
_COUNTING_ROLES = frozenset({"defining", "supporting"})


def _kinds() -> dict[str, int]:
    return dict.fromkeys(GAP_KINDS, 0)


def _lines_of(ingredients_json: str | None) -> int:
    try:
        items = json.loads(ingredients_json or "[]")
    except json.JSONDecodeError:
        return 0
    return sum(1 for item in items if isinstance(item, dict) and str(item.get("raw", "")).strip())


def _flags_of(flags_json: str | None) -> list[dict[str, Any]]:
    try:
        flags = json.loads(flags_json or "[]")
    except json.JSONDecodeError:
        return []
    return [f for f in flags if isinstance(f, dict)] if isinstance(flags, list) else []


def _int(value: object) -> int | None:
    if not isinstance(value, int | float | str | bytes):
        return None
    try:
        return int(value)
    except ValueError:
        return None


def compute(conn: sqlite3.Connection, skip: Collection[str] = ()) -> dict[str, Any]:
    """Coverage over every stored recipe except *skip* (deleted ids).

    ``recipes_with_gap`` counts recipes with a gap on a defining or supporting line per
    kind; ``green_with_gap`` is the share of those that are Green for the default settings,
    the number the stage-2 gate looks at (plan, design step 9).
    """
    rows = conn.execute(
        "SELECT id, verdict, flags_json, ingredients_json, flags_version FROM recipes"
    ).fetchall()
    recipes = rated = green = lines = 0
    gap_lines, with_gap, green_with_gap, unnamed = _kinds(), _kinds(), _kinds(), _kinds()
    names: Counter[str] = Counter()
    for recipe_id, verdict, flags_json, ingredients_json, version in rows:
        if str(recipe_id) in skip:
            continue
        recipes += 1
        flags_version, verdict_value = _int(version), _int(verdict)
        if flags_version is None or flags_version < GAP_FLAGS_VERSION:
            continue  # rated before gaps existed: not counted until re-rated
        if verdict_value is None:
            continue  # a broken row is skipped, like broken JSON
        rated += 1
        is_green = verdict_value == 0
        green += is_green
        lines += _lines_of(ingredients_json)
        counting: set[str] = set()
        for flag in _flags_of(flags_json):
            gap = str(flag.get("gap") or "").lower()
            if gap not in gap_lines:
                continue
            gap_lines[gap] += 1
            # Only the canonical name: the display name of an unnamed line is its raw text.
            name = str(flag.get("canonical_name") or "").strip()
            if name:
                names[f"{gap}:{name}"] += 1
            else:
                unnamed[gap] += 1
            if str(flag.get("role", "")).lower() in _COUNTING_ROLES:
                counting.add(gap)
        for gap in counting:
            with_gap[gap] += 1
            green_with_gap[gap] += is_green
    return {
        "recipes": recipes,
        "recipes_rated_with_gaps": rated,
        "recipes_green": green,
        "lines": lines,
        "gap_lines": gap_lines,
        "unnamed": unnamed,
        "recipes_with_gap": with_gap,
        "green_with_gap": green_with_gap,
        "top_gaps": [
            {"kind": key.split(":", 1)[0], "name": key.split(":", 1)[1], "count": count}
            for key, count in sorted(names.items(), key=lambda kv: (-kv[1], kv[0]))[:TOP_NAMES]
        ],
    }


def write(
    conn: sqlite3.Connection,
    skip: Collection[str] = (),
    now_fn: Callable[[], str] | None = None,
) -> dict[str, Any] | None:
    """Compute the coverage and store it as ``knowledge_coverage``; never fails the caller."""
    try:
        coverage = compute(conn, skip)
        coverage["computed_at"] = (
            now_fn() if now_fn is not None else datetime.now(UTC).replace(microsecond=0).isoformat()
        )
        conn.execute(
            "INSERT OR REPLACE INTO ingest_meta (key, value) VALUES (?, ?)",
            (COVERAGE_KEY, json.dumps(coverage, ensure_ascii=False, separators=(",", ":"))),
        )
        conn.commit()
    except (sqlite3.Error, ValueError, TypeError) as exc:
        _log.warning("knowledge coverage not written: %s", exc)
        return None
    return coverage


def refresh(db_path: str) -> dict[str, Any] | None:
    """Recount the coverage of the DB at *db_path* (end of an import or re-rate job).

    Does nothing when the file does not exist, so a failed first import leaves no empty DB.
    """
    if not Path(db_path).exists():
        return None
    try:
        skip = deleted_recipe_ids(db_path)
        conn = connect(db_path)
    except (sqlite3.Error, OSError, ValueError) as exc:
        _log.warning("knowledge coverage not written: %s", exc)
        return None
    try:
        return write(conn, skip)
    finally:
        conn.close()
