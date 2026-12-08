"""step_media.py -- Pictures and videos per step from schema.org ``HowToStep``
(docs/features/step-media.md, wish 41b).

Ingest side only. ``extract`` reads the page's ``recipeInstructions`` (``HowToSection`` is
flattened) and keeps per step the first image URL and the first video URL. It keeps them
only when the page lists exactly as many steps as were stored; otherwise nothing, because a
picture on the wrong step is worse than none. ``download`` stores the pictures next to the
recipe image (``recipe-images/<id>-s<n>.<ext>``, same SSRF-safe fetch and size cap); videos
are never downloaded, they stay a link to the source. The result is the ``step_media_json``
column: one ``{"image": "/recipe-images/…" | null, "video": "https://…" | null}`` per step,
or NULL when the recipe has none. The runtime only reads it.
"""

from __future__ import annotations

import shutil
from collections.abc import Callable
from pathlib import Path
from typing import Any
from urllib.parse import urljoin, urlsplit

#: Most step pictures stored per recipe (the volume is small, docs/features/step-media.md decision 2).
MAX_IMAGES = 20

#: Above this share of used disk space, step pictures are skipped (the recipe still imports).
MAX_DISK_USE = 0.9

_VIDEO_KEYS = ("contentUrl", "embedUrl", "url")


def from_scraper(scraper: Any, url: str, step_count: int) -> list[dict[str, str | None]] | None:  # noqa: ANN401 -- duck-typed recipe-scrapers object
    """``extract`` over the schema.org data a recipe-scrapers object holds, if any."""
    try:
        data = scraper.schema.data
    except Exception:  # no schema.org data (dedicated scraper, test double, …)
        return None
    if not isinstance(data, dict):
        return None
    return extract(data.get("recipeInstructions"), url, step_count)


def extract(instructions: Any, url: str, step_count: int) -> list[dict[str, str | None]] | None:  # noqa: ANN401 -- raw JSON-LD
    """Image and video URL per step, or None when there are none or the steps do not align."""
    steps = list(_steps(instructions))
    if step_count == 0 or len(steps) != step_count:
        return None
    media = [
        {"image_url": _first_url(s.get("image"), url), "video_url": _video_url(s.get("video"), url)}
        for s in steps
    ]
    if not any(m["image_url"] or m["video_url"] for m in media):
        return None
    return media


def download(
    media: list[dict[str, str | None]] | None,
    image_dir: str,
    recipe_id: str,
    *,
    fetch_fn: Callable[[str], bytes] | None = None,
    disk_use: Callable[[str], float] | None = None,
) -> list[dict[str, str | None]] | None:
    """Store the step pictures and return the ``step_media_json`` value (None = nothing).

    A failed download drops that picture, never the import. ``fetch_fn`` and ``disk_use``
    are injectable so tests never touch the network or the real disk.
    """
    # Imported here: recipe_images reaches the network through scrape_web, which imports us.
    from daolicious_ingest.recipe_images import download_recipe_image  # noqa: PLC0415

    if not media:
        return None
    room = (disk_use if disk_use is not None else _disk_use)(image_dir) < MAX_DISK_USE
    stored: list[dict[str, str | None]] = []
    images = 0
    for n, item in enumerate(media, start=1):
        image = None
        if room and images < MAX_IMAGES and (image_url := item.get("image_url")):
            image = download_recipe_image(
                image_url, image_dir, f"{recipe_id}-s{n}", fetch_fn=fetch_fn
            )
            images += image is not None
        stored.append({"image": image, "video": item.get("video_url")})
    if not any(s["image"] or s["video"] for s in stored):
        return None
    return stored


def _steps(value: Any) -> Any:  # noqa: ANN401 -- raw JSON-LD
    """The ``HowToStep`` objects with text, in order; sections are flattened.

    Plain strings count as steps too (a page mixing both still aligns by count).
    """
    if isinstance(value, list):
        for item in value:
            yield from _steps(item)
    elif isinstance(value, dict):
        if "itemListElement" in value:
            yield from _steps(value["itemListElement"])
        elif str(value.get("text") or value.get("name") or "").strip():
            yield value
    elif isinstance(value, str) and value.strip():
        yield {}


def _first_url(value: Any, base: str) -> str | None:  # noqa: ANN401 -- raw JSON-LD
    """First http(s) URL of an image value: string, ``ImageObject`` or a list of them."""
    if isinstance(value, list):
        return next((u for v in value if (u := _first_url(v, base))), None)
    if isinstance(value, dict):
        value = value.get("url") or value.get("contentUrl")
    if not isinstance(value, str) or not value.strip():
        return None
    absolute = urljoin(base, value.strip())
    return absolute if urlsplit(absolute).scheme in {"http", "https"} else None


def _video_url(value: Any, base: str) -> str | None:  # noqa: ANN401 -- raw JSON-LD
    """First http(s) link of a ``VideoObject`` (content, embed or page URL) or a plain URL."""
    if isinstance(value, list):
        return next((u for v in value if (u := _video_url(v, base))), None)
    if isinstance(value, dict):
        return next((u for key in _VIDEO_KEYS if (u := _first_url(value.get(key), base))), None)
    return _first_url(value, base)


def _disk_use(image_dir: str) -> float:
    """Share of the volume in use; 0 when it cannot be read (then nothing is skipped)."""
    path = Path(image_dir)
    while not path.exists() and path != path.parent:
        path = path.parent
    try:
        usage = shutil.disk_usage(path)
    except OSError:
        return 0.0
    return usage.used / usage.total if usage.total else 0.0
