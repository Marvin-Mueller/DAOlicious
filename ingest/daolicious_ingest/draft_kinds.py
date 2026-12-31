"""draft_kinds.py -- Hand a draft folder that holds no recipe to the reader of its kind.

Each reader is imported only for its own kind: a job should not load what the others need
(the machine is small), and the readers import ``extract_draft``.
"""

from __future__ import annotations

from pathlib import Path
from typing import Any


def read_kind(kind: str, folder: Path, client: Any, model: str) -> bool:  # noqa: ANN401 -- anthropic client or None
    """Read *folder* when *kind* (its ``kind.txt``) has a reader of its own; False for a recipe."""
    if kind == "receipt":
        from daolicious_ingest.receipt_extract import extract_receipt  # noqa: PLC0415 -- see above

        extract_receipt(folder, client=client, model=model)
    elif kind == "label":
        from daolicious_ingest.label_extract import extract_label  # noqa: PLC0415 -- see above

        extract_label(folder, client=client, model=model)
    elif kind == "plate":
        from daolicious_ingest.plate_photo import match_plate  # noqa: PLC0415 -- see above

        match_plate(folder, client=client, model=model)
    elif kind == "person":
        from daolicious_ingest.person_words import read_person  # noqa: PLC0415 -- see above

        read_person(folder, client=client, model=model)
    elif kind == "design":
        from daolicious_ingest.menu_design import design_menu  # noqa: PLC0415 -- see above

        design_menu(folder, client=client)
    elif kind == "list":
        from daolicious_ingest.shopping_list_extract import extract_list  # noqa: PLC0415 -- see above

        extract_list(folder, client=client, model=model)
    elif kind == "scan":
        from daolicious_ingest.recognise import recognise  # noqa: PLC0415 -- see above

        recognise(folder, client=client)
    elif kind == "stock":
        from daolicious_ingest.stocktake import take_stock  # noqa: PLC0415 -- see above

        take_stock(folder, client=client)
    else:
        return False
    return True
