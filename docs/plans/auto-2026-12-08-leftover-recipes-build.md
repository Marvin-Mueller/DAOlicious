# Build a recipe from leftovers (wish 28c)

- Status: built (automatic), 2026-12-08. Origin: Marvin's wish 28c, design ADR 0048 and
  [plan 28a](auto-2026-12-08-leftover-recipes-design.md). Stacked on #303 (28b).

## Problem and benefit
"Ich habe noch" (28b) finds stored recipes that use what is left. When none does, the
household is stuck at an empty list. 28c turns that dead end into a next step: a short
recipe draft written for exactly these ingredients and everyone at the table, checked by
the household before it is saved and rated like any recipe.

## Alternatives considered
- **A new job kind `GenerateDraft` with its own importer method** (ADR 0048 point 5 as
  written): a second C# job path, importer method and Python CLI that would differ from the
  photo import only in the input file. Rejected in favour of the existing `ExtractDraft`
  job reading a draft folder that holds `generate.json` (amendment in ADR 0048). Same job
  queue, same status page, same error codes, one Python entry point.
- **Counting the daily cap in the job records:** jobs live in memory and vanish on restart,
  so the cap would reset with every deploy. A small `generated.log` next to the drafts
  (one timestamp per draft, last 24 h count) survives restarts and deleted drafts.
- **Generating at runtime and showing the result directly:** breaks ADR 0001 and the
  "no medical promise" rule (rejected in ADR 0048 already).

## Fit
1. **Flow:** lives where the dead end is: the recipe list's empty state for "Ich habe noch"
   (no new page, tab or button elsewhere). The draft opens on the existing draft check page
   and shows in "Open drafts" on the import page like photo drafts.
2. **Concepts:** reuses the import draft (ADR 0011), its job, status page and error codes,
   the party from "Heute für" (`ActiveAudience.Settings`, `Headcount`) and the origin line on
   the recipe page next to "Von dir bearbeitet". One new origin value `generated`.
3. **Design system:** `EmptyState` actions, primary button, `Notice` (info) on the draft
   page; one small stylesheet for the button with its hint under it.
4. **Architecture:** the LLM call runs only in the Python ingest (`generate_draft.py`,
   called by `extract_draft`); the web app writes a request file and queues a job. The
   runtime path stays without network and LLM (ADR 0001).

## Design
- **Request (`LeftoverDraftRequest`, pure):** words (cleaned like 28b, at most 10), the
  party's restrictions as keys only (`histamine`, `lactose` or `lactose-strict`,
  `diet:<Diet>`, `trait:<FoodTraits>` of the expanded avoid set), portions = headcount of
  "Heute für" (1 to 12). No names, ids, dislikes or tolerated words.
- **Endpoint `POST /rezepte/entwerfen`** (antiforgery via form binding): without a key,
  without words or over the cap it returns to the list (local `back` address only);
  otherwise it writes the draft folder and redirects to the job's status page.
- **Cap:** `DraftStore.MaxGeneratedPerDay = 5` within 24 hours; over the cap the empty
  state says so instead of showing the button.
- **Ingest:** `extract_draft` sees `generate.json` and hands over to `generate_draft`
  (prompt: German home recipe around the words, restrictions strictly, no health claims,
  `is_recipe=false` when nothing sensible fits). Output is the usual draft with
  `source_kind = "generated"`; `import_draft` accepts that origin. A failed generation
  reports `no_dish` with its own sentence.
- **UI:** button "Rezept daraus entwerfen" with the hint under it, draft page notice "Von
  der KI entworfen", open-drafts label, recipe page "Von der KI entworfen, von dir geprüft",
  help answer extended. Texts in de, en, es, gsw-zh, gsw-be.
- **E2E seam:** `DAOLICIOUS_LLM_FIXTURE` (path to a fixed model answer) makes
  `extract_draft` answer without a request and switches draft reading on; only
  `scripts/e2e.sh` sets it, for the fresh household.

## Test strategy
- Python: request cleaning (unknown keys dropped, no words refused), prompt carries words,
  restrictions and portions, draft marked `generated`, no key = `llm_off`, no dish =
  `no_dish`, fixture client, `import_draft` stores the origin.
- C#: request keys for a mixed party, clamped portions, request file written, cap holds
  across deleted drafts and opens again after 24 h.
- E2E (phone, fresh household): words without a match, tap the button, draft page with the
  notice and the fixture's recipe, save, recipe page names the origin.

## Risks
- **Generated recipes look authoritative:** draft notice, origin line, rated by the normal
  pipeline, saved only after review; the prompt forbids health claims.
- **Cost:** one call per tap, five a day, only with the existing key.
- **Editing a generated recipe** makes its origin `edited` like any own recipe (the AI line
  goes away); acceptable, the person has rewritten it.

## Acceptance criteria
- With a key, an empty "Ich habe noch" list offers the button; the draft opens on the check
  page, saving stores and rates it, the recipe page names the origin.
- Without a key the empty state is as before. Over the cap the button is replaced by a note.

## Out of scope
- Amounts of what is left, expiry dates, using the pantry automatically (20d does that for
  finding).
- Sharing or publishing generated recipes.
