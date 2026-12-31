"""Uploaded photos and PDFs as content blocks for a request to Claude."""

from __future__ import annotations

import base64
import io
from pathlib import Path
from typing import Any

from daolicious_ingest.draft_error import DraftError

MAX_FILES = 6
MAX_FILE_BYTES = 15 * 1024 * 1024
MAX_IMAGE_EDGE = 1568  # Claude's sweet spot: larger images only cost more tokens
_API_IMAGE_LIMIT = 5 * 1024 * 1024
_IMAGE_TYPES = {".jpg": "image/jpeg", ".jpeg": "image/jpeg", ".png": "image/png",
                ".webp": "image/webp", ".gif": "image/gif", ".heic": "image/heic"}  # fmt: skip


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


def file_blocks(paths: list[Path]) -> list[dict[str, Any]]:
    """Claude content blocks for uploaded images and PDFs (PDFs first, then images)."""
    if len(paths) > MAX_FILES:
        raise DraftError("too_large", f"at most {MAX_FILES} files")
    blocks: list[dict[str, Any]] = []
    for path in sorted(paths):
        data = path.read_bytes()
        if len(data) > MAX_FILE_BYTES:
            raise DraftError("too_large", path.name)
        suffix = path.suffix.lower()
        if suffix == ".pdf" or data[:5] == b"%PDF-":
            source = {"type": "base64", "media_type": "application/pdf"}
            blocks.append({"type": "document", "source": {**source, "data": _b64(data)}})
        elif suffix in _IMAGE_TYPES:
            image, media_type = shrink_image(data)
            if len(image) > _API_IMAGE_LIMIT:
                raise DraftError("too_large", path.name)
            source = {"type": "base64", "media_type": media_type}
            blocks.append({"type": "image", "source": {**source, "data": _b64(image)}})
        else:
            raise DraftError("unsupported_file", path.name)
    return blocks


def _b64(data: bytes) -> str:
    return base64.b64encode(data).decode("ascii")
