"""product_rerate.py -- Bring the ratings of scanned products up to date, without fetching.

The product side of ``rerate.py`` (ADR 0019, ADR 0032 item 7): every row of ``products`` and
``product_labels`` whose ``rules_stamp`` differs from the installed rules is rated again.

- A row that keeps what it was read from (``source_json``, schema 19) goes through the whole
  import again, only without the lookup: splitting, traces, lactose-free claim, amounts.
- A row from before that has only its lines. They are named and rated anew; the serving size is
  worked out from the grams of a flagged line with a printed share (without one no line counts
  as a small amount until the product is fetched again), and the traces stay as they were read.

Barcode, household and the dates (``fetched_at``, ``saved_at``, ``source_modified``) stay: the
data is as old as before, only the rules are new.
"""

from __future__ import annotations

import json
import sqlite3
from collections.abc import Callable
from dataclasses import dataclass
from typing import Any

from daolicious_ingest.heat_state import HEATED, UNKNOWN, is_heated_product
from daolicious_ingest.logs import get_logger
from daolicious_ingest.product_import import (
    RATED_COLUMNS,
    rated_row,
    rated_values,
    scorer_input,
)
from daolicious_ingest.products import (
    LACTOSE_FREE_MARK,
    STATE_OK,
    ParsedProduct,
    ProductLine,
    label_name,
    mark_lactose_free,
    parse_product,
)
from daolicious_ingest.score_bridge import score_each

_log = get_logger(__name__)

ScoreMany = Callable[[list[dict[str, Any]]], list[dict[str, Any]]]

BATCH_SIZE = 25
_FAILED_PREFIX = "rerate_failed:"
#: ``flags_version`` that stores rye among the traces; before it "wheat" could hide rye.
_RYE_VERSION = 11
#: Most grams lost between a line's amount and the stored one: the scorer gets three decimals and
#: keeps one, halves up. Just below 0.0495, so that the result rounds to the stored grams again.
_LOST_BY_ROUNDING = 0.0494999
_COLUMNS = (
    "name",
    "brand",
    "quantity",
    "lines_json",
    "flags_json",
    "traces_json",
    "lactose_free",
    "flags_version",
    "source_json",
)
_SET = ", ".join(f"{column} = ?" for column in RATED_COLUMNS)


@dataclass(frozen=True)
class _Row:
    """One stale row: its table and primary key, and what is stored."""

    table: str
    key: dict[str, str]
    stored: dict[str, Any]

    @property
    def meta_key(self) -> str:
        """The row's key in ``ingest_meta`` when it could not be rated."""
        return ":".join((_FAILED_PREFIX + self.table, *self.key.values()))


def rerate_products(
    conn: sqlite3.Connection, stamp: str, score_many: ScoreMany, batch_size: int = BATCH_SIZE
) -> int:
    """Rate every product row again whose stamp differs from *stamp*; returns how many.

    A row that cannot be rated keeps its answer and is retried after the next rule change.
    """
    rows = _stale(conn, "products", ("barcode",), stamp)
    rows += _stale(conn, "product_labels", ("household_id", "barcode"), stamp)
    rated = 0
    for start in range(0, len(rows), batch_size):
        rated += _rerate_batch(conn, rows[start : start + batch_size], stamp, score_many)
        conn.commit()  # per batch: a stopped machine resumes where it left off
    return rated


def _stale(
    conn: sqlite3.Connection, table: str, key_columns: tuple[str, ...], stamp: str
) -> list[_Row]:
    """Rows with a list to read that were rated with other rules, without known failures."""
    columns = (*key_columns, *_COLUMNS)
    found = conn.execute(
        # table and columns are literals of this module, never input.
        f"SELECT {', '.join(columns)} FROM {table} "
        "WHERE (rules_stamp IS NULL OR rules_stamp <> ?) "
        "AND (state = ? OR source_json IS NOT NULL) "
        f"ORDER BY {', '.join(key_columns)}",
        (stamp, STATE_OK),
    ).fetchall()
    stored = [dict(zip(columns, row, strict=True)) for row in found]
    rows = [_Row(table, {k: row[k] for k in key_columns}, row) for row in stored]
    failed = {
        key
        for (key,) in conn.execute(
            "SELECT key FROM ingest_meta WHERE key LIKE ? AND value = ?",
            (_FAILED_PREFIX + "%", stamp),
        )
    }
    return [row for row in rows if row.meta_key not in failed]


def _rerate_batch(
    conn: sqlite3.Connection, rows: list[_Row], stamp: str, score_many: ScoreMany
) -> int:
    parsed: list[tuple[_Row, ParsedProduct]] = []
    for row in rows:
        try:
            parsed.append((row, _parse(row.stored)))
        except (ValueError, TypeError, KeyError, AttributeError) as exc:
            _mark_failed(conn, row, stamp, exc)

    to_score = [product for _, product in parsed if product.state == STATE_OK]
    scored = iter(score_each([scorer_input(product) for product in to_score], score_many))
    rated = 0
    for row, product in parsed:
        enriched = next(scored) if product.state == STATE_OK else None
        if isinstance(enriched, Exception):
            _mark_failed(conn, row, stamp, enriched)
            continue
        source = row.stored["source_json"]
        new = {
            **rated_row(product, enriched),
            "source": None if source is None else json.loads(source),
            "rules_stamp": stamp,
        }
        conn.execute(
            # Table and column names are literals of the ingest, never input.
            f"UPDATE {row.table} SET {_SET} "
            f"WHERE {' AND '.join(f'{column} = ?' for column in row.key)}",
            (*rated_values(new), *row.key.values()),
        )
        rated += 1
    return rated


def _parse(stored: dict[str, Any]) -> ParsedProduct:
    if stored["source_json"] is not None:
        source = json.loads(stored["source_json"])
        return parse_product(stored["barcode"], {"status": 1, "product": source})
    stored_lines = json.loads(stored["lines_json"])
    lines = _named_anew(stored_lines, bool(stored["lactose_free"]))
    if not lines:
        raise ValueError("Stored product has no lines.")
    return ParsedProduct(
        barcode=stored["barcode"],
        state=STATE_OK,
        name=stored["name"],
        brand=stored["brand"],
        quantity=stored["quantity"],
        lines=lines,
        traces=_traces(json.loads(stored["traces_json"]), stored["flags_version"]),
        lactose_free_claim=bool(stored["lactose_free"]),
        serving_grams=_serving(stored_lines, json.loads(stored["flags_json"])),
    )


def _serving(lines: list[dict[str, Any]], flags: list[dict[str, Any]]) -> float | None:
    """The serving the flags' grams were counted from, or None when no line tells.

    Only a top-level line with its own printed share tells it (grams = share of the serving).
    A serving too large is safe, one too small is not, so each line answers with the most its
    rounded grams can stand for. No answer is then below the real serving, and the lowest is the
    closest. It gives its line the same stored grams again, so repeated updates do not add up.
    """
    names = [line.get("canonical_name") for line in lines]
    shares = {
        line["canonical_name"]: line["percent"]
        for line in lines
        if line.get("percent")
        and not line.get("nested")
        and names.count(line["canonical_name"]) == 1
    }
    servings = [
        (flag["grams"] + _LOST_BY_ROUNDING) * 100 / shares[flag["canonical_name"]]
        for flag in flags
        if flag.get("grams") and flag.get("canonical_name") in shares
    ]
    return min(servings, default=None)


def _named_anew(stored: list[dict[str, Any]], lactose_free: bool) -> list[ProductLine]:
    """The stored lines with the names and heat states of today's rules."""
    # Every line heated = the product's category said so, which is not stored; else it was
    # the line's own name, and that is read again. Known limit: a product whose only lines were
    # heated by name ("Tomatenmark") looks the same and stays heated until it is fetched again.
    whole = all(line.get("heat") == HEATED for line in stored)
    lines = []
    for item in stored:
        raw = str(item["raw"])
        printed = raw.removesuffix(LACTOSE_FREE_MARK) if lactose_free else raw
        name = label_name(printed)
        line = ProductLine(
            raw=printed,
            canonical_name=name,
            percent=item.get("percent"),
            nested=bool(item.get("nested")),
            heat=HEATED if whole or is_heated_product(name) else UNKNOWN,
        )
        lines.append(mark_lactose_free(line) if lactose_free else line)
    return lines


def _traces(stored: list[str], flags_version: int | None) -> list[str]:
    """The stored traces; one read before the rye trait still leaves the grain open.

    The app adds that for older rows (``GrainKinds.OldTracesMayBeRye``), but a re-rated row
    carries the new version, so the open grain has to be stored.
    """
    old = flags_version is None or flags_version < _RYE_VERSION
    if old and {"Gluten", "Wheat"} <= set(stored) and not {"Rye", "Open"} & set(stored):
        return [*stored, "Open"]
    return stored


def _mark_failed(conn: sqlite3.Connection, row: _Row, stamp: str, reason: object) -> None:
    _log.warning("%s: %s", row.meta_key.removeprefix(_FAILED_PREFIX), reason)
    conn.execute(
        "INSERT OR REPLACE INTO ingest_meta (key, value) VALUES (?, ?)", (row.meta_key, stamp)
    )
