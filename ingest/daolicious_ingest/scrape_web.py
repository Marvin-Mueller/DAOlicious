"""scrape_web.py -- Read a recipe from any website via schema.org/Recipe.

Chefkoch keeps its own scraper (``scrape_chefkoch``) because its JSON-LD gets
the times wrong. Every other site goes through recipe-scrapers in "wild mode":
sites with a dedicated scraper use it, all others are read from their
schema.org/Recipe JSON-LD or microdata.

Design constraints (CLAUDE.md):
  - Respect robots.txt, identify as a tool (User-Agent), one page per import.
  - The URL comes from a person typing or sharing it, so it is validated
    strictly and never allowed to reach the server's own network (SSRF):
    only http(s), no credentials, no ports other than the default ones, and the
    host must resolve to public addresses.
  - All network I/O is injectable; tests never touch the network.
"""

from __future__ import annotations

import gzip
import hashlib
import http.client
import ipaddress
import re
import socket
import urllib.error
import urllib.request
import urllib.robotparser
from collections.abc import Callable
from http.client import HTTPMessage
from typing import IO, Any, override
from urllib.parse import parse_qsl, urlencode, urlsplit, urlunsplit

from daolicious_ingest.categorize import source_categories
from daolicious_ingest.scrape_chefkoch import (
    ChefkochScraper,
    RobotsBlockedError,
    normalise_instruction_steps,
)
from daolicious_ingest.scrape_chefkoch import scrape_recipe as scrape_chefkoch_recipe
from daolicious_ingest.servings import servings_from_scraper
from daolicious_ingest.step_media import from_scraper as step_media_from_scraper

USER_AGENT = ChefkochScraper.user_agent

#: Pages larger than this are not recipes worth reading (protects memory).
MAX_PAGE_BYTES = 5 * 1024 * 1024

_CHEFKOCH_RECIPE_RE = re.compile(r"^https://www\.chefkoch\.de/rezepte/(\d+)/")

#: Hosts whose posts carry the recipe in a caption, not as schema.org/Recipe.
#: They are never scraped (platform rules); see ``social_caption`` instead.
SOCIAL_HOSTS = frozenset(
    {
        "instagram.com",
        "www.instagram.com",
        "m.instagram.com",
        "tiktok.com",
        "www.tiktok.com",
        "vm.tiktok.com",
        "vt.tiktok.com",
        "m.tiktok.com",
    }
)

_TRACKING_PARAMS = re.compile(r"^(utm_.*|fbclid|gclid|mc_cid|mc_eid|igsh|igshid|si)$")


class RecipeNotFoundError(Exception):
    """The page could be read but holds no recipe we can understand."""


class UnsafeUrlError(ValueError):
    """The URL is malformed or points somewhere the server must not fetch."""


# --- URL rules ---------------------------------------------------------------


def validate_recipe_url(url: str) -> str:
    """Check that *url* is an absolute public http(s) URL and return it stripped.

    Raises ``UnsafeUrlError`` (a ``ValueError``) with a readable reason.
    Host name resolution is checked later, right before fetching.
    """
    url = url.strip()
    parts = urlsplit(url)
    if parts.scheme not in {"http", "https"}:
        raise UnsafeUrlError(f"URL must start with https:// or http://; got: {url!r}")
    if not parts.hostname or "." not in parts.hostname:
        raise UnsafeUrlError(f"URL has no valid host name: {url!r}")
    if parts.username or parts.password:
        raise UnsafeUrlError("URLs with user names or passwords are not accepted.")
    if parts.port not in (None, 80, 443):
        raise UnsafeUrlError(f"Only the default ports are allowed; got: {parts.port}")
    if _is_ip_literal(parts.hostname) and not _is_public_ip(parts.hostname):
        raise UnsafeUrlError(f"URL points to a private address: {parts.hostname}")
    return url


def is_social_url(url: str) -> bool:
    """True for Instagram and TikTok links (recipe lives in the post caption)."""
    host = (urlsplit(url.strip()).hostname or "").lower()
    return host in SOCIAL_HOSTS


def is_chefkoch_url(url: str) -> bool:
    """True for a Chefkoch recipe URL (handled by the dedicated scraper)."""
    return _CHEFKOCH_RECIPE_RE.match(url.strip()) is not None


def canonical_url(url: str) -> str:
    """Normalise *url* for stable IDs: lower-case host without ``www.``, no
    fragment, no tracking parameters, no trailing slash."""
    parts = urlsplit(url.strip())
    host = (parts.hostname or "").lower().removeprefix("www.")
    query = urlencode([(k, v) for k, v in parse_qsl(parts.query) if not _TRACKING_PARAMS.match(k)])
    path = parts.path.rstrip("/") or "/"
    return urlunsplit((parts.scheme.lower(), host, path, query, ""))


def recipe_id_for_url(url: str) -> str:
    """Stable recipe ID for any recipe URL.

    Chefkoch keeps ``chefkoch-<digits>`` (existing rows, browser extension);
    every other site gets ``web-<16 hex>`` from the canonical URL, so importing
    the same page twice updates the same row.
    """
    match = _CHEFKOCH_RECIPE_RE.match(url.strip())
    if match:
        return f"chefkoch-{match.group(1)}"
    digest = hashlib.sha256(canonical_url(url).encode("utf-8")).hexdigest()
    return f"web-{digest[:16]}"


def social_recipe_id(url: str) -> str:
    """Stable recipe ID of a post on Instagram or TikTok."""
    return f"social-{hashlib.sha256(canonical_url(url).encode()).hexdigest()[:16]}"


# --- Fetching ----------------------------------------------------------------


def _is_ip_literal(host: str) -> bool:
    try:
        ipaddress.ip_address(host)
    except ValueError:
        return False
    return True


def _is_public_ip(address: str) -> bool:
    ip = ipaddress.ip_address(address.split("%", 1)[0])  # drop an IPv6 zone id
    if isinstance(ip, ipaddress.IPv6Address) and ip.ipv4_mapped is not None:
        ip = ip.ipv4_mapped
    # is_global excludes private, loopback, link-local, shared (CGNAT), ULA (fdaa::
    # on Fly), reserved and documentation ranges.
    return ip.is_global and not ip.is_multicast


def ensure_public_host(url: str, resolve: Callable[[str], list[str]] | None = None) -> None:
    """Raise ``UnsafeUrlError`` unless every address of the URL's host is public."""
    host = urlsplit(url).hostname or ""
    resolver = resolve if resolve is not None else _resolve
    addresses = resolver(host)
    if not addresses or not all(_is_public_ip(a) for a in addresses):
        raise UnsafeUrlError(f"Host {host!r} does not resolve to a public address.")


def _resolve(host: str) -> list[str]:
    try:
        infos = socket.getaddrinfo(host, None)
    except OSError as exc:
        raise UnsafeUrlError(f"Host {host!r} not found.") from exc
    return [str(info[4][0]) for info in infos]


def _connect_public(
    address: tuple[str, int],
    timeout: float | None = None,
    source_address: tuple[str, int] | None = None,
) -> socket.socket:
    """``socket.create_connection`` that looks the host up once and connects to just that answer."""
    host, port = address
    found = _resolve(host)
    if not found or not all(_is_public_ip(a) for a in found):
        raise UnsafeUrlError(f"Host {host!r} does not resolve to a public address.")
    failed: OSError | None = None
    for ip in dict.fromkeys(found):
        try:
            return socket.create_connection((ip, port), timeout, source_address)
        except OSError as exc:
            failed = exc
    raise failed or OSError(f"No connection to {host!r}")


class _PublicHTTPConnection(http.client.HTTPConnection):
    """Connects only to addresses that were checked for this very connection."""

    def __init__(self, *args: Any, **kwargs: Any) -> None:  # noqa: ANN401 -- http.client's signature
        super().__init__(*args, **kwargs)
        self._create_connection = _connect_public


class _PublicHTTPSConnection(http.client.HTTPSConnection):
    """The same over TLS; the certificate is still checked against the host name."""

    def __init__(self, *args: Any, **kwargs: Any) -> None:  # noqa: ANN401 -- http.client's signature
        super().__init__(*args, **kwargs)
        self._create_connection = _connect_public


class _PublicHTTPHandler(urllib.request.HTTPHandler):
    @override
    def http_open(self, req: urllib.request.Request) -> http.client.HTTPResponse:
        # A configured proxy looks the host up itself; the connection goes to the proxy.
        proxied = req.has_proxy()
        return self.do_open(http.client.HTTPConnection if proxied else _PublicHTTPConnection, req)


class _PublicHTTPSHandler(urllib.request.HTTPSHandler):
    @override
    def https_open(self, req: urllib.request.Request) -> http.client.HTTPResponse:
        proxied = getattr(req, "_tunnel_host", None) is not None
        return self.do_open(http.client.HTTPSConnection if proxied else _PublicHTTPSConnection, req)


class _SafeRedirectHandler(urllib.request.HTTPRedirectHandler):
    """Follow redirects only to public http(s) URLs."""

    @override
    def redirect_request(
        self,
        req: urllib.request.Request,
        fp: IO[bytes],
        code: int,
        msg: str,
        headers: HTTPMessage,
        newurl: str,
    ) -> urllib.request.Request | None:
        validate_recipe_url(newurl)
        ensure_public_host(newurl)
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def fetch_bytes(
    url: str, max_bytes: int, accept: str = "*/*", *, compressed: bool = False, timeout: float = 20
) -> tuple[bytes, str | None]:
    """Download *url* from a public host, following only safe redirects.

    The single way this module (and the image download) reaches the network:
    URL rules, public-address check before the request, on every redirect and for the
    connection itself, and a size cap. *compressed* asks for a gzip answer (a sitemap is
    a sixth of its size then); the cap counts the unpacked bytes. Returns the
    body and its charset. Raises
    ``UnsafeUrlError`` (a ``ValueError``), ``RecipeNotFoundError`` (over the cap) or ``OSError``.
    """
    validate_recipe_url(url)
    ensure_public_host(url)
    opener = urllib.request.build_opener(
        _SafeRedirectHandler, _PublicHTTPHandler, _PublicHTTPSHandler
    )
    headers = {"User-Agent": USER_AGENT, "Accept": accept}
    if compressed:
        headers["Accept-Encoding"] = "gzip"
    request = urllib.request.Request(url, headers=headers)
    with opener.open(request, timeout=timeout) as response:
        packed = compressed and response.headers.get("Content-Encoding") == "gzip"
        body = gzip.GzipFile(fileobj=response) if packed else response
        data: bytes = body.read(max_bytes + 1)
        charset = response.headers.get_content_charset()
    if len(data) > max_bytes:
        raise RecipeNotFoundError(f"{url!r} is larger than {max_bytes} bytes.")
    return data, charset


def fetch_html(url: str) -> str:
    """Download *url* as text (public hosts only, size-limited)."""
    data, charset = fetch_bytes(url, MAX_PAGE_BYTES, "text/html,*/*;q=0.8")
    return data.decode(charset or "utf-8", errors="replace")


def _robots_allows(url: str) -> bool:
    """robots.txt check over the same safe fetch as the page itself."""
    parts = urlsplit(url)
    parser = urllib.robotparser.RobotFileParser()
    try:
        data, charset = fetch_bytes(f"{parts.scheme}://{parts.netloc}/robots.txt", 512 * 1024)
    except urllib.error.HTTPError as exc:
        return exc.code not in {401, 403}  # same rule as RobotFileParser.read()
    except (OSError, ValueError):
        return True  # no readable robots.txt -> no restriction
    parser.parse(data.decode(charset or "utf-8", errors="replace").splitlines())
    return parser.can_fetch(USER_AGENT, url)


# --- Scraping ----------------------------------------------------------------


def _call(scraper: Any, name: str) -> Any:  # noqa: ANN401 -- duck-typed scraper
    """Call an optional scraper getter; any failure means 'not available'."""
    getter = getattr(scraper, name, None)
    if not callable(getter):
        return None
    try:
        return getter()
    except Exception:  # recipe-scrapers raises many kinds for missing fields
        return None


def _minutes(value: Any) -> int | None:  # noqa: ANN401 -- scraper returns int, str or None
    if isinstance(value, bool):
        return None
    if isinstance(value, int):
        return value if value > 0 else None
    if isinstance(value, float):
        return round(value) if value > 0 else None
    return None


def scrape_web_recipe(
    url: str,
    *,
    fetch: Callable[[str], str] | None = None,
    robots_allows: Callable[[str], bool] | None = None,
    parse: Callable[[str, str], Any] | None = None,
) -> dict[str, Any]:
    """Read one recipe page and return the pipeline's raw recipe dict.

    Raises ``RobotsBlockedError`` when robots.txt forbids it, ``UnsafeUrlError``
    for URLs the server must not fetch, and ``RecipeNotFoundError`` when the
    page has no title or no ingredients.
    """
    validate_recipe_url(url)
    allows = robots_allows if robots_allows is not None else _robots_allows
    if not allows(url):
        raise RobotsBlockedError(f"robots.txt disallows fetching {url!r}")

    html = (fetch if fetch is not None else fetch_html)(url)
    parser = parse if parse is not None else _parse_html
    try:
        scraper = parser(html, url)
    except Exception as exc:  # no schema.org recipe, unsupported markup, ...
        raise RecipeNotFoundError(f"No recipe found on {url!r}: {exc}") from exc

    title = str(_call(scraper, "title") or "").strip()
    ingredients = [str(i).strip() for i in (_call(scraper, "ingredients") or []) if str(i).strip()]
    if not title or not ingredients:
        raise RecipeNotFoundError(f"No recipe (title and ingredients) found on {url!r}.")

    image = _call(scraper, "image")
    instructions = normalise_instruction_steps(
        [str(s) for s in (_call(scraper, "instructions_list") or [])]
    )
    return {
        "title": title,
        "source_url": url,
        "ingredients": ingredients,
        "instructions": instructions,
        # Picture and video URLs per step (docs/features/step-media.md); downloaded in import_url.
        "step_media": step_media_from_scraper(scraper, url, len(instructions)),
        "image_url": image.strip() if isinstance(image, str) and image.strip() else None,
        "prep_time_minutes": _minutes(_call(scraper, "prep_time")),
        "cook_time_minutes": _minutes(_call(scraper, "cook_time")),
        "rest_time_minutes": None,
        "total_time_minutes": _minutes(_call(scraper, "total_time")),
        "servings": servings_from_scraper(scraper),
        "source_categories": source_categories(scraper),
        # The page's language ("en-US"); a foreign page is translated into German (ADR 0080).
        "language": page_language(scraper),
    }


def page_language(scraper: Any) -> str | None:  # noqa: ANN401 -- duck-typed scraper
    """The recipe's language: schema.org ``inLanguage`` first, because many German sites
    leave ``<html lang>`` at the theme's "en-US"; the page's ``lang`` otherwise."""
    schema = getattr(getattr(scraper, "schema", None), "data", None)
    declared = schema.get("inLanguage") if isinstance(schema, dict) else None
    if isinstance(declared, list):  # ["de-DE"]
        declared = declared[0] if declared else None
    if isinstance(declared, dict):  # {"@type": "Language", "name": "German"}
        declared = declared.get("alternateName") or declared.get("name")
    if isinstance(declared, str) and declared.strip():
        return declared.strip()
    language = _call(scraper, "language")
    return str(language) if language else None


def _parse_html(html: str, url: str) -> Any:  # noqa: ANN401 -- recipe-scrapers has no typed protocol
    # Imported here: its parsers take about 30 MB, and most ingest jobs read no page.
    from recipe_scrapers import scrape_html  # noqa: PLC0415

    return scrape_html(html, org_url=url, supported_only=False)


def scrape_any(url: str) -> dict[str, Any]:
    """Default scrape function of the import: Chefkoch scraper or any website."""
    if is_chefkoch_url(url):
        return scrape_chefkoch_recipe(url)
    return scrape_web_recipe(url)
