"""scrape_chefkoch.py -- Scrape a Chefkoch recipe URL.

Design constraints (CLAUDE.md + iteration-1.md section 6):
  - Respects robots.txt before every fetch.
  - Enforces a configurable rate limit (default >= 2 s between requests).
  - Uses a tool-character User-Agent string.
  - schema.org/Recipe JSON-LD is preferred over raw HTML (recipe-scrapers handles this).
  - All network I/O is routed through an injectable scraper class and a robots-parser
    object so that tests can mock them without touching the network.

No real network calls happen in tests; inject a mock scraper_class and
robots_parser instead (see tests/test_scrape_chefkoch.py).

NOTE on recipe-scrapers under Python 3.14:
    recipe-scrapers 14.x depends on extruct which in turn imports lxml and
    html5lib. These are available as wheels for Python 3.14 on macOS ARM64 as
    of the time of writing (June 2026). If future lxml updates break
    compatibility, wrap the import in a try/except and degrade gracefully.
"""

from __future__ import annotations

import re
import time
import urllib.robotparser
from typing import Any
from urllib.parse import urlparse

from daolicious_ingest.categorize import source_categories
from daolicious_ingest.servings import servings_from_scraper

# Defensive import: recipe-scrapers may break on future Python minor versions.
try:
    from recipe_scrapers import scrape_me as _default_scraper_class

    _RECIPE_SCRAPERS_AVAILABLE = True
except ImportError:  # pragma: no cover
    _RECIPE_SCRAPERS_AVAILABLE = False
    _default_scraper_class = None  # type: ignore[assignment]


# --- Exceptions --------------------------------------------------------------


class RobotsBlockedError(Exception):
    """Raised when robots.txt disallows fetching the target URL."""


# Backward-compatible alias (kept so existing call sites need no change)
RobotsBlocked = RobotsBlockedError


# --- Helpers -----------------------------------------------------------------

# Heading lines some sources prepend to the step list; not actual steps.
_STEP_HEADINGS = frozenset({"zubereitung", "anleitung", "anleitungen", "schritte"})


def normalise_instruction_steps(steps: list[str]) -> list[str]:
    """Trim, drop empty steps, and remove a leading heading-only line.

    Some Chefkoch recipes emit a leading "Zubereitung"/"Anleitung" heading as
    the first list item; it is a heading, not a preparation step.
    """
    cleaned = [step.strip() for step in steps if step.strip()]
    if cleaned and cleaned[0].casefold().rstrip(":") in _STEP_HEADINGS:
        cleaned = cleaned[1:]
    return cleaned


# Chefkoch labels in the ``.ds-preparation-times`` block, mapped to our
# JSON-contract keys.  Matched case-insensitively (casefold).
_PREP_TIME_LABELS: dict[str, str] = {
    "arbeitszeit": "prep_time_minutes",
    "koch-/backzeit": "cook_time_minutes",
    "ruhezeit": "rest_time_minutes",
    "gesamtzeit": "total_time_minutes",
}

#: Keys always present in the times dict, so the JSON contract is stable even
#: when a recipe lists no time at all.
_PREP_TIME_KEYS: tuple[str, ...] = (
    "prep_time_minutes",
    "cook_time_minutes",
    "rest_time_minutes",
    "total_time_minutes",
)


def parse_duration_minutes(text: str | None) -> int | None:
    """Parse a Chefkoch duration label like ``"9 Std. 10 Min."`` into minutes.

    Handles the forms Chefkoch renders in the preparation-times block:
    ``"20 Min."``, ``"1 Std."``, ``"9 Std. 10 Min."``.  Returns ``None`` when no
    hour/minute component is present (e.g. empty string or unexpected text), so
    callers can distinguish "not specified" from "zero".
    """
    if not text:
        return None
    hours = re.search(r"(\d+)\s*Std", text)
    minutes = re.search(r"(\d+)\s*Min", text)
    if hours is None and minutes is None:
        return None
    return (int(hours.group(1)) if hours else 0) * 60 + (int(minutes.group(1)) if minutes else 0)


def extract_preparation_times(soup: Any) -> dict[str, int | None]:  # noqa: ANN401 -- duck-typed BeautifulSoup
    """Extract Arbeits-/Koch-/Ruhe-/Gesamtzeit from the ``.ds-preparation-times`` block.

    Chefkoch's schema.org/JSON-LD is *unreliable* for timing: ``totalTime``
    silently omits the resting time, so recipe-scrapers' ``total_time()`` is
    wrong for any recipe with a Ruhezeit (e.g. a jam whose JSON-LD reports
    ``total=35`` while the real total, including 8 h resting, is 515 min).  The
    complete, correct figures live only in the rendered HTML block, so we parse
    that directly off the scraper's BeautifulSoup tree.

    Always returns all four keys (``None`` when a value is absent), keeping the
    downstream JSON contract stable.  Any structural change on Chefkoch's side
    degrades gracefully to all-``None`` rather than raising.
    """
    times: dict[str, int | None] = dict.fromkeys(_PREP_TIME_KEYS)
    if soup is None:
        return times
    try:
        cells = soup.select(".ds-preparation-times__cell")
    except (AttributeError, TypeError):
        # soup is not a real BeautifulSoup tree (e.g. a test mock) -> no times.
        return times
    for cell in cells:
        time_el = cell.select_one(".ds-preparation-times__time")
        title_el = cell.select_one(".ds-preparation-times__title")
        if time_el is None or title_el is None:
            continue
        key = _PREP_TIME_LABELS.get(title_el.get_text(strip=True).casefold())
        if key is not None:
            times[key] = parse_duration_minutes(time_el.get_text(strip=True))
    return times


def strip_author_suffix(title: str, author: str | None) -> str:
    """Remove a trailing ``" von <author>"`` that Chefkoch appends to titles.

    Chefkoch bakes the uploader's username into the schema.org ``name`` field as
    ``"<recipe name> von <username>"``. The username is also exposed separately
    via ``scraper.author()``, so we strip exactly that suffix -- deterministic
    and safe for recipe names that legitimately contain the word "von".
    """
    if not author:
        return title
    suffix = f" von {author}"
    if title.endswith(suffix):
        return title[: -len(suffix)].rstrip()
    return title


def _safe_author(scraper: Any) -> str | None:  # noqa: ANN401 -- duck-typed scraper
    """Return the recipe author as a non-empty string, or None if unavailable.

    recipe-scrapers exposes ``author()`` on schema.org-backed scrapers, but not
    every source provides it and tests may inject mocks without it, so every
    failure mode degrades to None.
    """
    getter = getattr(scraper, "author", None)
    if not callable(getter):
        return None
    try:
        value = getter()
    except Exception:  # never let author lookup break a scrape
        return None
    if isinstance(value, str) and value.strip():
        return value.strip()
    return None


def _safe_image(scraper: Any) -> str | None:  # noqa: ANN401 -- duck-typed scraper
    """Return the recipe's main image URL, or None if unavailable.

    recipe-scrapers exposes ``image()`` on schema.org-backed scrapers (Chefkoch
    fills schema.org ``image`` with a CDN URL), but not every source provides it
    and tests inject mocks without it, so every failure mode degrades to None.
    """
    getter = getattr(scraper, "image", None)
    if not callable(getter):
        return None
    try:
        value = getter()
    except Exception:  # never let image lookup break a scrape
        return None
    if isinstance(value, str) and value.strip():
        return value.strip()
    return None


# --- Main class --------------------------------------------------------------


class ChefkochScraper:
    """Scrapes a single Chefkoch recipe URL into a normalised dict.

    Parameters
    ----------
    scraper_class:
        Callable ``(url, **kwargs) -> scraper_instance``. Defaults to
        ``recipe_scrapers.scrape_me``. Inject a mock in tests.
        Type is Any because recipe-scrapers has no typed protocol and tests
        inject arbitrary mocks -- ANN401 is intentional here.
    robots_parser:
        An object with a ``can_fetch(user_agent, url) -> bool`` method.
        Inject a mock in tests; live code builds one via
        ``_build_robots_parser()``.
        Type is Any for the same reason as scraper_class.
    rate_limit_seconds:
        Minimum delay between successive calls to ``scrape()``. Default is 2 s
        to be polite to the server (CLAUDE.md ToS constraint).
    """

    #: Tool-character user agent so Chefkoch can identify the traffic source.
    user_agent: str = (
        "DAOlicious/0.1 (recipe ingest tool; "
        "github.com/DAOlicious; "
        "contact: private tool, no commercial use)"
    )

    def __init__(
        self,
        scraper_class: Any = None,  # noqa: ANN401 -- duck-typed, no protocol available
        robots_parser: Any = None,  # noqa: ANN401 -- duck-typed mock injection point
        rate_limit_seconds: float = 2.0,
    ) -> None:
        if scraper_class is None:
            if not _RECIPE_SCRAPERS_AVAILABLE:  # pragma: no cover
                raise ImportError(
                    "recipe-scrapers is not available. Install it with: pip install recipe-scrapers"
                )
            scraper_class = _default_scraper_class
        self._scraper_class = scraper_class
        self._robots_parser = robots_parser
        self.rate_limit_seconds = rate_limit_seconds
        self._last_request_time: float = 0.0

    # -- Public ---------------------------------------------------------------

    def scrape(self, url: str) -> dict[str, Any]:
        """Scrape a Chefkoch recipe URL and return a normalised dict.

        The dict has the following keys:
            title (str):             Recipe title.
            source_url (str):        The original URL.
            ingredients (list[str]): Raw ingredient lines.
            instructions (list[str]): Step texts.

        Raises
        ------
        RobotsBlockedError
            If robots.txt disallows the URL for our user agent.
        """
        self._check_robots(url)
        self._enforce_rate_limit()

        scraper = self._scraper_class(url)
        self._last_request_time = time.monotonic()

        title: str = scraper.title() or ""
        title = strip_author_suffix(title, _safe_author(scraper))
        ingredients: list[str] = scraper.ingredients() or []
        instructions = normalise_instruction_steps(scraper.instructions_list() or [])

        # Timing comes from the rendered HTML, not JSON-LD: Chefkoch's totalTime
        # omits the Ruhezeit (see extract_preparation_times).  recipe-scrapers
        # exposes its parsed tree as ``scraper.soup``.
        times = extract_preparation_times(getattr(scraper, "soup", None))

        return {
            "title": title,
            "source_url": url,
            "ingredients": ingredients,
            "instructions": instructions,
            "image_url": _safe_image(scraper),
            "source_categories": source_categories(scraper),
            "servings": servings_from_scraper(scraper),
            **times,
        }

    # -- Internal -------------------------------------------------------------

    def _check_robots(self, url: str) -> None:
        """Check robots.txt; raise RobotsBlockedError if disallowed."""
        parser = self._robots_parser
        if parser is None:
            parser = _build_robots_parser(url, self.user_agent)
        if not parser.can_fetch(self.user_agent, url):
            raise RobotsBlockedError(
                f"robots.txt disallows fetching {url!r} for user-agent {self.user_agent!r}"
            )

    def _enforce_rate_limit(self) -> None:
        """Sleep if necessary to honour rate_limit_seconds."""
        if self.rate_limit_seconds <= 0:
            return
        elapsed = time.monotonic() - self._last_request_time
        remaining = self.rate_limit_seconds - elapsed
        if remaining > 0:
            time.sleep(remaining)


# --- Module-level convenience function ---------------------------------------


def scrape_recipe(
    url: str,
    scraper_class: Any = None,  # noqa: ANN401 -- duck-typed mock injection point
    robots_parser: Any = None,  # noqa: ANN401 -- duck-typed mock injection point
    rate_limit_seconds: float = 2.0,
) -> dict[str, Any]:
    """Convenience wrapper: create a ChefkochScraper and scrape one URL.

    All parameters are forwarded to ``ChefkochScraper.__init__``.
    Inject ``scraper_class`` and ``robots_parser`` in tests to avoid any
    real network calls.
    """
    scraper = ChefkochScraper(
        scraper_class=scraper_class,
        robots_parser=robots_parser,
        rate_limit_seconds=rate_limit_seconds,
    )
    return scraper.scrape(url)


# --- Helpers -----------------------------------------------------------------


def _build_robots_parser(url: str, user_agent: str) -> urllib.robotparser.RobotFileParser:
    """Fetch and parse robots.txt for the given URL's host.

    This performs a real network request. Only called in production code;
    tests inject a mock robots_parser directly.
    """
    parsed = urlparse(url)
    robots_url = f"{parsed.scheme}://{parsed.netloc}/robots.txt"
    rp = urllib.robotparser.RobotFileParser()
    rp.set_url(robots_url)
    rp.read()
    return rp
