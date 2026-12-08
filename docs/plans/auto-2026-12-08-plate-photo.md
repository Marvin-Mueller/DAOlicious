# Log by plate photo (wish 38b)

Status: built · 2026-12-08 · origin: automatic (developer agent), wish 38b (`plate-photo`).
Design: [auto-2026-12-08-plate-photo-design.md](auto-2026-12-08-plate-photo-design.md),
[ADR 0061](../adr/0061-plate-photo-matches-own-recipes.md) (with its 38b amendment).

## Problem and benefit
Logging a meal means typing on the phone after eating, the step people skip. The meal sheet
now offers today's planned and cooked dishes first, and a photo of the plate narrows the own
recipes down to three, so a meal is logged in one or two taps.

## Alternatives considered
- A new "cooked on" date written by the cooking mode (ADR 0061 as first written): rejected
  for the stored "Tolerated it?" answers and stars, which already carry their day.
- The Python job reading the recipe DB and building the candidate list itself: rejected;
  the order rules (plan, favourites, diary) live in the web app, which writes the list into
  the draft folder at upload. Python stays a pure "photo + list in, ids out" step.
- A new job kind with its own importer method: rejected; the plate folder is one more
  `kind.txt` of the draft reader (`extract_draft`), like receipts, so `IRecipeImporter`
  and its fakes stay as they are.

## Fit (developer.md 4b)
1. **Flow and navigation:** everything happens in the diary's existing meal sheet. Order:
   chips "Heute geplant oder gekocht", "Foto vom Teller", then the text field. After the
   photo, the candidates take the place of the chips ("Ist es eines davon?" plus "Keins
   davon", a label that puts the cursor into the text field). No new page, tab or setting.
2. **Concepts:** cooked today comes from the stored answers; the picked candidate logs a
   recipe meal exactly as a planned chip does. The plate folder is a draft folder like
   menu and receipt photos.
3. **Design system:** sheet, `chip-choices`/`chip`, the photo import's upload button
   (`label.btn.btn--secondary.upload`, `data-upload`, `data-resize`), `progress`,
   `Notice`, `hint`, `data-autorefresh`, `data-open`. Nothing new for `/design`.
4. **Code architecture:** the sheet moved into its own component (`DiaryMealSheet.razor`;
   the page stays well under the size limit) and became a `div` popover with two forms:
   the upload keeps the sheet open, the meal form saves and closes it (`data-close-sheet`),
   chips post the meal form through their `form` attribute. Pure ordering in
   `Diary/PlateCandidates.cs`, upload in `Diary/PlateEndpoints.cs`, folder handling in
   `Import/DraftStore.Plate.cs`, job kind `MatchPlate` run by the draft reader,
   `ingest/daolicious_ingest/plate_photo.py`. No DB or data-contract change.

## Design
- Upload `/tagebuch/teller` (antiforgery by form binding, photos only, 15 MB, the diary
  must be visible to the account): stores the photo, `person.txt` and
  `plate-candidates.json` (planned today, cooked today, favourites, logged in the last 30
  days, then by title; at most 150 with up to 8 ingredient names, basics left out), queues
  `MatchPlate`, redirects to `/tagebuch?person=…&teller=<folder>&auftrag=<job>`.
- The page opens the sheet (`data-open`) and shows "Foto wird erkannt …" with
  `data-autorefresh` while the job runs, then the candidates, "Kein eigenes Rezept
  erkannt" or a failure text with "Nochmals versuchen".
- Python asks once with a schema whose ids are an enum of the sent ids, drops ids outside
  the list, keeps three, writes `candidates.json`, deletes the photo in a `finally`; the
  worker deletes the input folder again. Without a key the button is hidden and the job
  answers `llm_off`.
- Logging a candidate posts `teller=<folder>` with the meal; the folder is deleted. A plate
  folder older than 24 h is no longer offered; the draft store's 3-day sweep removes it.

## Test strategy
- .NET unit: candidate order, cap, cooked today, logged since, ingredient names; plate
  folders per person, match, delete, expiry.
- .NET endpoint: chips planned then cooked, no button without a key, upload stores the list
  and queues the job, failure and nothing-found texts, candidates and logging deletes the
  folder, PDFs refused, missing token refused.
- Python: schema enum, ids outside the list dropped and capped, photo gone on success,
  failure and without key, CLI dispatch on `kind.txt`.
- E2E (phone, fresh household with the Claude fixture): photo, candidates, "Keins davon"
  focuses the text field, a chip logs the meal and closes the sheet.

## Risks
- A wrong candidate first: the person always picks, "Keins davon" is one tap away.
- Cost: one vision call per photo, started by a person.

## Acceptance criteria
- With a key, a plate photo offers up to three own recipes and a tap logs one; the photo
  does not survive the job. Without a key nothing changes except the "cooked today" chips.

## Out of scope
Keeping photos, nutrition from photos, dishes that are not stored recipes.
