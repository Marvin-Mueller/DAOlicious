"""variant_refresh.py -- Keep stored variants true after an update (ADR 0034, decision 3; ADR 0019).

Runs with the re-rating (rerate.py); writing a new variant is write_variant.py.
"""

from __future__ import annotations

import json
import sqlite3
from typing import Any

from daolicious_ingest import departments, variant_store
from daolicious_ingest.llm_role import RoleClassifier
from daolicious_ingest.llm_variant import (
    Change,
    WrittenVariant,
)
from daolicious_ingest.logs import get_logger
from daolicious_ingest.variant_base import (
    TIME_KEYS as _TIME_KEYS,
)
from daolicious_ingest.variant_base import (
    base_source,
    read_base,
)
from daolicious_ingest.write_variant import (
    BASE_ORIGINAL,
    ScoreMany,
    upsert_variant,
    variant_input,
)

_log = get_logger(__name__)

#: ``ingest_meta`` key prefix: a variant that failed to re-rate under a stamp is not retried
#: until the stamp changes (same rule as recipes in rerate.py).
_FAILED_PREFIX = "variant_failed:"


def stale_variants(conn: sqlite3.Connection) -> list[tuple[str, str, str]]:
    """Variants whose base text changed since they were written (ADR 0034, decision 3).

    Own versions and what stands on them are never stale against the original:
    the household keeps its text, the app says "changed since"; adapted variants on top of an
    own version are dropped when that version is saved again (import_draft).
    """
    rows = conn.execute(
        "SELECT v.recipe_id, v.base, v.concerns, v.source_hash FROM recipe_variants v "
        "WHERE v.base NOT LIKE 'own:%'"
    ).fetchall()
    stale = []
    for recipe_id, base, concerns, source_hash in rows:
        row = read_base(conn, recipe_id)
        try:
            current = None if row is None else base_source(row).source_hash()
        except (ValueError, TypeError, AttributeError):
            current = None  # unreadable base: the variant cannot be trusted either
        if current != source_hash:
            stale.append((recipe_id, base, concerns))
    return stale


def variants_due(conn: sqlite3.Connection, stamp: str) -> bool:
    """True when any stored variant was rated under other rules than *stamp*."""
    row = conn.execute(
        "SELECT 1 FROM recipe_variants WHERE rules_stamp IS NULL OR rules_stamp <> ? LIMIT 1",
        (stamp,),
    ).fetchone()
    return row is not None


def _stored_variant(row: sqlite3.Row) -> WrittenVariant:
    """A stored variant back as written, for re-rating it under new rules."""
    lines = json.loads(row["ingredients_json"] or "[]")
    return WrittenVariant(
        tuple((str(item.get("raw", "")), int(item.get("replaces", -1))) for item in lines),
        tuple(json.loads(row["instructions_json"] or "[]")),
        tuple(row[k] for k in _TIME_KEYS),
        tuple(
            Change(str(c["kind"]), int(c["where"]), str(c["reason"]))
            for c in json.loads(row["changes_json"] or "[]")
        ),
    )


def refresh_variants(
    conn: sqlite3.Connection,
    stamp: str,
    score_many: ScoreMany,
    classifier: RoleClassifier | None = None,
) -> tuple[int, int]:
    """Keep stored variants true after an update (ADR 0034, decision 3; ADR 0019).

    A variant whose base text changed (or cannot be read) is removed: the app falls back to
    the derived view until a new one is written on request. Variants rated under older rules
    are re-rated from their stored lines in one scorer batch, with the role classifier of the
    re-rating. Returns (removed, re-rated). A variant that fails to re-rate is logged, kept and
    not retried until the stamp changes. Commit is the caller's responsibility.
    """
    removed = 0
    for recipe_id, base, concerns in stale_variants(conn):
        conn.execute(
            "DELETE FROM recipe_variants WHERE recipe_id = ? AND base = ? AND concerns = ?",
            (recipe_id, base, concerns),
        )
        removed += 1
    conn.row_factory = sqlite3.Row
    try:
        rows = conn.execute(
            "SELECT * FROM recipe_variants WHERE rules_stamp IS NULL OR rules_stamp <> ?",
            (stamp,),
        ).fetchall()
    finally:
        conn.row_factory = None
    batch: list[tuple[sqlite3.Row, WrittenVariant, dict[str, Any]]] = []
    for row in rows:
        failed_key = _FAILED_PREFIX + f"{row['recipe_id']}|{row['base']}|{row['concerns']}"
        if _failed_under(conn, failed_key, stamp):
            continue
        # An adapted text on top of an own version is rated on that version's lines; the own
        # version itself on the original's, with its own title and servings.
        on_own = variant_store.is_own_base(row["base"]) and row["concerns"]
        base_row = read_base(conn, row["recipe_id"], row["base"] if on_own else BASE_ORIGINAL)
        if base_row is None:
            continue
        base_row = _with_own_overrides(base_row, row)
        try:
            variant = _stored_variant(row)
            batch.append((row, variant, variant_input(base_row, variant, classifier)))
        except (ValueError, TypeError, KeyError, json.JSONDecodeError) as exc:
            _mark_failed(conn, failed_key, stamp, exc)
    rerated = 0
    for (row, variant, _), enriched in zip(batch, _score_all(batch, score_many), strict=True):
        if isinstance(enriched, Exception):
            key = _FAILED_PREFIX + f"{row['recipe_id']}|{row['base']}|{row['concerns']}"
            _mark_failed(conn, key, stamp, enriched)
            continue
        departments.annotate(enriched, split=False)
        enriched["rules_stamp"] = stamp
        upsert_variant(
            conn,
            recipe_id=row["recipe_id"],
            concerns=row["concerns"],
            variant=variant,
            enriched=enriched,
            source_hash=row["source_hash"],
            written_at=row["written_at"],
            base=row["base"],
            title=row["title"],
            servings=row["servings"],
        )
        rerated += 1
    return removed, rerated


def _with_own_overrides(base_row: dict[str, Any], variant_row: sqlite3.Row) -> dict[str, Any]:
    """The base as an own version shows it: its own title and servings where it has them."""
    keys: tuple[str, ...] = ("title", "servings")
    overrides: dict[str, Any] = {
        key: variant_row[key]
        for key in keys
        if key in variant_row.keys() and variant_row[key] is not None  # noqa: SIM118 -- sqlite3.Row
    }
    return {**base_row, **overrides}


def _score_all(
    batch: list[tuple[sqlite3.Row, WrittenVariant, dict[str, Any]]], score_many: ScoreMany
) -> list[dict[str, Any] | Exception]:
    """One scorer run for all; if that fails, one by one so one bad variant stays alone."""
    inputs = [scorer_in for _, _, scorer_in in batch]
    if not inputs:
        return []
    try:
        return list(score_many(inputs))
    except Exception:
        results: list[dict[str, Any] | Exception] = []
        for item in inputs:
            try:
                results.append(score_many([item])[0])
            except Exception as exc:
                results.append(exc)
        return results


def _failed_under(conn: sqlite3.Connection, key: str, stamp: str) -> bool:
    row = conn.execute("SELECT value FROM ingest_meta WHERE key = ?", (key,)).fetchone()
    return row is not None and row[0] == stamp


def _mark_failed(conn: sqlite3.Connection, key: str, stamp: str, reason: object) -> None:
    _log.warning("%s not re-rated: %s", key.removeprefix(_FAILED_PREFIX), reason)
    conn.execute("INSERT OR REPLACE INTO ingest_meta (key, value) VALUES (?, ?)", (key, stamp))
