# Receipt photo or PDF (wish 11a, stage 2)

Status: built · 2026-12-08 · Origin: automatic (developer agent), wish 11a·
`receipt-photo-pdf` · Decision: [ADR 0030](../adr/0030-receipts-into-paid-prices.md) point 4
and its amendment · Stage 1: #204 (pasted text)

## Problem and benefit

Stage 1 reads pasted receipt text. Many people only have a paper receipt, or a PDF from the
chain's loyalty app that is awkward to copy text out of on a phone. Choosing the PDF or
taking a photo is one tap, and the prices then land in the same check form.

## Alternatives considered

- Reading the file at request time in C#: PDF parsing and vision are expensive and may
  call Claude; ADR 0001/0030 put that in the Python ingest as a background job.
- A second parser for files (Claude returns structured lines): two parsers would drift;
  Claude transcribes to plain receipt text and the existing `ReceiptText` reads it.
- Recipe draft pages for receipts: a receipt is not a recipe; the receipt page already is
  the check step.

## Fit

1. **Flow:** the receipt page (reached from "Note prices") gets one upload button above
   the paste field, the same label-as-button upload as the photo import. While reading, the
   page shows the import status's progress and refreshes itself; then the same check form.
   No new page, tab or setting.
2. **Concepts:** reuses the draft folders of the import (`DraftStore`, ADR 0011), the job
   queue (one new job kind so receipts stay out of the import page's list), the ingest's
   `extract_draft` CLI and Claude helper, and the receipt check form and its marker field.
3. **Design system:** existing upload button, `Notice`, `progress`, `data-autorefresh`;
   one small CSS file for spacing.
4. **Architecture:** ingest strand: `receipt_extract.py` (pypdf for text PDFs, one Claude
   call for photos). Web: `DraftStore.Receipt.cs`, `ReceiptUploadEndpoints` (mapped from the
   price endpoints, no `Program.cs` change), two small components. Runtime path unchanged:
   the page reads a small JSON file and runs the existing pure heuristic.

## Design

- `POST /einkauf/beleg/datei` (antiforgery via form binding): one file, photo or PDF, at
  most 15 MB; problems go back as `?problem=empty|type|large`.
- Draft folder `import-drafts/<id>/` with `input/01.<ext>` and `kind.txt` = `receipt`; job
  `ExtractReceipt` runs `extract_draft --dir`, which hands receipt folders to
  `receipt_extract` and writes `receipt.json` (`text`, `source`); inputs deleted afterwards.
- `/einkauf/beleg?datei=<id>&auftrag=<job>`: text there, then the check form (marker field
  carries the id, saving deletes the folder); job running, then progress with refresh;
  failed or unknown, then a receipt-specific message (no key for photos, no receipt found,
  wrong file, generic) and "Noch ein Kassenzettel".

## Test strategy

Python: text PDF without Claude, photo needs the key, photo transcribed with one request
(privacy prompt, schema), not a receipt, scanned PDF goes to Claude, broken PDF, CLI
dispatch. C#: draft store receipt folders (marked, text after reading, broken JSON,
path-like ids, never open drafts, delete only receipts), page with read text, failed or
unknown job, upload without file. Phone E2E (`receipt-file.fresh.spec.ts`): choose a text
PDF, wait for reading in the real Python job, check form prefilled, save, clean up.

## Risks

- Claude may misread a blurry photo; the person checks every price before saving.
- Text PDFs with odd layouts may put name and price on different lines; the existing
  heuristic then finds fewer lines, and the unmatched lines stay pickable by hand.

## Acceptance criteria

- A text PDF is read without a key and prices land in the check form.
- A photo without a key says clearly that photos need Claude and that PDF or text work.
- The upload is deleted after reading, the folder when saved; nothing else is stored.

## Out of scope

Several files per receipt; reading receipts offline; automatic matching of products beyond
11b/11c; reading receipts from e-mail.
