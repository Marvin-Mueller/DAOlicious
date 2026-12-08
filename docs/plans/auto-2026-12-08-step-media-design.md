# Step photos and videos in the cooking mode: design (wish 41a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 41a
(`step-media-design`), direction 41 of [big-directions.md](big-directions.md#41-step-photos-and-videos-in-the-cooking-mode).
Decision: [ADR 0060](../adr/0060-step-media-stored-per-step-index.md).
Mock-up: [`docs/design/mockups/step-media.js`](../design/mockups/step-media.js).

## Problem and benefit
"Bis der Teig glänzt", "goldbraun", "so dick wie ein Finger": many steps describe a look.
In the cooking mode, with wet hands and the phone on the counter, a picture answers that at
a glance. Recipe sites often publish one picture per step; households know their own
"so soll es aussehen" moments and want to keep them for next time.

## Alternatives considered
See ADR 0060, "Rejected alternatives" (hotlinking, embedded videos, guessing alignment,
own photos in the shared DB, galleries per step). Also considered: **showing step pictures
on the recipe page in full** — the page is the reading and deciding view and is already
long; a small mark tells that pictures exist, the cooking mode shows them.

## Fit (developer.md 4b)
1. **Flow and navigation:** pictures belong to the step being cooked, so they live in the
   cooking mode's step (`CookingMode.razor`), under the text and above "Das brauchst du".
   Adding an own picture is a quiet camera button on that step. The recipe page only marks
   steps with a picture. No new page, tab, header button or setting.
2. **Concepts:** no new store: source pictures are one more per-step ingest column next to
   `techniques_json` (ADR 0054), own pictures are `RecipeExtras.StepPhotos` in the existing
   extras and `RecipePhotoStore` (same limits, same upload pattern with browser-side
   shrinking). The video link is the same "Original" idea as the source link.
3. **Design system:** the step uses existing tokens and the upload pattern of
   `<RecipeMedia>` (`.upload`, `input[data-resize]`, `.icon-btn` remove). New: a **step
   picture** (`.cook-step__media`: rounded image with `--radius-lg`, max-height 40vh,
   `object-fit: cover`, caption line for "Eigenes Foto" / source host in `--color-text-2`),
   documented in `docs/design/README.md` and shown on `/design` in 41b.
4. **Code architecture:** ingest: `scrape_web` extracts, a new `step_media.py` aligns and
   downloads (reusing `recipe_images` helpers), `write_db` stores the column (skill
   `change-schema`, contract test, `RecipeDbSchema` migration). Data: `RecipeDetail` gains
   `StepMedia` (read-only). Web: one component `CookStepMedia.razor` (picture, video link,
   own-photo upload/remove), endpoint next to the recipe photo endpoints, extras store
   method `SetStepPhoto`. `CookingMode.razor` gets one line (it is at 340 lines).

## Design
- **Cooking mode, step with a source picture:** picture under the step text, full width,
  at most 40 % of the screen height, caption "Bild: chefkoch.de" (host only). Tap opens the
  picture at full size (`/recipe-images/…`, new tab as the recipe photos do). A split step
  shows it on its last part.
- **Own picture:** a quiet button "Foto zu diesem Schritt" (camera icon) under the step
  when it has no own picture. After upload the own picture replaces the source picture,
  caption "Euer Foto" with a remove button (`.icon-btn`, "Foto entfernen") as on the
  recipe photos; removing brings the source picture back. Limit reached: the button is hidden and the step says
  nothing (the recipe's media section already explains the limit).
- **Video:** "Video zum Schritt" link with the external icon under the picture, opens the
  source in a new tab. No embed.
- **Recipe page:** in the step list a camera mark after the step number for steps with a
  picture (`aria-label` "Mit Bild"), no picture inline.
- **Offline:** pictures seen once are in the service worker cache (existing asset rule).

Texts (draft wording, de): "Foto zu diesem Schritt", "Euer Foto", "Bild: {0}",
"Video zum Schritt", "Foto entfernen", "Mit Bild". All as keys in de, en, es, gsw-zh,
gsw-be in 41b.

## Stage (41b `step-media`)
Can be built in two PRs, stacked: (1) ingest + column + cooking mode display of source
pictures and videos; (2) own step photos (extras, upload, remove, edit-page move to own
photos). Each with its changelog fragment; the second gets a short tour on the camera
button.

## Test strategy (for 41b)
- Python: extraction from `HowToStep`/`HowToSection` fixtures (with and without images,
  count mismatch drops all, http(s) only for videos), download cap and naming, the
  contract test for `step_media_json`.
- Data: older rows without the column read as no media; misaligned lists are ignored.
- Web: cooking mode shows the picture on the right step and the last part, own photo
  overrides, remove brings the source picture back, edit with fewer steps moves photos.
- E2E (phone): upload an own picture on a step, see it, remove it, step and scroll kept.

## Risks
- Disk use on the 1 GB volume: 20-picture cap per recipe, ops status already reports
  image space; step pictures are skipped when the volume is above 90 % (same guard as the
  recipe image, if present; otherwise added in 41b).
- Wrong alignment on sites with odd markup: only exact counts are accepted.

## Acceptance criteria (design stage)
ADR 0060 accepted, this plan with fit, stages and tests, mock-up of the cooking mode step
with a source picture, video link and the own-photo button in light and dark.

## Out of scope
Video hosting or embedding, pictures generated by an LLM, step pictures for photo or text
imports (the import has no per-step pictures), pictures in the print view.
