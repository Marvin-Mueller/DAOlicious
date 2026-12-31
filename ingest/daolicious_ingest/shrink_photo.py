"""shrink_photo.py -- Make a photo small enough for a Claude request."""

from __future__ import annotations

import io

from daolicious_ingest.draft_error import DraftError

MAX_IMAGE_EDGE = 1568  # Claude's sweet spot: larger images only cost more tokens


def shrink_image(data: bytes) -> tuple[bytes, str]:
    """Return a JPEG at most ``MAX_IMAGE_EDGE`` px on the long edge.

    Images Pillow cannot open (e.g. HEIC without plugin) are passed through
    when the API accepts their type and size, else ``unsupported_file``.
    """
    from PIL import Image, ImageOps  # noqa: PLC0415 -- heavy import only when needed

    try:
        with Image.open(io.BytesIO(data)) as opened:
            image = ImageOps.exif_transpose(opened).convert("RGB")
    except OSError as exc:
        raise DraftError("unsupported_file", str(exc)) from exc
    image.thumbnail((MAX_IMAGE_EDGE, MAX_IMAGE_EDGE))
    out = io.BytesIO()
    image.save(out, format="JPEG", quality=85, optimize=True)
    return out.getvalue(), "image/jpeg"
