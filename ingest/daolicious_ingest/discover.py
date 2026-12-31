"""discover.py -- Once a night: read a few recipes from an allowed portal and keep what fits.

The recipe list shows in the morning which of them suit the people of the household
(docs/features/discover.md, ADR 0094). This module only finds and rates; who can eat what is
compared at runtime from the stored flags, like for every recipe (ADR 0001).

Rules (ADR 0094):
  - only portals whose terms do not forbid automated reading (``PORTALS``), robots.txt and
    its crawl delay obeyed, a handful of pages per portal and night and never a page twice;
  - a portal whose terms leave only private use open is read when the app names it (``--also``);
    its finds go as soon as it does not;
  - no recipe text is kept: title, address, time and the rating of the lines, never the
    lines as written, the steps or the picture. A tap imports the recipe as usual;
  - a find is dropped after ``KEEP_DAYS``;
  - Fooby's sitemap also gives the names of all its recipes (``web_recipes.py``), which the
    recipe search shows below the household's own.

CLI::

    python -m daolicious_ingest.discover --db data/recipes.db --day 2026-12-24 --also Migusto

A second run for the same day ends after a few queries, so the app may start it after every start.
"""

from __future__ import annotations

import argparse
import random
import re
import sqlite3
import sys
import time
import urllib.robotparser
from collections.abc import Callable, Collection
from dataclasses import dataclass
from datetime import date, timedelta
from typing import Any

from daolicious_ingest import discover_store, web_recipes
from daolicious_ingest.logs import get_logger
from daolicious_ingest.page_backfill import is_transient
from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.score_bridge import score_recipes
from daolicious_ingest.scrape_web import (
    USER_AGENT,
    fetch_bytes,
    recipe_id_for_url,
    scrape_web_recipe,
)
from daolicious_ingest.write_db import connect, create_schema

_log = get_logger(__name__)

#: Recipe pages read per portal and night.
PAGES_PER_NIGHT = 6

#: Days a find stays; a few nights without a fitting one still leave something to show.
KEEP_DAYS = 7

#: Seconds between two requests when robots.txt names no delay.
MIN_DELAY_SECONDS = 10.0

#: A sitemap larger than this is not read (memory of the small machine).
MAX_SITEMAP_BYTES = 8 * 1024 * 1024

MAX_ROBOTS_BYTES = 512 * 1024

#: Fooby builds its sitemap on request and needs over half a minute for it.
FETCH_TIMEOUT_SECONDS = 90.0

#: Tries for robots.txt and the sitemap: without them the whole night is lost.
TRIES = 3

#: The portal turns the server away.
_REFUSED = (401, 403)

#: Refusals in a row that end a try: one can be a page for members, two mean the server.
REFUSALS_IN_A_ROW = 2

#: ``ingest_meta`` key prefix: the last day this portal was done.
_DAY_PREFIX = "discover_day:"
#: ``ingest_meta`` key prefix: this page was asked for once and is never asked for again.
#: The value is the day and the portal, with ``_REFUSED_MARK`` behind it when it refused the page.
_SEEN_PREFIX = "discover_seen:"
_REFUSED_MARK = " refused"
#: ``ingest_meta`` key prefix: the highest recipe number of a portal seen so far.
_NEWEST_PREFIX = "discover_newest:"


@dataclass(frozen=True)
class Portal:
    """A portal that may be read: its sitemap and how its recipe addresses look."""

    name: str
    robots: str
    sitemap: str
    #: Matches a recipe address (group 1), with the portal's running number (group 2,
    #: higher = newer) when the address has one. Without it every night is a draw.
    recipe: re.Pattern[str]
    #: The terms forbid it for public and commercial purposes or there are none: read when named.
    private_use_only: bool = False
    #: The recipe search offers the names of all its recipes. Only for a portal open to everyone
    #: whose addresses ``web_recipes.name_of`` can read: Migusto's end in a number.
    names: bool = False


#: Portals whose terms were read and do not forbid automated reading; the reasons and
#: the ones left out: ADR 0094.
PORTALS = (
    Portal(
        name="Fooby",
        robots="https://fooby.ch/robots.txt",
        sitemap="https://fooby.ch/sitemap.xml",
        recipe=re.compile(r"<loc>(https://fooby\.ch/de/rezepte/(\d+)/[a-z0-9-]+)</loc>"),
        names=True,
    ),
    Portal(
        name="Migusto",
        robots="https://migusto.migros.ch/robots.txt",
        sitemap="https://migusto.migros.ch/de/sitemap.xml",
        recipe=re.compile(r"<loc>(https://migusto\.migros\.ch/de/rezepte/[a-z0-9-]+/(\d+))</loc>"),
        private_use_only=True,
    ),
    Portal(
        name="Swissmilk",
        robots="https://www.swissmilk.ch/robots.txt",
        sitemap="https://www.swissmilk.ch/de/sitemap.xml",
        recipe=re.compile(
            r"<loc>(https://www\.swissmilk\.ch/de/rezepte-kochideen/rezepte/[\w-]+/[a-z0-9-]+/)</loc>"
        ),
        private_use_only=True,
    ),
)


class PortalError(Exception):
    """A portal gave nothing to read tonight; its day stays open for another try."""


Fetch = Callable[[str, int], str]
Scrape = Callable[[str, Callable[[str], bool]], dict[str, Any]]
ScoreMany = Callable[[list[dict[str, Any]]], list[dict[str, Any]]]


def fetch_text(url: str, max_bytes: int) -> str:
    """*url* as text over the ingest's one safe way to the network."""
    data, charset = fetch_bytes(url, max_bytes, compressed=True, timeout=FETCH_TIMEOUT_SECONDS)
    return data.decode(charset or "utf-8", errors="replace")


def _scrape(url: str, allowed: Callable[[str], bool]) -> dict[str, Any]:
    return scrape_web_recipe(url, robots_allows=allowed)


@dataclass(frozen=True)
class Net:
    """The way to the portals; tests pass their own."""

    fetch: Fetch = fetch_text
    scrape: Scrape = _scrape
    sleep: Callable[[float], None] = time.sleep

    def fetch_patiently(self, url: str, max_bytes: int, delay: float) -> str:
        """*url* as text; a dropped connection or a busy server is asked again after *delay*."""
        for _ in range(TRIES - 1):
            try:
                return self.fetch(url, max_bytes)
            except OSError as exc:
                if not is_transient(exc):
                    raise
                self.sleep(delay)
        return self.fetch(url, max_bytes)


def recipe_addresses(portal: Portal, sitemap: str) -> dict[int, str]:
    """The portal's recipe addresses by their running number.

    Without one they count down from -1: never above the newest number, so never "new".
    """
    if portal.recipe.groups > 1:
        return {int(m.group(2)): m.group(1) for m in portal.recipe.finditer(sitemap)}
    addresses = dict.fromkeys(m.group(1) for m in portal.recipe.finditer(sitemap))
    return {-place: address for place, address in enumerate(addresses, start=1)}


def pick(
    addresses: dict[int, str], newest: int, seen: Callable[[str], bool], day: str, limit: int
) -> list[str]:
    """What to read tonight: recipes published since the last night first, then a draw.

    The draw is seeded with the day, so the same night always reads the same pages.
    """
    fresh = sorted((n for n in addresses if n > newest), reverse=True) if newest else []
    rest = sorted(set(addresses) - set(fresh))
    random.Random(day).shuffle(rest)
    chosen: list[str] = []
    for number in [*fresh, *rest]:
        if len(chosen) >= limit:
            break
        if not seen(addresses[number]):
            chosen.append(addresses[number])
    return chosen


def _meta(conn: sqlite3.Connection, key: str) -> str | None:
    row = conn.execute("SELECT value FROM ingest_meta WHERE key = ?", (key,)).fetchone()
    return None if row is None else str(row[0])


def _set_meta(conn: sqlite3.Connection, key: str, value: str) -> None:
    conn.execute("INSERT OR REPLACE INTO ingest_meta (key, value) VALUES (?, ?)", (key, value))


def _known(conn: sqlite3.Connection, url: str) -> bool:
    """Read on an earlier night, or somebody's recipe already."""
    recipe_id = recipe_id_for_url(url)
    return (
        _meta(conn, _SEEN_PREFIX + recipe_id) is not None
        or conn.execute("SELECT 1 FROM recipes WHERE id = ?", (recipe_id,)).fetchone() is not None
    )


def _pages(conn: sqlite3.Connection, mark: str) -> int:
    row = conn.execute(
        "SELECT COUNT(*) FROM ingest_meta WHERE key LIKE ? || '%' AND value = ?",
        (_SEEN_PREFIX, mark),
    ).fetchone()
    return int(row[0])


def _read_today(conn: sqlite3.Connection, portal: Portal, day: str) -> int:
    """Pages of *portal* read by all tries of *day* so far."""
    return _pages(conn, f"{day} {portal.name}")


def _refused_today(conn: sqlite3.Connection, portal: Portal, day: str) -> int:
    return _pages(conn, f"{day} {portal.name}{_REFUSED_MARK}")


def _read_portal(
    conn: sqlite3.Connection, portal: Portal, day: str, net: Net, keep: Callable[..., None]
) -> int:
    """Read tonight's pages of *portal*; returns how many of them *keep* took.

    Every page is written before the next request: a run stopped halfway keeps its finds and
    asks no page twice, and the database is never locked for the app while the network is slow.
    """
    read = f"{day} {portal.name}"
    left = PAGES_PER_NIGHT - _read_today(conn, portal, day) - _refused_today(conn, portal, day)
    if left <= 0 and _read_today(conn, portal, day) == 0:
        raise PortalError("the portal refused every page today")
    newest = int(_meta(conn, _NEWEST_PREFIX + portal.name) or 0)
    robots = urllib.robotparser.RobotFileParser()
    # Unreadable rules mean no: nobody asked for this visit, unlike a link a person pasted.
    rules = net.fetch_patiently(portal.robots, MAX_ROBOTS_BYTES, MIN_DELAY_SECONDS)
    robots.parse(rules.splitlines())

    def allowed(url: str) -> bool:
        return robots.can_fetch(USER_AGENT, url)

    if not allowed(portal.sitemap):
        raise PortalError("robots.txt does not allow the sitemap")
    delay = max(MIN_DELAY_SECONDS, float(robots.crawl_delay(USER_AGENT) or 0))
    net.sleep(delay)
    addresses = recipe_addresses(
        portal, net.fetch_patiently(portal.sitemap, MAX_SITEMAP_BYTES, delay)
    )
    if not addresses:  # an empty answer must not forget the names of yesterday
        raise PortalError("the sitemap names no recipe")
    if portal.names:
        web_recipes.store(conn, portal.name, addresses.values())
        conn.commit()
    stored = 0
    failed: Exception | None = None
    refusals = 0
    for url in pick(addresses, newest, lambda url: _known(conn, url), day, left):
        net.sleep(delay)
        try:
            keep(portal, url, net.scrape(url, allowed))
            stored += 1
        except Exception as exc:  # one page must not end the night
            conn.rollback()
            _log.warning("discover: %s: %s", url, exc)
            if getattr(exc, "code", None) in _REFUSED:
                failed = exc
                refusals += 1
                _set_meta(conn, _SEEN_PREFIX + recipe_id_for_url(url), read + _REFUSED_MARK)
                conn.commit()
                if refusals == REFUSALS_IN_A_ROW:
                    break
                continue
            if is_transient(exc):
                failed = exc
                continue
        refusals = 0
        _set_meta(conn, _SEEN_PREFIX + recipe_id_for_url(url), read)
        conn.commit()
    if _read_today(conn, portal, day) == 0 and (failed or _refused_today(conn, portal, day)):
        raise PortalError(f"no recipe page could be read, last: {failed!r}")
    # After refusals the new recipes not asked for stay at the front of the next night.
    if refusals < REFUSALS_IN_A_ROW:
        _set_meta(conn, _NEWEST_PREFIX + portal.name, str(max([newest, *addresses])))
        conn.commit()
    return stored


def portals(also: Collection[str] = ()) -> list[Portal]:
    """The portals to read; one for private use only when *also* names it."""
    return [p for p in PORTALS if not p.private_use_only or p.name in also]


def _done(conn: sqlite3.Connection, portal: Portal, day: str) -> bool:
    """Without names (first start with their table) the sitemap is read again, but no page twice."""
    return _meta(conn, _DAY_PREFIX + portal.name) == day and not (
        portal.names and web_recipes.is_empty(conn, portal.name)
    )


def discover(
    conn: sqlite3.Connection,
    day: str,
    *,
    also: Collection[str] = (),
    net: Net | None = None,
    score_many: ScoreMany = score_recipes,
) -> int:
    """Read and rate tonight's recipes; returns how many were stored (0 when *day* is done).

    A portal that cannot be reached does not keep the others from being read. It leaves its day
    open, so a later start tries it again.
    """
    oldest = date.fromisoformat(day) - timedelta(days=KEEP_DAYS)
    discover_store.drop_until(conn, oldest.isoformat())
    active = portals(also)
    discover_store.keep_portals(conn, [portal.name for portal in active])
    web_recipes.forget_other_portals(conn, [portal.name for portal in active if portal.names])
    conn.commit()

    def rate_and_store(portal: Portal, url: str, page: dict[str, Any]) -> None:
        # No tie-breaker for the roles: it would send the portal's text to a paid service, for a
        # recipe nobody asked for.
        recipe = build_recipe_dict(url, recipe_id_for_url(url), page)
        rated = score_many([recipe])[0]
        discover_store.store(conn, portal.name, {**rated, "id": recipe["id"]}, day)

    way = net or Net()
    stored = 0
    failures: list[str] = []
    for portal in active:
        if _done(conn, portal, day):
            continue
        try:
            stored += _read_portal(conn, portal, day, way, rate_and_store)
        except Exception as exc:  # whatever one portal answers must not end the others' night
            conn.rollback()
            _log.warning("discover: %s: %r", portal.name, exc)
            failures.append(f"{portal.name}: {exc!r}")
            continue
        _set_meta(conn, _DAY_PREFIX + portal.name, day)
        conn.commit()
    if failures:
        raise PortalError("; ".join(failures))
    return stored


def main() -> None:
    """CLI entry point, started by the web app at night (``DiscoverNightly``)."""
    parser = argparse.ArgumentParser(prog="python -m daolicious_ingest.discover")
    parser.add_argument("--db", default="data/recipes.db", help="Path to the SQLite database.")
    parser.add_argument("--day", required=True, type=date.fromisoformat, help="The local day.")
    parser.add_argument(
        "--also",
        action="append",
        default=[],
        help="A portal that may be read for private use only; repeatable.",
    )
    args = parser.parse_args()
    # A slip in the configuration must not cost the other portals the night, but has to show.
    unknown = sorted(set(args.also) - {p.name for p in PORTALS})
    slip = f"; unknown portal: {', '.join(unknown)}" if unknown else ""
    conn = connect(args.db)
    try:
        create_schema(conn)
        conn.commit()
        day = args.day.isoformat()
        active = portals(args.also)
        if all(_done(conn, portal, day) for portal in active):  # the app asks after every start
            print("Already searched today")
        found = discover(conn, day, also=args.also)
        read = [f"{p.name} {_read_today(conn, p, day)} of {PAGES_PER_NIGHT}" for p in active]
    except PortalError as exc:
        # One line instead of a stack trace: /ops/status shows it.
        sys.exit(f"The search ended early: {exc}{slip}")
    finally:
        conn.close()
    print(f"Discovered: {found}, pages read today: {', '.join(read)}{slip}")


if __name__ == "__main__":
    main()
