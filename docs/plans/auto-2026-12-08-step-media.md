# Pictures per step, stage 1: source pictures and videos in the cooking mode (wish 41b)

Status: built · 2026-12-08 · origin: automatic (developer agent), wish 41b (`step-media`),
design in [auto-2026-12-08-step-media-design.md](auto-2026-12-08-step-media-design.md),
decision [ADR 0060](../adr/0060-step-media-stored-per-step-index.md).

## Problem and benefit
"Bis der Teig glänzt" is easier to judge with a picture. Many recipe pages publish one
picture (sometimes a video) per `HowToStep`; until now the ingest kept only the text. This
stage stores them and shows them where they help: the step being cooked.

## Scope of this stage
Stage (1) of the design: ingest, column, display in the cooking mode and a mark on the recipe
page. Own step photos (extras, upload, remove, edit moves) are stage (2), stacked later.

## Alternatives considered
See the design plan and ADR 0060 (hotlinking, embedding, matching by text). Also: showing the
pictures on the recipe page in full (rejected in the design: reading view stays short).

## Fit (developer.md 4b)
1. **Flow:** the picture lives in the cooking-mode step under the text (last part of a split
   step); the recipe page only marks the step. No new page, tab or setting.
2. **Concepts:** no new store. One more per-step ingest column next to `techniques_json`
   (same contract shape, ADR 0054); the files sit next to the recipe image in
   `recipe-images/` and use its download path (`download_recipe_image`).
3. **Design system:** a new building block "Step picture" (`<CookStepMedia>`,
   `css/step-media.css`), documented in `docs/design/README.md` and shown on `/design`.
4. **Architecture:** ingest does the network and the alignment (`step_media.py`); the runtime
   only reads `step_media_json` (`StepMedia.Parse` checks paths and links). `CookingMode.razor`
   gets one line, `RecipeSteps.razor` a mark.

## Design
- `scrape_web` reads `recipeInstructions` from `scraper.schema.data` (sections flattened);
  per step the first image and video URL (relative URLs resolved, http(s) only); kept only
  when the number of `HowToStep`s equals the stored steps.
- `import_url` downloads the pictures as `<id>-s<n>.<ext>` (same SSRF-safe fetch, 10 MB cap,
  at most 20 per recipe, skipped above 90 % disk use); a failed picture never fails the import.
- Column `recipes.step_media_json`, schema version 9 (`[{"image", "video"}]` or NULL);
  re-rating keeps it, a re-import (refresh) replaces it.
- `RecipeDetail.StepMedia`; `StepMedia.At` shows nothing once the shown steps no longer
  align. Translations keep the step count (ADR 0060 decision 3).
- Demo: the chicken rice uses its CC0 dish photo as the picture of its last step, so E2E and
  screenshots see one.

## Test strategy
Python `test_step_media.py` (extraction, sections, mismatch, unsafe links, download cap, full
volume, scrape and import), `test_rerate.py` (kept on re-rating), contract tests; C#
`StepMediaReadTests` (read, old file, misaligned, unsafe values), `CookStepMediaTests` (last
part of a split step, video link not embedded, recipe-page mark); phone E2E
`cook-step-media.spec.ts`.

## Risks
- Disk: capped (20 pictures, 90 % guard); ops status reports image space as before.
- An edit of a web recipe stores it without step media (the edit has no per-step pictures);
  stage 2 moves own photos, source pictures of an edited recipe are dropped.

## Acceptance criteria
A web recipe with step pictures shows them in the cooking mode; older rows and recipes
without them look as before; schema 9 contract on both sides.

## Out of scope
Own step photos (stage 2), Chefkoch's own scraper (its JSON-LD path is separate), video
embedding, pictures in print.
