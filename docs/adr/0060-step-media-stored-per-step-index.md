# 0060. Step photos and videos: source images stored per step at ingest, own photos as household extras

- Status: accepted
- Date: 2026-12-08

## Context
Wish 41 (direction 41 of [big-directions.md](../plans/big-directions.md#41-step-photos-and-videos-in-the-cooking-mode)):
in the cooking mode a picture of "how it should look now" helps more than a sentence. Many
recipe sites publish schema.org `HowToStep` objects with an `image` and sometimes a
`video` per step; the ingest only keeps the step text today (`instructions_list`).
Households also want to add their own picture to a step ("so dick soll der Teig sein").
Plan: [`docs/plans/auto-2026-12-08-step-media-design.md`](../plans/auto-2026-12-08-step-media-design.md).

## Decision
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
   null }`, null when the recipe has none). Same contract as `techniques_json` (ADR 0054):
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
