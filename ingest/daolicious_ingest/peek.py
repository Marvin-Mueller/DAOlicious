"""peek.py -- What a link leads to, shown before the person adds the recipe (ADR 0095).

Reads the page once with the scraper of the import (same URL rules, robots.txt, size caps)
and prints one line: ``Peek: {"title": ..., "image": ..., "ingredients": 9, "minutes": 40}``.
Nothing is stored or rated. A page that cannot be read ends with an ``Error-Code:`` line like
the import's and exit code 1. The picture is a small inline JPEG: the app's content policy
lets no page load pictures from other sites, and the reader's address stays with us.
"""

from __future__ import annotations

import argparse
import base64
import io
import json
from collections.abc import Callable
from typing import Any

from PIL import Image

from daolicious_ingest.importer import error_code
from daolicious_ingest.scrape_web import fetch_bytes, scrape_any

#: Larger pictures are left out; a preview must be quick.
MAX_IMAGE_BYTES = 6 * 1024 * 1024
#: Pictures with more pixels are not decoded (decompression bombs, memory of the machine).
MAX_PIXELS = 30_000_000
#: Longest side of the picture in the preview, sharp at twice the pixel density.
IMAGE_SIDE = 720


def _fetch_image(url: str) -> bytes:
    data, _charset = fetch_bytes(url, MAX_IMAGE_BYTES, "image/*", timeout=6)
    return data


def small_picture(data: bytes) -> str | None:
    """*data* as a small ``data:`` JPEG, or None when it is no readable picture."""
    try:
        with Image.open(io.BytesIO(data)) as image:
            if image.width * image.height > MAX_PIXELS:
                return None
            image.draft("RGB", (IMAGE_SIDE, IMAGE_SIDE))
            small = image.convert("RGB")
    except (OSError, ValueError, Image.DecompressionBombError):
        return None
    small.thumbnail((IMAGE_SIDE, IMAGE_SIDE))
    out = io.BytesIO()
    small.save(out, format="JPEG", quality=72)
    return "data:image/jpeg;base64," + base64.b64encode(out.getvalue()).decode("ascii")


def peek(
    url: str,
    *,
    scrape: Callable[[str], dict[str, Any]] = scrape_any,
    fetch_image: Callable[[str], bytes] = _fetch_image,
) -> dict[str, Any]:
    """Title, picture, number of ingredients and minutes of the recipe at *url*."""
    recipe = scrape(url)
    picture = None
    if image_url := recipe.get("image_url"):
        try:
            picture = small_picture(fetch_image(str(image_url)))
        except (OSError, ValueError):
            picture = None  # the picture is a bonus, the title says enough
    return {
        "title": recipe["title"],
        "image": picture,
        "ingredients": len(recipe["ingredients"]),
        "minutes": recipe.get("total_time_minutes"),
    }


def main(argv: list[str] | None = None) -> int:
    """CLI: ``python -m daolicious_ingest.peek <url>``."""
    parser = argparse.ArgumentParser(description="Show what recipe a link leads to.")
    parser.add_argument("url")
    args = parser.parse_args(argv)
    try:
        found = peek(args.url)
    except Exception as exc:  # any scraper failure ends in a reason, never in a stack trace
        print(f"Error-Code: {error_code(exc)}")
        return 1
    print("Peek: " + json.dumps(found))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
