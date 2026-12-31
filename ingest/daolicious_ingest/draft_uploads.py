"""The uploads of a draft folder, checked before anything reads them."""

from __future__ import annotations

from pathlib import Path

from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.extract_draft import MAX_FILE_BYTES, MAX_FILES


def uploads_of(draft_dir: Path) -> list[Path]:
    """The uploaded photos or PDFs of a draft folder; fails without any or with too much."""
    folder = draft_dir / "input"
    inputs = sorted(folder.glob("*")) if folder.is_dir() else []
    if not inputs:
        raise DraftError("not_recipe", "nothing to read")
    if len(inputs) > MAX_FILES or any(p.stat().st_size > MAX_FILE_BYTES for p in inputs):
        raise DraftError("too_large")
    return inputs
