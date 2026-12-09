"""markets.py -- Supermarkets near the household from OpenStreetMap (stage 3).

Ingest-side and on demand (like an import): the web app starts this module when
someone taps "Load markets nearby". It asks the public Overpass API once for
supermarkets of the known chains around a *rounded* location and writes
``markets.json`` next to the database. The app only reads that file at runtime.

Privacy: the location is rounded to two decimals (about 1 km) before it leaves
the server; nothing else is sent. Data: (c) OpenStreetMap contributors, ODbL.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
from collections.abc import Callable, Sequence
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from daolicious_ingest import opening_hours
from daolicious_ingest.logs import get_logger

_log = get_logger(__name__)

# Public Overpass instances, tried in order until one gives a complete answer. The main
# instance is often "at capacity" (HTTP 502/504/429, or 200 with an error page), so one
# instance alone fails too often. See ADR 0014.
OVERPASS_URLS: tuple[str, ...] = (
    "https://overpass-api.de/api/interpreter",
    "https://maps.mail.ru/osm/tools/overpass/api/interpreter",
    "https://overpass.private.coffee/api/interpreter",
    "https://overpass.kumi.systems/api/interpreter",
)
# Swiss instance (only Swiss data, fast); first choice for a location in Switzerland.
OVERPASS_CH_URL = "https://overpass.osm.ch/api/interpreter"
CH_BOUNDS = (45.8, 47.85, 5.95, 10.5)  # lat min, lat max, lon min, lon max
USER_AGENT = "DAOlicious/1.0 (private recipe tool; shopping list markets)"
TIMEOUT_S = 25
# Whole run stays below the web app's 85 s process timeout (PythonMarketLoader).
DEADLINE_S = 75
WIDE_RADIUS_M = 10000  # above this, Overpass gets more time per query
MIN_ATTEMPT_S = 5
DEFAULT_RADIUS_M = 3000
MIN_RADIUS_M = 500
MAX_RADIUS_M = 25000
MAX_MARKETS = 200
MAX_LAT = 90
MAX_LON = 180

# Chain key -> name prefixes as used in OSM "brand"/"name" (case-insensitive).
CHAINS: dict[str, tuple[str, ...]] = {
    "migros": ("migros", "migrolino"),
    "coop": ("coop",),
    "denner": ("denner",),
    "aldi": ("aldi",),
    "lidl": ("lidl",),
    "volg": ("volg",),
    "spar": ("spar",),
    "edeka": ("edeka",),
    "rewe": ("rewe",),
    "kaufland": ("kaufland",),
    "penny": ("penny",),
    "netto": ("netto",),
    "norma": ("norma",),
    "globus": ("globus",),
    "manor": ("manor",),
    "landi": ("landi",),
    "alnatura": ("alnatura",),
    "tegut": ("tegut",),
    "billa": ("billa",),
    "hofer": ("hofer",),
    "mpreis": ("mpreis",),
    "denns": ("denn's", "denns"),
    "biocompany": ("bio company",),
}

# Drugstores (OSM shop=chemist) carry many lactose-free and free-from products. They are
# asked for separately: matching their short names ("dm") against every supermarket would
# catch unrelated shops.
DRUGSTORES: dict[str, tuple[str, ...]] = {
    "dm": ("dm",),
    "mueller": ("müller",),
    "rossmann": ("rossmann",),
    "budni": ("budni",),
}
CHAINS.update(DRUGSTORES)

# Kind of shop per chain (wish 48e): where to look for lactose-free and free-from products.
# Every chain is a supermarket unless listed here. The web app reads "kind" from markets.json
# and falls back to the same split for files written before it existed (Shopping/MarketKinds.cs).
KIND_SUPERMARKET = "supermarket"
KIND_DRUGSTORE = "drugstore"
KIND_ORGANIC = "organic"
ORGANIC: frozenset[str] = frozenset({"alnatura", "denns", "biocompany"})


def kind_of(chain: str) -> str:
    """Kind of shop of a chain key: drugstore, organic or supermarket."""
    if chain in DRUGSTORES:
        return KIND_DRUGSTORE
    return KIND_ORGANIC if chain in ORGANIC else KIND_SUPERMARKET


HINT_KINDS = frozenset({"lactose", "gluten"})
HINTS_PATH = Path(__file__).with_name("chain_hints.json")


def load_hints(path: Path = HINTS_PATH) -> dict[str, list[dict[str, Any]]]:
    """Hand-maintained own-brand lines per chain (stage 4), validated: known chain,
    non-empty line, known kinds only. A broken file means no hints, never a failed load."""
    try:
        raw = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return {}
    hints: dict[str, list[dict[str, Any]]] = {}
    for chain, entries in raw.items() if isinstance(raw, dict) else []:
        if chain not in CHAINS or not isinstance(entries, list):
            continue
        for entry in entries:
            if not isinstance(entry, dict):
                continue
            line = str(entry.get("line") or "").strip()
            kinds = [k for k in entry.get("kinds") or [] if k in HINT_KINDS]
            if line and kinds:
                hints.setdefault(chain, []).append({"line": line, "kinds": kinds})
    return hints


def round_location(lat: float, lon: float) -> tuple[float, float]:
    """Rounds to two decimals (~1 km) so the exact address never leaves the server."""
    if (
        not (-MAX_LAT <= lat <= MAX_LAT and -MAX_LON <= lon <= MAX_LON)
        or math.isnan(lat)
        or math.isnan(lon)
    ):
        raise ValueError("location out of range")
    return round(lat, 2), round(lon, 2)


def query_timeout(radius_m: int) -> int:
    """Server-side Overpass timeout: wide searches (a zoomed-out map) need longer."""
    return TIMEOUT_S if radius_m <= WIDE_RADIUS_M else 45


def _pattern(chains: dict[str, tuple[str, ...]]) -> str:
    return "^(" + "|".join(sorted({p for names in chains.values() for p in names})) + ")"


def build_query(lat: float, lon: float, radius_m: int) -> str:
    """Overpass QL for supermarkets and drugstores of the known chains around a point."""
    grocery = _pattern({k: v for k, v in CHAINS.items() if k not in DRUGSTORES})
    drug = _pattern(DRUGSTORES)
    around = f"around:{radius_m},{lat},{lon}"
    shops = '["shop"~"^(supermarket|convenience)$"]'
    return (
        f"[out:json][timeout:{query_timeout(radius_m)}];("
        f'nwr{shops}["brand"~"{grocery}",i]({around});'
        f'nwr{shops}["name"~"{grocery}",i]({around});'
        f'nwr["shop"="chemist"]["brand"~"{drug}",i]({around});'
        f'nwr["shop"="chemist"]["name"~"{drug}",i]({around});'
        ");out center tags;"
    )


def chain_of(tags: dict[str, str]) -> str | None:
    """Chain key for an OSM element, from brand first, then name. Drugstore chains count only
    for drugstores (shop=chemist), grocery chains only for everything else."""
    is_drugstore = tags.get("shop") == "chemist"
    for field in ("brand", "name"):
        value = (tags.get(field) or "").strip().lower()
        for key, prefixes in CHAINS.items():
            if (key in DRUGSTORES) != is_drugstore:
                continue
            if any(value.startswith(p) for p in prefixes):
                return key
    return None


def distance_m(lat1: float, lon1: float, lat2: float, lon2: float) -> int:
    """Great-circle distance in metres (haversine)."""
    r = 6_371_000
    p1, p2 = math.radians(lat1), math.radians(lat2)
    dp, dl = p2 - p1, math.radians(lon2 - lon1)
    a = math.sin(dp / 2) ** 2 + math.cos(p1) * math.cos(p2) * math.sin(dl / 2) ** 2
    return round(2 * r * math.asin(math.sqrt(a)))


def parse_markets(
    payload: dict[str, Any],
    lat: float,
    lon: float,
    hints: dict[str, list[dict[str, Any]]] | None = None,
    limit: int | None = MAX_MARKETS,
) -> list[dict[str, Any]]:
    """Overpass JSON -> sorted list of markets (nearest first, no duplicates), each with the
    hints of its chain."""
    hints = hints or {}
    seen: set[str] = set()
    markets: list[dict[str, Any]] = []
    for el in payload.get("elements", []):
        if not isinstance(el, dict):
            continue
        tags = el.get("tags") or {}
        chain = chain_of(tags)
        point = el if "lat" in el else el.get("center") or {}
        if chain is None or "lat" not in point or "lon" not in point:
            continue
        osm_id = f"{el.get('type', 'node')}/{el.get('id')}"
        if osm_id in seen:
            continue
        seen.add(osm_id)
        hours, hours_complete = opening_hours.parse(tags.get("opening_hours"))
        street = " ".join(x for x in (tags.get("addr:street"), tags.get("addr:housenumber")) if x)
        place = " ".join(x for x in (tags.get("addr:postcode"), tags.get("addr:city")) if x)
        markets.append(
            {
                "id": osm_id,
                "chain": chain,
                "kind": kind_of(chain),
                "name": tags.get("name") or tags.get("brand") or chain.title(),
                "address": ", ".join(x for x in (street, place) if x),
                "openingHours": tags.get("opening_hours") or "",
                "hours": hours,
                "hoursComplete": hours_complete,
                "lat": float(point["lat"]),
                "lon": float(point["lon"]),
                "distanceM": distance_m(lat, lon, float(point["lat"]), float(point["lon"])),
                "hints": hints.get(chain, []),
            }
        )
    markets.sort(key=lambda m: (m["distanceM"], m["name"]))
    return markets if limit is None else markets[:limit]


def is_complete(payload: object) -> bool:
    """False for Overpass answers that only look fine: on overload or timeout Overpass still
    sends HTTP 200, but with a "remark" and no or partial elements."""
    return (
        isinstance(payload, dict)
        and not payload.get("remark")
        and isinstance(payload.get("elements"), list)
    )


def endpoints_for(lat: float, lon: float) -> list[str]:
    """Instances to try for a location: the Swiss one first inside Switzerland."""
    lat_min, lat_max, lon_min, lon_max = CH_BOUNDS
    in_ch = lat_min <= lat <= lat_max and lon_min <= lon <= lon_max
    return [OVERPASS_CH_URL, *OVERPASS_URLS] if in_ch else list(OVERPASS_URLS)


def fetch_one(url: str, query: str, timeout: float) -> dict[str, Any]:
    """One POST to one Overpass instance with timeout and an identifying User-Agent."""
    data = urllib.parse.urlencode({"data": query}).encode()
    headers = {"User-Agent": USER_AGENT, "Accept": "application/json"}
    req = urllib.request.Request(url, data=data, headers=headers)
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        payload: dict[str, Any] = json.loads(resp.read().decode("utf-8"))
        return payload


class OverpassError(Exception):
    """No instance gave a complete answer; the message lists why, per instance."""


def fetch(
    query: str,
    endpoints: Sequence[str] = OVERPASS_URLS,
    send: Callable[[str, str, float], dict[str, Any]] | None = None,
    clock: Callable[[], float] = time.monotonic,
    attempt_s: float = TIMEOUT_S,
) -> dict[str, Any]:
    """First complete answer from the instances in order, within :data:`DEADLINE_S`.

    An instance that errors, times out, answers with something other than JSON (Overpass
    error pages come with HTTP 200) or with an incomplete answer is skipped."""
    send = send or fetch_one
    deadline = clock() + DEADLINE_S
    failures: list[str] = []
    for url in endpoints:
        remaining = deadline - clock()
        if remaining < MIN_ATTEMPT_S:
            failures.append("deadline")
            break
        host = urllib.parse.urlsplit(url).hostname or url
        try:
            payload = send(url, query, min(attempt_s, remaining))
        except urllib.error.HTTPError as exc:
            failures.append(f"{host} HTTP {exc.code}")
            continue
        except (urllib.error.URLError, TimeoutError, OSError, ValueError) as exc:
            failures.append(f"{host} {type(exc).__name__}")
            continue
        if is_complete(payload):
            return payload
        failures.append(f"{host} incomplete")
    raise OverpassError("; ".join(failures))


def write_atomic(path: Path, content: dict[str, Any]) -> None:
    """Writes JSON via a temp file in the same folder, then replaces."""
    path.parent.mkdir(parents=True, exist_ok=True)
    fd, tmp = tempfile.mkstemp(dir=path.parent, suffix=".tmp")
    with os.fdopen(fd, "w", encoding="utf-8") as f:
        json.dump(content, f, ensure_ascii=False, indent=2)
    Path(tmp).replace(path)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Load supermarkets near a location from OSM.")
    parser.add_argument("--lat", type=float, required=True)
    parser.add_argument("--lon", type=float, required=True)
    parser.add_argument("--radius", type=int, default=DEFAULT_RADIUS_M)
    parser.add_argument("--out", required=True)
    parser.add_argument(
        "--origin",
        choices=("location", "map"),
        default="location",
        help="location: around the person (distances shown); map: around a map centre",
    )
    args = parser.parse_args(argv)

    try:
        lat, lon = round_location(args.lat, args.lon)
    except ValueError:
        _log.error("location")
        return 2
    radius = max(MIN_RADIUS_M, min(args.radius, MAX_RADIUS_M))
    try:
        payload = fetch(
            build_query(lat, lon, radius),
            endpoints_for(lat, lon),
            attempt_s=query_timeout(radius) + 5,
        )
    except OverpassError as exc:
        # Keep the last good markets.json instead of replacing it with an empty list.
        _log.error("overpass %s", exc)
        return 3

    found = parse_markets(payload, lat, lon, load_hints(), limit=None)
    markets = found[:MAX_MARKETS]
    if args.origin == "map":
        # Distances from a map centre would read as distances from the person: leave them out.
        for market in markets:
            market["distanceM"] = None
    write_atomic(
        Path(args.out),
        {
            "loadedAt": datetime.now(UTC).isoformat(timespec="seconds"),
            "radiusM": radius,
            "origin": args.origin,
            "truncated": len(found) > MAX_MARKETS,
            "markets": markets,
        },
    )
    print(f"OK {len(markets)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
