"""label_extract.py -- Read a product label photo into an ingredient list to check.

When Open Food
Facts does not know a scanned barcode or has no German ingredient list, the person
photographs the label. This module turns the photo into the product name, brand, size,
the serving size as printed (``label-serving-size``: the small-amounts class of 13d needs
it), the German ingredient list as printed and the "may contain" allergens. The web app shows
it on a check form; only the checked text is rated (``product_import --label``).

Design constraints (CLAUDE.md, ADR 0001/0011/0032):
  - Ingest only: a background job in a draft folder (``kind.txt`` = ``label``), never at
    runtime.
  - One Claude request per photo (``ANTHROPIC_API_KEY``); without a key the code is
    ``llm_off``. Photos are shrunk first (``file_blocks``).
  - Nothing is guessed: a list that is not printed in German stays empty, and the person
    types it or takes another photo. The upload is deleted by the web app once read.

Writes ``label.json`` into the draft folder; the CLI is ``extract_draft``.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.draft_media import MAX_FILE_BYTES, MAX_FILES, beside_blocks, file_blocks
from daolicious_ingest.found_so_far import FoundSoFar, finished_parts
from daolicious_ingest.label_traces import TRACE_TRAIT_NAMES
from daolicious_ingest.llm_answer import ask_claude
from daolicious_ingest.llm_role import DEFAULT_MODEL

#: Longest ingredient list kept (labels of compound products run to about 1500 characters).
MAX_INGREDIENTS_CHARS = 4000
#: Longest name, brand and size kept.
MAX_FIELD_CHARS = 120

_SYSTEM_PROMPT = """\
You read the packaging of one food product from a photo for a household with food
intolerances. Copy exactly what is printed, never guess or correct:
- name: the product name as printed (add "laktosefrei" only when the package says so),
- brand and quantity (package size such as "500 g") if printed, else empty,
- serving_size: the serving the producer gives, as printed (such as "Portion 30 g" or
  "1 Riegel (25 g)"), usually from the nutrition table's "pro Portion" column; empty when
  none is printed (never the package size, never your own estimate),
- ingredients: the German ingredient list as printed, without the leading word
  "Zutaten:", with brackets, percentages and commas exactly as on the label; empty when
  no German list is readable on the photo (do not translate another language),
- traces: the allergens of a "may contain" or "Kann Spuren von ... enthalten" statement
  or of a note that the factory also processes them ("Hergestellt in einem Betrieb, der auch
  ... verarbeitet"), as the given names only; empty when there is none. Wheat, Rye, Buckwheat
  and PineNuts only when the statement names them (spelt counts as Wheat, triticale as
  Wheat and Rye), never because it says gluten or nuts; Gluten next to Rye only when it says
  gluten or other cereals too.
If the photo shows no food packaging at all, answer label false."""

_OUTPUT_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "label": {"type": "boolean"},
        "name": {"type": "string"},
        "brand": {"type": "string"},
        "quantity": {"type": "string"},
        "serving_size": {"type": "string"},
        "ingredients_text": {"type": "string"},
        "trace_traits": {"type": "array", "items": {"type": "string", "enum": TRACE_TRAIT_NAMES}},
    },
    "required": [
        "label",
        "name",
        "brand",
        "quantity",
        "serving_size",
        "ingredients_text",
        "trace_traits",
    ],
    "additionalProperties": False,
}


def to_label(answer: dict[str, Any]) -> dict[str, Any]:
    """The checked-form fields from the model answer: trimmed, capped, known traces only."""
    if not answer.get("label"):
        raise DraftError("not_label", "no food packaging on the photo")
    traces = answer.get("trace_traits") or []
    known = sorted({t for t in traces if isinstance(t, str) and t in TRACE_TRAIT_NAMES})
    return {
        "name": _field(answer.get("name"), MAX_FIELD_CHARS),
        "brand": _field(answer.get("brand"), MAX_FIELD_CHARS),
        "quantity": _field(answer.get("quantity"), MAX_FIELD_CHARS),
        "serving": _field(answer.get("serving_size"), MAX_FIELD_CHARS),
        "ingredients": _field(answer.get("ingredients_text"), MAX_INGREDIENTS_CHARS),
        "traces": known,
    }


def _named(answer: dict[str, Any]) -> tuple[str, list[Any]]:
    """Product and ingredients of a label that is still being read."""
    if not answer.get("label"):
        return "", []
    # While the name itself is being written there is nothing after it yet.
    name = str(answer["name"]) if "brand" in answer else ""
    return name, finished_parts(answer.get("ingredients_text"), ",")


def extract_label(
    draft_dir: Path,
    *,
    client: Any = None,  # noqa: ANN401 -- Claude client or test double
    model: str = DEFAULT_MODEL,
) -> dict[str, Any]:
    """Read the label photo in ``draft_dir/input`` and write ``label.json``."""
    folder = draft_dir / "input"
    inputs = sorted(folder.glob("*")) if folder.is_dir() else []
    if not inputs:
        raise DraftError("not_label", "nothing to read")
    if len(inputs) > MAX_FILES or any(p.stat().st_size > MAX_FILE_BYTES for p in inputs):
        raise DraftError("too_large")
    if client is None:
        raise DraftError("llm_off")
    prompt = {"type": "text", "text": "Read this product label."}
    answer = ask_claude(
        client,
        model,
        [*file_blocks(inputs), *beside_blocks(draft_dir), prompt],
        system=_SYSTEM_PROMPT,
        schema=_OUTPUT_SCHEMA,
        so_far=FoundSoFar(draft_dir, _named, cut_texts=True),
        fast=True,
    )
    label = to_label(answer)
    (draft_dir / "label.json").write_text(json.dumps(label, ensure_ascii=False), encoding="utf-8")
    return label


def _field(value: object, limit: int) -> str:
    """One line of text: label line breaks carry no meaning (commas separate ingredients)."""
    return " ".join(str(value or "").split())[:limit]
