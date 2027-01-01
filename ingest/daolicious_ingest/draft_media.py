"""Uploaded photos and PDFs as content blocks for a request to Claude."""

from __future__ import annotations

import base64
from pathlib import Path
from typing import Any

from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.shrink_photo import shrink_image

MAX_FILES = 6
MAX_FILE_BYTES = 15 * 1024 * 1024
_API_IMAGE_LIMIT = 5 * 1024 * 1024
_IMAGE_TYPES = {".jpg": "image/jpeg", ".jpeg": "image/jpeg", ".png": "image/png",
                ".webp": "image/webp", ".gif": "image/gif", ".heic": "image/heic"}  # fmt: skip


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


def beside_blocks(draft_dir: Path) -> list[dict[str, Any]]:
    """What else a reader's photo shows (``beside.txt``, ADR 0095)."""
    path = draft_dir / "beside.txt"
    others = path.read_text(encoding="utf-8").split() if path.is_file() else []
    if not others:
        return []
    text = (
        f"Something else is in the picture too and is read separately: {', '.join(others)}. Leave "
        "out its words, and do not count them as missing. When it is not clear whether a line "
        "belongs to yours, keep the line."
    )
    return [{"type": "text", "text": text}]


def _b64(data: bytes) -> str:
    return base64.b64encode(data).decode("ascii")
