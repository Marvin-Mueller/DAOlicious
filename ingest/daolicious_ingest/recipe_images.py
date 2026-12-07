"""recipe_images.py -- Download a recipe's image next to the DB.

Ingest side only: the runtime just serves the stored file. A missing or broken image
never aborts an import. The fetch is injectable, so tests never touch the network.
"""

from __future__ import annotations

from collections.abc import Callable
from pathlib import Path
from urllib.parse import urlparse

from daolicious_ingest.scrape_web import (
    fetch_bytes,
)

# ---------------------------------------------------------------------------
# Image download (ingest-side; runtime only serves the stored file)
# ---------------------------------------------------------------------------

#: Web path prefix under which the Web app serves the downloaded images
#: (see DAOlicious.Web Program.cs StaticFiles mount on data/recipe-images).
_IMAGE_WEB_PREFIX = "/recipe-images"

#: Sub-directory (next to the DB) where downloaded images are stored.
_IMAGE_DIR_NAME = "recipe-images"

_ALLOWED_IMAGE_EXTENSIONS = frozenset({".jpg", ".jpeg", ".png", ".webp", ".gif"})


def _image_extension(url: str) -> str:
    """Return a safe image file extension derived from *url*, defaulting to .jpg."""
    suffix = Path(urlparse(url).path).suffix.lower()
    return suffix if suffix in _ALLOWED_IMAGE_EXTENSIONS else ".jpg"


#: Recipe images larger than this are not stored (the volume is small).
_MAX_IMAGE_BYTES = 10 * 1024 * 1024


def _default_image_fetch(url: str) -> bytes:
    """Fetch an image over the same SSRF-safe path as recipe pages (public
    http(s) hosts only, also after redirects, size-capped)."""
    data, _charset = fetch_bytes(url, _MAX_IMAGE_BYTES, "image/*")
    return data


def download_recipe_image(
    image_url: str,
    image_dir: str,
    recipe_id: str,
    *,
    fetch_fn: Callable[[str], bytes] | None = None,
) -> str | None:
    """Download *image_url* into *image_dir* as ``<recipe_id><ext>`` and return its web path.

    Returns the runtime web path (e.g. ``/recipe-images/chefkoch-123.jpg``) on
    success, or ``None`` on any failure (network error, empty body, write error).
    A missing or broken image must never abort an import — it is optional metadata.

    ``fetch_fn`` is injectable so tests never touch the network.
    """
    effective_fetch = fetch_fn if fetch_fn is not None else _default_image_fetch
    try:
        data = effective_fetch(image_url)
    except Exception:  # an image must never break an import
        return None
    if not data:
        return None

    filename = f"{recipe_id}{_image_extension(image_url)}"
    dest_dir = Path(image_dir)
    try:
        dest_dir.mkdir(parents=True, exist_ok=True)
        (dest_dir / filename).write_bytes(data)
    except OSError:
        return None

    return f"{_IMAGE_WEB_PREFIX}/{filename}"
