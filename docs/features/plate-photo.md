# Plate photo: today's dishes first, a photo only picks among the household's own recipes

> How the feature works and why. Formerly ADR 0061 (2026-12-08); kept as a feature description since the feature is live.

## Context
Wish 38 ([big-directions.md](../plans/big-directions.md#38-plate-photo-into-the-diary)):
photograph the finished plate and the diary logs the dish. Logging meals is the chore that
decides whether a diary is kept at all (ADR 0025), and a photo is quicker than typing on
the phone.

What exists today:
- The diary's meal sheet (`/tagebuch`, "Mahlzeit eintragen") already offers today's planned
  dishes as chips (week plan, `_planned`) and a text field with the household's recipe
  titles as suggestions. A recipe meal stores a snapshot of ingredients, load classes and
  nutrition at logging time (ADR 0025 decision 3, 12f).
- Photos are read by background jobs in the Python strand with one vision call and are
  deleted once read: recipe photos (ADR 0011), menu photos (ADR 0033), receipts (ADR 0030).
  Without `ANTHROPIC_API_KEY` those parts are off.
- The runtime never calls an LLM (ADR 0001, CLAUDE.md).

Questions: where does the photo enter, what may the vision call decide, what happens to the
photo, and what is logged.

## How it works
1. **Today's dishes come first, without a photo.** The meal sheet keeps the planned chips
   on top and adds the dishes the cooking mode finished today (its last screen already
   knows the recipe; 38b records "cooked on" in the recipe extras next to "Tolerated it?",
   no new store). Most meals are logged with one tap there; the photo is the fallback for
   everything else.
2. **The photo is a job, not a runtime call.** "Foto vom Teller" in the same sheet uploads
   the picture as a draft (`DraftStore`, kind `plate`, per household, ADR 0030 folder) and
   starts an import job `MatchPlate` in the Python strand (`plate_photo.py`), like the menu
   photo. The sheet shows "Foto wird erkannt …" while the job runs; the page does not
   wait on the call. Without `ANTHROPIC_API_KEY` the button is not shown.
3. **Matching only among the household's own recipes.** The job sends the photo and a list
   of candidate recipes: the household's recipes, today's planned and cooked dishes first,
   then favourites and recently logged ones, at most 150 titles with their main
   ingredients (from the stored lines, no rating data, nothing about people). The model may
   only answer with ids from that list (JSON schema with an enum), up to three, best first,
   or "none". It never names a dish that is not a stored recipe, never guesses
   ingredients and never estimates amounts or nutrition from the picture.
4. **The person picks; nothing is logged on its own.** The result is a short list of
   candidates as chips in the meal sheet ("Ist es eines davon?") plus "Keins davon", which
   opens the text field. A pick logs the recipe meal exactly as a planned chip does
   (snapshot, nutrition from the recipe, ADR 0025 decision 3). The candidates are
   suggestions, not a verdict, and carry no confidence numbers.
5. **The photo is deleted right after the call**, success or failure, as for the other
   photo jobs; the draft folder with the candidate ids is deleted when the meal is logged
   or after 24 hours. No photo ever reaches the diary, the doctor report or a backup.
6. **Privacy.** The picture goes to Anthropic for this one call, like an imported photo,
   together with the candidate list (the household's recipe titles and their main
   ingredients, no person data); the privacy page's import item names the plate photo and
   that recipe titles go along with it. A plate photo may show people
   or a table: the hint under the button says "Nur den Teller fotografieren".

## Alternatives considered
- **Recognise any dish and log free text from the picture:** rejected: the diary counts
  only canonical ingredient names (ADR 0025); a guessed "pasta with sauce" adds noise to the
  hints and could hide an ingredient that matters.
- **Estimate nutrition from the photo:** rejected (big-directions 38, no medical promise);
  nutrition comes from the recipe snapshot only.
- **Keep the photo in the diary as a memory:** rejected for now: photos are health data
  of a person, bigger backups, and the export would need image handling. A later wish
  could revisit it with its own privacy text.
- **On-device recognition:** rejected: no model in the PWA could tell the household's own
  recipes apart; the native app (18) might reconsider.
- **Logging the best match automatically:** rejected: a wrong meal in the diary is worse
  than one extra tap.

## Consequences
- 38b adds `ImportJobKind.MatchPlate`, `DraftStore` kind `plate`, `plate_photo.py` (reusing
  `ask_claude` with a schema whose `recipe_id` is an enum of the sent ids), a "cooked on"
  date in recipe extras written by the cooking mode's last screen, and the candidate chips
  in the meal sheet. No DB or data-contract change: the job reads the recipe DB and writes
  only the draft folder.
- The candidate list is built at runtime from stored data (plan, extras, recipe titles and
  lines), a plain read; the only network call is inside the job (ADR 0001 holds).
- One vision call per photo, cost like a photo import; the button is per meal, never in a
  loop.
- Tests in 38b: the candidate order (pure), the schema refuses ids outside the list
  (Python), the photo is gone after the job (success and failure), the meal sheet flow on
  the phone (E2E with a stubbed job result).

## Amendment (38b, 2026-12-08)
"Cooked today" is not a new "cooked on" date in the recipe extras: the cooking mode's last
screen already stores the "Tolerated it?" answers and stars with their day, so a recipe with
such an answer from today counts as cooked today (`PlateCandidates.CookedOn`). One source,
no second log. The web app writes the candidate list into the plate folder
(`plate-candidates.json`) at upload, so the Python job reads no recipe DB.
