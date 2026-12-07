"""social_caption.py -- Caption of an Instagram or TikTok post via official oEmbed.

Platform rules: no scraping of Instagram or TikTok pages. Both platforms offer
a public oEmbed endpoint without a key (TikTok: ``www.tiktok.com/oembed``,
Meta: tokenless ``instagram_oembed`` since 2026-06). TikTok returns the
caption as ``title``; Instagram's embed HTML carries it inside the blockquote
when the post is public. Anything missing means "ask the person to paste it".

All network I/O goes through an injectable ``fetch_json``; tests never touch the
network.
"""

from __future__ import annotations

import json
import re
import urllib.request
from collections.abc import Callable
from dataclasses import dataclass
from html.parser import HTMLParser
from typing import Any
from urllib.parse import quote, urlsplit

from daolicious_ingest.scrape_web import USER_AGENT, is_social_url, validate_recipe_url

TIKTOK_OEMBED = "https://www.tiktok.com/oembed?url="
INSTAGRAM_OEMBED = "https://graph.facebook.com/v25.0/instagram_oembed?url="

#: Shorter captions cannot hold a recipe ("Rezept in den Kommentaren 👇").
MIN_CAPTION_CHARS = 60

_SPACES_RE = re.compile(r"[ \t]+")


@dataclass(frozen=True)
class SocialPost:
    """What oEmbed tells us about a post."""

    url: str
    caption: str
    author: str | None = None
    thumbnail_url: str | None = None


def _default_fetch_json(url: str) -> dict[str, Any]:
    request = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(request, timeout=15) as response:
        data: dict[str, Any] = json.loads(response.read(1_000_000))
    return data


class _TextExtractor(HTMLParser):
    """Collects text; ``<br>`` and ``</p>`` become line breaks, script and style are dropped.

    A real HTML parser instead of regexes: it handles end tags like ``</script >``
    and unclosed scripts the way browsers do.
    """

    _SKIP = frozenset({"script", "style"})

    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.parts: list[str] = []
        self._skip_depth = 0

    def handle_starttag(self, tag: str, attrs: list[tuple[str, str | None]]) -> None:
        if tag in self._SKIP:
            self._skip_depth += 1
        elif tag == "br":
            self.parts.append("\n")

    def handle_startendtag(self, tag: str, attrs: list[tuple[str, str | None]]) -> None:
        if tag == "br":
            self.parts.append("\n")

    def handle_endtag(self, tag: str) -> None:
        if tag in self._SKIP:
            self._skip_depth = max(0, self._skip_depth - 1)
        elif tag == "p":
            self.parts.append("\n")

    def handle_data(self, data: str) -> None:
        if not self._skip_depth:
            self.parts.append(data)


def html_to_text(markup: str) -> str:
    """Plain text of an embed snippet: line breaks kept, tags and scripts dropped."""
    parser = _TextExtractor()
    parser.feed(markup)
    parser.close()
    text = "".join(parser.parts)
    lines = [_SPACES_RE.sub(" ", line).strip() for line in text.splitlines()]
    return "\n".join(line for line in lines if line)


def _instagram_caption(embed_html: str) -> str:
    """Caption from Instagram's blockquote; drops the 'A post shared by …' footer."""
    text = html_to_text(embed_html)
    lines = [
        line
        for line in text.splitlines()
        if not re.match(r"^(A post shared by|Ein Beitrag geteilt von|View this post on)", line)
    ]
    return "\n".join(lines).strip()


def fetch_social_post(
    url: str, *, fetch_json: Callable[[str], dict[str, Any]] | None = None
) -> SocialPost:
    """Ask the platform's oEmbed endpoint for the caption of *url*.

    Raises ``ValueError`` for links that are not Instagram/TikTok posts and
    ``OSError`` (network) as is; a post without caption returns ``caption=""``.
    """
    url = validate_recipe_url(url)
    if not is_social_url(url):
        raise ValueError(f"Not an Instagram or TikTok link: {url!r}")
    getter = fetch_json if fetch_json is not None else _default_fetch_json
    host = (urlsplit(url).hostname or "").lower()

    if "tiktok" in host:
        data = getter(TIKTOK_OEMBED + quote(url, safe=""))
        caption = str(data.get("title") or "").strip()
    else:
        data = getter(INSTAGRAM_OEMBED + quote(url, safe=""))
        caption = _instagram_caption(str(data.get("html") or ""))

    author = data.get("author_name")
    thumbnail = data.get("thumbnail_url")
    return SocialPost(
        url=url,
        caption=caption,
        author=str(author) if author else None,
        thumbnail_url=str(thumbnail) if isinstance(thumbnail, str) and thumbnail else None,
    )


def caption_is_usable(caption: str) -> bool:
    """True when the caption is long enough to possibly hold a recipe."""
    return len(caption.strip()) >= MIN_CAPTION_CHARS
