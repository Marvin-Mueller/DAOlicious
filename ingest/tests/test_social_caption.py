"""Instagram links: normalised post address for oEmbed, screenshots when no caption comes."""

from __future__ import annotations

from pathlib import Path
from typing import Any

import pytest

from daolicious_ingest.extract_draft import DraftError, extract
from daolicious_ingest.social_caption import SocialPost, fetch_social_post, instagram_post_url

# What tokenless instagram_oembed returns today (2026-12-12): a placeholder, no caption.
_EMPTY_EMBED = (
    '<blockquote class="instagram-media" data-instgrm-captioned><div><a href="x">'
    "View this post on Instagram</a></div></blockquote>"
)


def test_share_link_goes_to_oembed_as_it_is() -> None:
    seen: list[str] = []

    def fetch(url: str) -> dict[str, Any]:
        seen.append(url)
        return {"html": _EMPTY_EMBED}

    post = fetch_social_post("https://www.instagram.com/share/BAXHHRX20Q", fetch_json=fetch)
    assert seen == [
        "https://graph.facebook.com/v25.0/instagram_oembed?url="
        "https%3A%2F%2Fwww.instagram.com%2Fshare%2FBAXHHRX20Q"
    ]
    assert post.caption == ""


def test_post_link_is_normalised_without_tracking() -> None:
    seen: list[str] = []

    def fetch(url: str) -> dict[str, Any]:
        seen.append(url)
        return {"html": _EMPTY_EMBED}

    post = fetch_social_post("https://instagram.com/koch/reel/DAbc/?igsh=1", fetch_json=fetch)
    assert post.url == "https://www.instagram.com/reel/DAbc/"


@pytest.mark.parametrize(
    ("url", "expected"),
    [
        ("https://www.instagram.com/p/C1x/", "https://www.instagram.com/p/C1x/"),
        ("https://m.instagram.com/reels/C1x?utm_source=ig", "https://www.instagram.com/reel/C1x/"),
        ("https://www.instagram.com/tv/C1x", "https://www.instagram.com/tv/C1x/"),
        ("https://www.instagram.com/share/reel/BAX/", None),
        ("https://www.instagram.com/koch/", None),
        ("https://www.tiktok.com/@koch/video/1", None),
    ],
)
def test_instagram_post_url(url: str, expected: str | None) -> None:
    assert instagram_post_url(url) == expected


def _empty(url: str) -> SocialPost:
    return SocialPost(url=url, caption="")


def test_instagram_without_caption_asks_for_screenshots(tmp_path: Path) -> None:
    (tmp_path / "url.txt").write_text("https://www.instagram.com/share/BAXHHRX20Q")
    with pytest.raises(DraftError) as err:
        extract(tmp_path, client=object(), fetch_post=_empty)
    assert err.value.code == "no_caption_instagram"


def test_tiktok_without_caption_asks_for_text(tmp_path: Path) -> None:
    (tmp_path / "url.txt").write_text("https://www.tiktok.com/@koch/video/1")
    with pytest.raises(DraftError) as err:
        extract(tmp_path, client=object(), fetch_post=_empty)
    assert err.value.code == "no_caption"


def test_unsafe_social_link_fails_the_draft(tmp_path: Path) -> None:
    (tmp_path / "url.txt").write_text("http://help.instagram.com:8080/x")
    (tmp_path / "text.txt").write_text("Rezept mit genug Text " * 5)
    with pytest.raises(DraftError) as err:
        extract(tmp_path, client=object())
    assert err.value.code == "invalid_url"
