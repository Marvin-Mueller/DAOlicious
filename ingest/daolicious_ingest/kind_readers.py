"""kind_readers.py -- Who reads a draft folder that holds no recipe (``kind.txt``).

The readers are imported when asked for: they import ``extract_draft``, which asks here, and a run
needs only one of them.
"""

# ruff: noqa: PLC0415, PLR0911 -- one import and one return per reader
from __future__ import annotations

from pathlib import Path
from typing import Any, Protocol


class Reader(Protocol):
    """Reads the folder and writes what it found into it."""

    def __call__(self, folder: Path, /, *, client: Any, model: str) -> object: ...  # noqa: ANN401 -- client


def reader_of(kind: str) -> Reader | None:
    """The reader for *kind*; None when the folder holds a recipe."""
    match kind:
        case "receipt":
            from daolicious_ingest.receipt_extract import extract_receipt

            return extract_receipt
        case "label":
            from daolicious_ingest.label_extract import extract_label

            return extract_label
        case "plate":
            from daolicious_ingest.plate_photo import match_plate

            return match_plate
        case "list":
            from daolicious_ingest.shopping_list_extract import extract_list

            return extract_list
        case "design":
            from daolicious_ingest.menu_design import design_menu

            # These two know the model they need.
            return lambda folder, /, *, client, model: design_menu(folder, client=client)
        case "scan":
            from daolicious_ingest.recognise import recognise

            return lambda folder, /, *, client, model: recognise(folder, client=client)
        case _:
            return None
