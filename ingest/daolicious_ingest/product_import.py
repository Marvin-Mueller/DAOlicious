"""product_import.py -- Fetch one product from Open Food Facts, rate it, store it.

ADR 0032: a product is a recipe whose every line is load-bearing. The job asks Open Food
Facts for exactly one barcode (no search, no bulk download), splits the German ingredient
text into lines (``products.py``), rates the lines with the same C# scorer as recipe lines
(role ``defining``, no substitute: you cannot take an ingredient out of a product) and
writes one row into ``products``. The runtime only reads that row.

Network and scorer are injectable, so tests never touch either.

A product without a usable list at Open Food Facts can come from a household's own label
photo instead (``label_extract.py``): the checked text is rated the same way and stored in
``product_labels`` for that household only.

CLI::

    python -m daolicious_ingest.product_import <barcode> --db data/recipes.db
    python -m daolicious_ingest.product_import <barcode> --label <label.json> --db data/recipes.db \
        [--household <id>]
"""

from __future__ import annotations

import argparse
import json
import logging
import os
import sqlite3
import sys
import time
import urllib.error
import urllib.request
from collections.abc import Callable
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from daolicious_ingest.label_traces import TRACE_TAGS
from daolicious_ingest.product_doses import grams_per_serving
from daolicious_ingest.products import (
    STATE_NOT_FOUND,
    STATE_OK,
    ParsedProduct,
    lookup_code,
    normalise_barcode,
    parse_product,
)
from daolicious_ingest.rules_stamp import current_stamp
from daolicious_ingest.score_bridge import score_recipe
from daolicious_ingest.write_db import HOME_HOUSEHOLD, connect, create_schema

log = logging.getLogger(__name__)

DEFAULT_API_URL = "https://world.openfoodfacts.org/api/v2/product/{code}.json"
# The E2E run points this at a closed local port, so tests never ask Open Food Facts and
# every lookup ends the same way ("could not look it up"), with or without a network.
API_URL = os.environ.get("DAOLICIOUS_PRODUCT_API_URL") or DEFAULT_API_URL
# Open Food Facts asks every client to name itself (AppName/Version (contact)).
USER_AGENT = "DAOlicious/1.0 (recipe tool; +https://github.com/Marvin-Mueller/DAOlicious)"
TIMEOUT_S = 10.0
# Only the fields the rating needs; keeps the answer small.
FIELDS = (
    "code,product_name,product_name_de,brands,quantity,lang,ingredients_text,"
    "ingredients_text_de,traces_tags,labels_tags,categories_tags,last_modified_t,serving_size,"
    "serving_quantity,serving_quantity_unit"
)

#: (status, body) for one GET; status 0 = no answer (timeout, connection).
HttpGet = Callable[[str], tuple[int, bytes]]
ScoreFn = Callable[[dict[str, Any]], dict[str, Any]]


class ProductFetchError(RuntimeError):
    """Open Food Facts did not answer usably (after one retry on a server error)."""


def http_get(url: str) -> tuple[int, bytes]:
    """One GET with the tool's User-Agent and a timeout; never raises for HTTP errors."""
    request = urllib.request.Request(
        url, headers={"User-Agent": USER_AGENT, "Accept": "application/json"}
    )
    try:
        with urllib.request.urlopen(request, timeout=TIMEOUT_S) as response:
            return response.status, response.read()
    except urllib.error.HTTPError as error:
        return error.code, error.read() if error.fp else b""
    except (urllib.error.URLError, TimeoutError, OSError) as error:
        log.warning("Open Food Facts not reachable: %s", error)
        return 0, b""


def fetch_product(
    barcode: str, get: HttpGet = http_get, pause: Callable[[float], None] = time.sleep
) -> dict[str, Any] | None:
    """The decoded product answer, or None when Open Food Facts does not know the barcode.

    Retries once on a server error or no answer; a 404 is an answer ("not found").
    """
    url = API_URL.format(code=lookup_code(barcode)) + "?fields=" + FIELDS
    for attempt in (1, 2):
        status, body = get(url)
        if status == 404:  # noqa: PLR2004 -- HTTP status
            return None
        if status == 200:  # noqa: PLR2004 -- HTTP status
            try:
                payload = json.loads(body.decode("utf-8"))
            except (UnicodeDecodeError, json.JSONDecodeError) as error:
                raise ProductFetchError("Open Food Facts sent no JSON") from error
            return payload if isinstance(payload, dict) else None
        if attempt == 1 and (status == 0 or status >= 500):  # noqa: PLR2004
            pause(2.0)
            continue
        break
    raise ProductFetchError(f"Open Food Facts answered {status}")


def rate_payload(
    barcode: str, payload: dict[str, Any] | None, score: ScoreFn = score_recipe
) -> dict[str, Any]:
    """Read and rate one product answer; the row keeps what it was read from (``source``)."""
    row = rate_product(parse_product(barcode, payload), score=score)
    row["source"] = source_of(payload)
    return row


def source_of(payload: dict[str, Any] | None) -> dict[str, Any] | None:
    """The fields the rating reads, as they came; None when there is no product."""
    product = (payload or {}).get("product")
    if not isinstance(product, dict) or (payload or {}).get("status") == 0:
        return None
    return {key: product[key] for key in FIELDS.split(",") if key in product} or None


def rate_product(parsed: ParsedProduct, score: ScoreFn = score_recipe) -> dict[str, Any]:
    """Score the lines as load-bearing recipe lines; returns the row to store.

    Products without a usable German list are stored without scoring, with their state.
    """
    if parsed.state != STATE_OK:
        return rated_row(parsed, None)
    return rated_row(parsed, score(scorer_input(parsed)))


def rated_row(parsed: ParsedProduct, enriched: dict[str, Any] | None) -> dict[str, Any]:
    """The row of a product from what the scorer answered (None = it was not asked)."""
    row: dict[str, Any] = {
        "barcode": parsed.barcode,
        "name": parsed.name,
        "brand": parsed.brand,
        "quantity": parsed.quantity,
        "state": parsed.state,
        "lines": [line.to_dict() for line in parsed.lines],
        "flags": [],
        "unknown": [],
        "traces": parsed.traces,
        "coverage": None,
        "lactose_free": parsed.lactose_free_claim,
        "flags_version": None,
        "source_modified": parsed.source_modified,
        "source": None,
    }
    if enriched is None:
        return row
    unknown = [str(name) for name in enriched.get("unknown_ingredients") or []]
    unknown_lines = sum(1 for line in parsed.lines if line.canonical_name in set(unknown))
    row["flags"] = [_without_substitutes(flag) for flag in enriched.get("flags", [])]
    row["unknown"] = unknown
    row["coverage"] = round(1 - unknown_lines / len(parsed.lines), 4)
    row["flags_version"] = enriched.get("flags_version")
    return row


def scorer_input(parsed: ParsedProduct) -> dict[str, Any]:
    """The product as a one-serving recipe whose every line is load-bearing."""
    # Upper bound of each line per serving from the label order (13d); the scorer classes
    # it like a recipe line of a one-serving dish. Without a bound the line has no amount.
    grams = grams_per_serving(parsed.lines, parsed.serving_grams)
    return {
        "id": f"product-{parsed.barcode}",
        "title": parsed.name or parsed.barcode,
        "source_url": f"https://world.openfoodfacts.org/product/{parsed.barcode}",
        "report_unknown": True,
        "full_label": True,
        "servings": 1,
        "ingredients": [
            {
                "raw": line.raw,
                "canonical_name": line.canonical_name,
                "amount": amount,
                "unit": None if amount is None else "g",
                "role": "defining",
                "heat": line.heat,
            }
            for line, amount in zip(parsed.lines, grams, strict=True)
        ],
    }


#: The columns a rating writes, in the order of ``rated_values``.
RATED_COLUMNS = (
    "name",
    "brand",
    "quantity",
    "state",
    "lines_json",
    "flags_json",
    "unknown_json",
    "traces_json",
    "coverage",
    "lactose_free",
    "flags_version",
    "rules_stamp",
    "source_json",
)


def rated_values(row: dict[str, Any]) -> tuple[Any, ...]:
    """The values of ``RATED_COLUMNS``, shared by ``products`` and ``product_labels``."""
    source = row.get("source")
    return (
        row["name"],
        row["brand"],
        row["quantity"],
        row["state"],
        json.dumps(row["lines"], ensure_ascii=False),
        json.dumps(row["flags"], ensure_ascii=False),
        json.dumps(row["unknown"], ensure_ascii=False),
        json.dumps(row["traces"], ensure_ascii=False),
        row["coverage"],
        1 if row["lactose_free"] else 0,
        row["flags_version"],
        row.get("rules_stamp") or current_stamp(),
        None if source is None else json.dumps(source, ensure_ascii=False),
    )


def upsert_product(conn: sqlite3.Connection, row: dict[str, Any], fetched_at: str) -> None:
    """Write one product row (INSERT OR REPLACE). Commit is the caller's job."""
    conn.execute(
        """
        INSERT OR REPLACE INTO products (
            barcode, name, brand, quantity, state, lines_json, flags_json, unknown_json,
            traces_json, coverage, lactose_free, flags_version, rules_stamp, source_json,
            source_modified, fetched_at
        ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
        """,
        (row["barcode"], *rated_values(row), row["source_modified"], fetched_at),
    )


def import_product(  # noqa: PLR0913 -- distinct injection points, like pipeline.run_pipeline
    code: str,
    db_path: str,
    *,
    get: HttpGet = http_get,
    score: ScoreFn = score_recipe,
    now: Callable[[], str] | None = None,
    pause: Callable[[float], None] = time.sleep,
) -> dict[str, Any]:
    """Fetch, rate and store one barcode; returns the stored row.

    Raises ValueError for an invalid barcode and ProductFetchError when Open Food Facts
    could not be asked; in both cases nothing is written.
    """
    barcode = normalise_barcode(code)
    payload = fetch_product(barcode, get=get, pause=pause)
    row = rate_payload(barcode, payload, score=score)
    fetched_at = (now or _utc_now)()
    conn = connect(db_path)
    try:
        create_schema(conn)
        if row["state"] == STATE_NOT_FOUND and (kept := _stored_answer(conn, barcode)):
            # A refresh that Open Food Facts no longer answers keeps the stored answer: a
            # product that was rated stays rated instead of turning into "not found".
            log.info("Open Food Facts no longer knows %s; keeping the stored answer", barcode)
            conn.execute(
                "UPDATE products SET fetched_at = ? WHERE barcode = ?", (fetched_at, barcode)
            )
            row = {**row, **kept}
        else:
            upsert_product(conn, row, fetched_at)
        conn.commit()
    finally:
        conn.close()
    return row


def import_label(  # noqa: PLR0913 -- distinct injection points, like import_product
    code: str,
    label_path: str,
    db_path: str,
    *,
    household: str = HOME_HOUSEHOLD,
    score: ScoreFn = score_recipe,
    now: Callable[[], str] | None = None,
) -> dict[str, Any]:
    """Rate and store the checked text of a label photo (``label.json``); returns the row.

    The text goes through the same parser as an Open Food Facts answer (German list, traces,
    lactose-free claim), so both sources rate alike. It is stored for ``household`` only
    (``product_labels``): one household's label never becomes another's answer. Raises
    ValueError for an invalid barcode, a label without an ingredient list or a barcode Open
    Food Facts already has a German list for; then nothing is written.
    """
    barcode = normalise_barcode(code)
    label = json.loads(Path(label_path).read_text(encoding="utf-8"))
    ingredients = str(label.get("ingredients") or "").strip()
    if not ingredients:
        raise ValueError("the label has no ingredient list")
    traces = {str(t) for t in label.get("traces") or []}
    payload = {
        "status": 1,
        "product": {
            "product_name_de": str(label.get("name") or "").strip(),
            "brands": str(label.get("brand") or "").strip(),
            "quantity": str(label.get("quantity") or "").strip(),
            # The serving as printed (label-serving-size): read in grams like Open Food Facts'
            # ``serving_size`` text, so the label order bounds each line per serving (13d).
            "serving_size": str(label.get("serving") or "").strip(),
            "ingredients_text_de": ingredients,
            "traces_tags": [tag for tag, trait in TRACE_TAGS.items() if trait in traces],
        },
    }
    row = rate_payload(barcode, payload, score=score)
    conn = connect(db_path)
    try:
        if has_german_list(conn, barcode):
            # The scan sheet offers the photo only without a German list; a stale sheet or a
            # hand-made request must not put free text next to a rated Open Food Facts list.
            raise ValueError("Open Food Facts has a German list for this product")
        create_schema(conn)
        upsert_label(conn, row, household, (now or _utc_now)())
        conn.commit()
    finally:
        conn.close()
    return row


def has_german_list(conn: sqlite3.Connection, barcode: str) -> bool:
    """Whether the stored Open Food Facts row of ``barcode`` is rated from a German list."""
    exists = conn.execute(
        "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'products'"
    ).fetchone()
    return bool(
        exists
        and conn.execute(
            "SELECT 1 FROM products WHERE barcode = ? AND state = ?", (barcode, STATE_OK)
        ).fetchone()
    )


def upsert_label(
    conn: sqlite3.Connection, row: dict[str, Any], household: str, saved_at: str
) -> None:
    """Insert or replace the household's label row of a product (schema 13)."""
    conn.execute(
        """
        INSERT OR REPLACE INTO product_labels (
            household_id, barcode, name, brand, quantity, state, lines_json, flags_json,
            unknown_json, traces_json, coverage, lactose_free, flags_version, rules_stamp,
            source_json, saved_at
        ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
        """,
        (household, row["barcode"], *rated_values(row), saved_at),
    )


def _stored_answer(conn: sqlite3.Connection, barcode: str) -> dict[str, Any] | None:
    """State and coverage of a stored row that is more than "not found", else None."""
    found = conn.execute(
        "SELECT state, coverage FROM products WHERE barcode = ? AND state <> ?",
        (barcode, STATE_NOT_FOUND),
    ).fetchone()
    return {"state": found[0], "coverage": found[1]} if found else None


def _without_substitutes(flag: dict[str, Any]) -> dict[str, Any]:
    """A product line cannot be swapped: drop the scorer's substitution candidates."""
    return {**flag, "suggested_substitution": None, "alternatives": []}


def _utc_now() -> str:
    return datetime.now(UTC).replace(microsecond=0).isoformat()


def main(argv: list[str] | None = None) -> int:
    """argparse entry point: one barcode into the DB."""
    parser = argparse.ArgumentParser(description="DAOlicious: one product from Open Food Facts")
    parser.add_argument("barcode", help="EAN-8, UPC-A, EAN-13 or GTIN-14")
    parser.add_argument("--db", default="data/recipes.db", help="Path to the SQLite database")
    parser.add_argument("--label", help="Checked label.json of a label photo instead of a lookup")
    parser.add_argument(
        "--household", default=HOME_HOUSEHOLD, help="Household the label photo belongs to"
    )
    args = parser.parse_args(argv)
    try:
        if args.label:
            row = import_label(args.barcode, args.label, args.db, household=args.household)
        else:
            row = import_product(args.barcode, args.db)
    except (ValueError, OSError, json.JSONDecodeError, ProductFetchError) as error:
        print(f"Error: {error}", file=sys.stderr)
        return 1
    print(f"Done: {row['barcode']} -> {row['state']}, coverage={row['coverage']}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
