# Step photos and videos: source images stored per step at ingest, own photos as household extras

> Feature design, formerly ADR 0060 (2026-12-08). Open stages are in [`ideas.md`](../automation/ideas.md); once the feature is live, this plan is deleted and what lasts moves to `docs/features/`.

## Context
Wish 41 (direction 41 of [big-directions.md](../plans/big-directions.md#41-step-photos-and-videos-in-the-cooking-mode)):
in the cooking mode a picture of "how it should look now" helps more than a sentence. Many
recipe sites publish schema.org `HowToStep` objects with an `image` and sometimes a
`video` per step; the ingest only keeps the step text today (`instructions_list`).
Households also want to add their own picture to a step ("so dick soll der Teig sein").
Plan: [`docs/plans/step-media.md`](step-media.md).

## Design
1. **Source images and videos are ingest data.** `scrape_web` reads `recipeInstructions`
   from the schema.org data (flattening `HowToSection`), and keeps per step the first
   `image` URL and the first `video` URL (`contentUrl`, `embedUrl` or `url`, http(s)
   only). It keeps them **only when the number of `HowToStep`s equals the number of stored
   steps**; otherwise none (a shifted picture is worse than no picture).
2. **Images are downloaded like the recipe image** (`recipe_images.py`): same SSRF-safe
   fetch, 10 MB cap per file, stored as `recipe-images/<id>-s<n>.<ext>`, at most 20 per
   recipe; a failed download drops that picture, never the import. **Videos are never
   downloaded or embedded:** a step video is a link to the source.
3. **Storage:** one additive column `step_media_json` (list aligned with
   `instructions_json`, each `{ "image": "/recipe-images/…" | null, "video": "https://…" |
   null }`, null when the recipe has none). Same contract as `techniques_json` ([features/techniques.md](../features/techniques.md)):
   additive, older rows read as "no step media", no `flags_version` change. Translations
   and the adapted view (ADR 0034) keep the step count, so the index stays valid. Re-rating
   web recipes refreshes them with the page; photo, text and social recipes have none.
4. **Own step photos are household extras** (ADR 0012): `RecipeExtras.StepPhotos`
   (step number to one file name), files in the existing `RecipePhotoStore` with its
   limits; they count against the 12 photos per recipe and the household's total. Added
   and removed in the cooking mode on the step; an own photo is shown instead of the
   source's picture for that step. If an edit leaves fewer steps, the photos of steps
   that no longer exist move to the recipe's own photos (nothing is lost).
5. **Where they show:** in the cooking mode under the step text (on the last part of a
   split step), full width, at most 40 % of the screen height, tap opens the photo; a step
   video as a quiet "Video zum Schritt" link with the external icon. On the recipe page
   only a small camera mark after the step number, so the page stays a reading view.
   Images load lazily; the service worker already caches `/recipe-images/` and
   `/rezept/foto/` once seen.

## Consequences
- Runtime stays read-only: the pages read the stored paths and links; no network, no LLM.
- Disk: worst case 20 × 10 MB per web recipe; in practice step images are small JPEGs.
  The same 1 GB volume (Fly cost cap) applies; the ops status shows image space as today.
- Third-party images are stored like recipe images already are (private household use,
  never published by the app, README screenshots use demo data only).

## Rejected alternatives
- **Hotlinking source images at runtime:** a network call to a third party per page view,
  breaks offline mode and leaks the household's IP to recipe sites.
- **Embedding source videos:** loads third-party players with tracking; a link is enough.
- **Matching pictures to steps by text when counts differ:** guesswork; dropping is honest.
- **Own step photos inside `recipes.db`:** the row is shared by households (ADR 0036
  decision 5); own photos belong to one household.
- **Several own photos per step:** one picture answers "how should it look"; more is the
  recipe's photo gallery, which exists.

## Design stage plan

From the design stage (Step photos and videos in the cooking mode: design (wish 41a)).

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 41a
(`step-media-design`), direction 41 of [big-directions.md](big-directions.md#41-step-photos-and-videos-in-the-cooking-mode).
Decision: [plans/step-media.md](#design).
Mock-up: [`docs/design/mockups/step-media.js`](../design/mockups/step-media.js).

### Problem and benefit
"Bis der Teig glänzt", "goldbraun", "so dick wie ein Finger": many steps describe a look.
In the cooking mode, with wet hands and the phone on the counter, a picture answers that at
a glance. Recipe sites often publish one picture per step; households know their own
"so soll es aussehen" moments and want to keep them for next time.

### Alternatives considered
See [plans/step-media.md](#design), "Rejected alternatives" (hotlinking, embedded videos, guessing alignment,
own photos in the shared DB, galleries per step). Also considered: **showing step pictures
on the recipe page in full** — the page is the reading and deciding view and is already
long; a small mark tells that pictures exist, the cooking mode shows them.

### Fit (developer.md 4b)
1. **Flow and navigation:** pictures belong to the step being cooked, so they live in the
   cooking mode's step (`CookingMode.razor`), under the text and above "Das brauchst du".
   Adding an own picture is a quiet camera button on that step. The recipe page only marks
   steps with a picture. No new page, tab, header button or setting.
2. **Concepts:** no new store: source pictures are one more per-step ingest column next to
   `techniques_json` ([features/techniques.md](../features/techniques.md)), own pictures are `RecipeExtras.StepPhotos` in the existing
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

### Design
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

### Stage (41b `step-media`)
Can be built in two PRs, stacked: (1) ingest + column + cooking mode display of source
pictures and videos; (2) own step photos (extras, upload, remove, edit-page move to own
photos). Each with its changelog fragment; the second gets a short tour on the camera
button.

### Test strategy (for 41b)
- Python: extraction from `HowToStep`/`HowToSection` fixtures (with and without images,
  count mismatch drops all, http(s) only for videos), download cap and naming, the
  contract test for `step_media_json`.
- Data: older rows without the column read as no media; misaligned lists are ignored.
- Web: cooking mode shows the picture on the right step and the last part, own photo
  overrides, remove brings the source picture back, edit with fewer steps moves photos.
- E2E (phone): upload an own picture on a step, see it, remove it, step and scroll kept.

### Risks
- Disk use on the 1 GB volume: 20-picture cap per recipe, ops status already reports
  image space; step pictures are skipped when the volume is above 90 % (same guard as the
  recipe image, if present; otherwise added in 41b).
- Wrong alignment on sites with odd markup: only exact counts are accepted.

### Acceptance criteria (design stage)
[plans/step-media.md](#design) accepted, this plan with fit, stages and tests, mock-up of the cooking mode step
with a source picture, video link and the own-photo button in light and dark.

### Out of scope
Video hosting or embedding, pictures generated by an LLM, step pictures for photo or text
imports (the import has no per-step pictures), pictures in the print view.
