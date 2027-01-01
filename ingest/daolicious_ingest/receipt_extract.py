"""receipt_extract.py -- Read a receipt photo or PDF into plain receipt text.

ADR 0030 point 4: the person uploads a photo or a PDF on
the receipt page, this module turns it into the same kind of text people paste
from the chains' apps, and the web app reads that text with its existing
heuristic (``ReceiptText``) on the check page. Nothing is saved before the
person checks it.

Design constraints (CLAUDE.md, ADR 0001/0011/0030):
  - Ingest only: runs as a background job in a draft folder, never at runtime.
  - PDFs with a text layer (digital receipts from loyalty apps) are read with
    pypdf, without Claude and without a key.
  - Photos and scanned PDFs need one Claude request (``ANTHROPIC_API_KEY``);
    without a key the code is ``llm_off``.
  - Privacy: the transcription asks for item lines, totals, the shop name and
    the date only; loyalty card numbers, payment card digits and cashier names
    are left out. The upload is deleted by the web app once this has run.

Writes ``receipt.json`` (``{"text": ..., "source": "pdf" | "claude"}``, for a customs form
also ``"slip": "stamped" | "open" | "unsure"``) into
the draft folder; the CLI is ``extract_draft`` (``kind.txt`` = ``receipt``).
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.draft_media import MAX_FILES, beside_blocks, file_blocks
from daolicious_ingest.draft_uploads import uploads_of
from daolicious_ingest.found_so_far import FoundSoFar, finished_parts
from daolicious_ingest.llm_answer import ask_claude
from daolicious_ingest.logs import get_logger

_log = get_logger(__name__)

# Copying printed lines needs no large model: nothing was lost in the comparison, in half the
# time (compare_models.py, ADR 0095).
DEFAULT_MODEL = "claude-haiku-5-5"

# Same cap as pasted receipt text in the web app (ReceiptText.MaxLength).
MAX_TEXT_CHARS = 20_000

# A text layer shorter than this is a scan with a stray word, not a receipt.
_MIN_PDF_TEXT_CHARS = 40

# What the customs field of an export slip shows (``DraftStore.PaperSlipOf``).
SLIP_STATES = ("stamped", "open", "unsure")

_SYSTEM_PROMPT = """\
You transcribe a shop receipt (photo or PDF) for a household that notes what it paid.
Write the receipt as plain text, one printed line per line, in the receipt's own
language and spelling, keeping the order: the shop or chain name from the header,
the date, then every item line as "<name as printed> <amount>" with the amount as
printed (for example "Vollmilch UHT 1l 1.65"), discounts and deposits on their own
line, and the total. Leave out loyalty card numbers, payment card digits, cashier
or staff names, addresses, phone numbers and VAT tables. Do not translate,
correct or guess anything that is not printed. If it is not a receipt, answer
with an empty text and receipt false.

A form for the VAT refund at customs counts as a receipt too, alone or together with its
receipt: "Ausfuhr- und Abnehmerbescheinigung", "Ausfuhrkassenzettel", a tax free form.
If it lists no items, write only the shop, the day of purchase and "Total <amount>", and
never the buyer's name, address or passport number, nor the date of a stamp. For such a
form slip says what is in the field for the customs office: "stamped" only when the stamp
of a customs office is clearly there, "open" when that field is clearly empty, "unsure"
otherwise. The stamp or signature of the shop does not count. Without such a form slip
is "none"."""

_OUTPUT_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "receipt": {"type": "boolean"},
        "text": {"type": "string"},
        "slip": {"type": "string", "enum": ["none", *SLIP_STATES]},
    },
    "required": ["receipt", "text", "slip"],
    "additionalProperties": False,
}


def _named(answer: dict[str, Any]) -> tuple[str, list[Any]]:
    """The lines of a receipt that is still being read."""
    return "", finished_parts(answer.get("text"), "\n") if answer.get("receipt") else []


def pdf_text(path: Path) -> str:
    """Text layer of a PDF ("" for scans or unreadable files)."""
    from pypdf import PdfReader  # noqa: PLC0415 -- only needed for PDFs
    from pypdf.errors import PdfReadError  # noqa: PLC0415

    try:
        reader = PdfReader(path)
        pages = [page.extract_text() or "" for page in reader.pages[:MAX_FILES]]
    except (PdfReadError, OSError, ValueError) as exc:
        _log.warning("PDF text not readable: %s", exc)
        return ""
    lines = (line.strip() for page in pages for line in page.splitlines())
    return "\n".join(line for line in lines if line)


def _is_pdf(path: Path) -> bool:
    if path.suffix.lower() == ".pdf":
        return True
    with path.open("rb") as handle:
        return handle.read(5) == b"%PDF-"


def extract_receipt(
    draft_dir: Path,
    *,
    client: Any = None,  # noqa: ANN401 -- Claude client or test double
    model: str = DEFAULT_MODEL,
) -> dict[str, Any]:
    """Read the receipt in ``draft_dir/input`` and write ``receipt.json``."""
    inputs = uploads_of(draft_dir)

    # Digital receipts: the PDF's own text, no Claude needed.
    text = ""
    if all(_is_pdf(p) for p in inputs):
        text = "\n".join(t for t in (pdf_text(p) for p in inputs) if t)
    source = "pdf"
    slip = None
    if len(text) < _MIN_PDF_TEXT_CHARS:
        if client is None:
            raise DraftError("llm_off")
        blocks = [*file_blocks(inputs), *beside_blocks(draft_dir)]
        prompt = {"type": "text", "text": "Transcribe this receipt."}
        answer = ask_claude(
            client,
            model,
            [*blocks, prompt],
            system=_SYSTEM_PROMPT,
            schema=_OUTPUT_SCHEMA,
            so_far=FoundSoFar(draft_dir, _named, cut_texts=True),
        )
        text = str(answer.get("text") or "").strip()
        if not answer.get("receipt") or not text:
            raise DraftError("not_recipe", "no receipt")
        source = "claude"
        slip = answer.get("slip")

    result = {"text": text[:MAX_TEXT_CHARS], "source": source}
    if slip in SLIP_STATES:
        result["slip"] = slip
    (draft_dir / "receipt.json").write_text(
        json.dumps(result, ensure_ascii=False), encoding="utf-8"
    )
    return result
