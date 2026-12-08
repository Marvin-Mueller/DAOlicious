# Plate photo into the diary: design (wish 38a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 38a
(`plate-photo-design`), direction 38 of [big-directions.md](big-directions.md#38-plate-photo-into-the-diary).
Decision: [ADR 0057](../adr/0057-plate-photo-matches-own-recipes.md).
Mock-up: [`docs/design/mockups/plate-photo.js`](../design/mockups/plate-photo.js).

## Problem and benefit
A food diary only helps when meals are logged, and typing a dish on the phone after
eating is the step people skip. Most meals are dishes the household planned or just cooked;
the rest are often own recipes eaten again. A tap on today's dish, or a photo that narrows
the own recipes down to three, makes logging a few seconds.

## Alternatives considered
Free-text recognition of any dish, nutrition from the photo, keeping the photo, on-device
recognition and logging the best match automatically: all rejected in ADR 0057 with reasons.

## Fit (developer.md 4b)
1. **Flow and navigation:** everything happens in the diary's existing meal sheet
   ("Mahlzeit eintragen"). Order in the sheet: "Heute geplant oder gekocht" chips (the
   planned chips gain the dishes finished in the cooking mode today), then "Foto vom Teller"
   as a secondary button, then the text field. After the photo, the same sheet shows the
   candidates where the chips are. No new page, tab, header button or setting.
2. **Concepts:** a photo match ends in the same recipe meal as a planned chip (snapshot,
   nutrition from the recipe). "Cooked today" is a date in the recipe extras next to
   "Tolerated it?" (the cooking mode's last screen writes it), not a second log. The job
   is one more kind of the existing import jobs with a `DraftStore` folder, like menu and
   receipt photos. No second photo pipeline.
3. **Design system:** existing building blocks only: sheet, `chip-choices` with `chip`,
   the upload button of the photo and receipt import (`label.btn.btn--secondary.upload` with
   the `camera` icon, `data-upload` form with its busy state), `hint`, `Notice`. Nothing new
   to add to `/design`.
4. **Code architecture:** runtime builds the candidate list from stored data (pure
   `PlateCandidates.For(plan, extras, recipes, today)` in `Diary/`); the vision call lives
   in the Python strand (`plate_photo.py`), started as a job; no DB or contract change
   (ADR 0001, ADR 0026 untouched).

## Design (for 38b)
- **Sheet, first look:** chips "Heute geplant oder gekocht" (planned today, then cooked
  today, distinct); below them "Foto vom Teller" (`<input type=file accept=image/*
  capture=environment>` styled as a secondary button) with the hint "Nur den Teller
  fotografieren. Das Foto wird nach dem Erkennen gelöscht." Hidden without
  `ANTHROPIC_API_KEY`.
- **While reading:** the sheet stays open (`data-enhance` post, focus kept) and shows
  "Foto wird erkannt …" as a hint with the busy state of the upload form; a reload of `/tagebuch?teller=<draft>` reopens
  the sheet in the same state.
- **Candidates:** legend "Ist es eines davon?", up to three chips (recipe titles), a quiet
  chip "Keins davon" that focuses the text field. A chip posts `recipeId` to the existing
  `/tagebuch/mahlzeit` with the draft id, which deletes the draft.
- **Nothing found / error:** "Kein eigenes Rezept erkannt. Schreib, was es war." and the text
  field focused; an error in the job says the same with "Nochmals versuchen" (a new photo).
- **Candidate list sent to the job:** planned and cooked today, favourites, recipes logged
  in the last 30 days, then the rest by title; at most 150, each with title and up to eight
  main ingredient names from the stored lines. No people, no verdicts.
- **Python:** `plate_photo.py` reads the draft image, calls `ask_claude` with a schema whose
  `recipe_id` is an enum of the sent ids (plus `none`), writes `candidates.json`, deletes
  the image in a `finally`.

## Architecture
- Web: `Diary/PlateCandidates.cs` (pure), `Diary/PlateEndpoints.cs` (upload, starts the
  job, size and type checks as the photo import), `ImportJobKind.MatchPlate`,
  `DraftStore` kind `plate`; `RecipeExtras.CookedOn` written by the cooking mode's last
  screen. Python: `plate_photo.py`, CLI flag in the importer like `menu_photo.py`.
- The runtime path stays without network; the job runs in the background worker.

## Test strategy (for 38b)
- Unit: `PlateCandidates.For` order, dedupe and cap; `CookedOn` round trip and `IsEmpty`.
- Python: schema enum built from the sent ids, an id outside the list is dropped, the image
  is deleted on success and on an exception, no key = job refused.
- Endpoint: antiforgery, file type and size, the draft belongs to the household.
- E2E (phone): tap "Foto vom Teller" with a test image and a stubbed job result, the sheet
  shows three chips, tap one, the diary day lists the recipe meal; "Keins davon" focuses
  the text field.

## Risks
- A wrong candidate on top: the person always picks, and "Keins davon" is one tap away.
- Costs: one vision call per photo, started by a person only.
- A photo with people on it: the hint asks for the plate only, and the photo is deleted
  after the call.

## Acceptance criteria
- ADR 0057 merged, plan and mock-up in the repo, big-directions.md records the decision;
  38b can be built without new design questions.

## Out of scope
Code (38b), keeping photos, nutrition from photos, recognising dishes that are not stored
recipes, photos of drinks or snacks without a recipe.
