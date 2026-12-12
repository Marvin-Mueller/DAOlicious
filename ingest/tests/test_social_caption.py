"""Instagram share links: resolved to the post address before oEmbed (no network in tests)."""

from __future__ import annotations

from typing import Any

import pytest

from daolicious_ingest.social_caption import (
    fetch_social_post,
    instagram_post_url,
    resolve_instagram_share,
)

_EMBED = "<blockquote><p>Linsensuppe mit Karotten<br>200 g Linsen</p></blockquote>"


def test_share_link_resolves_to_reel_before_oembed() -> None:
    seen: list[str] = []

    def fetch(url: str) -> dict[str, Any]:
        seen.append(url)
        return {"html": _EMBED}

    post = fetch_social_post(
        "https://www.instagram.com/share/BAXHHRX20Q",
        fetch_json=fetch,
        redirect_target=lambda _u: "https://www.instagram.com/reel/DAbc_12-x/?igsh=xyz",
    )
    assert post.url == "https://www.instagram.com/reel/DAbc_12-x/"
    assert seen == [
        "https://graph.facebook.com/v25.0/instagram_oembed?url="
        "https%3A%2F%2Fwww.instagram.com%2Freel%2FDAbc_12-x%2F"
    ]
    assert post.caption.startswith("Linsensuppe")


@pytest.mark.parametrize(
    "target",
    [
        None,  # no redirect
        "https://www.instagram.com/accounts/login/?next=/share/x",  # login wall
        "https://evil.example/reel/abc/",  # other host
        "http://www.instagram.com/reel/abc/",  # not https
    ],
)
def test_share_link_without_post_target_stays(target: str | None) -> None:
    url = "https://www.instagram.com/share/reel/BAXHHRX20Q"
    assert resolve_instagram_share(url, redirect_target=lambda _u: target) == url


def test_share_link_lookup_error_keeps_link() -> None:
    def broken(_u: str) -> str | None:
        raise OSError("offline")

    url = "https://www.instagram.com/share/BAXHHRX20Q"
    assert resolve_instagram_share(url, redirect_target=broken) == url


def test_post_links_are_not_looked_up() -> None:
    def never(_u: str) -> str | None:
        raise AssertionError("no lookup for a post link")

    url = "https://instagram.com/koch/reel/DAbc/?igsh=1"
    assert (
        resolve_instagram_share(url, redirect_target=never)
        == "https://www.instagram.com/reel/DAbc/"
    )


@pytest.mark.parametrize(
    ("url", "expected"),
    [
        ("https://www.instagram.com/p/C1x/", "https://www.instagram.com/p/C1x/"),
        ("https://m.instagram.com/reels/C1x?utm_source=ig", "https://www.instagram.com/reel/C1x/"),
        ("https://www.instagram.com/tv/C1x", "https://www.instagram.com/tv/C1x/"),
        ("https://www.instagram.com/koch/", None),
        ("https://www.tiktok.com/@koch/video/1", None),
    ],
)
def test_instagram_post_url(url: str, expected: str | None) -> None:
    assert instagram_post_url(url) == expected
