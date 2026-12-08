# Plan: adapted recipes, design and architecture (wish 15a)

Status: proposed · Date: 2026-12-08 · Origin: automatic (developer agent), wish 15a in
`docs/automation/ideas.md`, background in [`big-directions.md`](big-directions.md#15-rewrite-whole-recipes)

Docs only. Decision record: [ADR 0034](../adr/0034-recipe-variants.md). Stages 15b–15d and
43a build on it.

## Problem and benefit

A Yellow recipe tells the cook what to swap per line, but the steps still say "Sahne", the
amounts are the original's and nothing says that oat cream bakes thinner than cream. The cook
translates in their head, mid-recipe, on the phone. An adapted version that the whole app
follows (cooking mode, print, share, list) turns "tolerable with substitutes" into a recipe
one can just cook, which is the core promise of the app.

## Alternatives considered

- **Better per-line notes only:** keeps the translation in the cook's head; does not reach the
  steps or cooking mode.
- **A second recipe in the list per variant:** doubles favourites, week plan and diary entries;
  they drift apart (ADR 0034, rejected).
- **LLM rewrite on every view:** runtime LLM call, against ADR 0001.
- **Chosen:** derived view at runtime from stored fields (15b, deterministic) plus, on request,
  a stored variant written once at ingest and reviewed once (15c). One switch on the recipe page
  that every other surface follows through the URL.

## Fit

- **Flow:** the switch sits directly below "Heute für" on the recipe page: the party decides
  what has to change, the switch shows it. No new page, tab or menu entry. Cooking mode, print,
  share and "Auf die Einkaufsliste" are the existing buttons; they only carry `?fassung=`.
- **Existing building blocks:** segmented control (as on the person page), the
  `news-hint` card for the one-time review, `recipe-extras.json` for the household's answer,
  the import job pattern (ADR 0011) for writing a variant, re-rating (ADR 0019) for staleness.
- **Not added:** no second recipe row, no per-person variants, no cookie, no new store file.
- **Our version (43):** same variant model, decided here so the two do not compete later.

## Design

Mock-ups on the live recipe page (`/recipe/yellow-kartoffelgratin`, demo data, real tokens),
rendered by [`docs/design/mockups/adapted-recipe.js`](../design/mockups/adapted-recipe.js),
phone 390 px @2x, light and dark; images in the project files folder `angepasst/`:

- `rezept-angepasst-hell.png`: switch "Original · Angepasst" under "Heute für", one line
  "Für Standard: 1 Zutat ersetzt, 1 Schritt angepasst." That cooking mode, print, share and
  the list follow the chosen version is said once in the tour (`tour: recipe-adapt`) and in
  the help, not on every recipe.
- `schritte-angepasst-dunkel.png`: step 3 names "laktosefreie Sahne", marked.
- `pruefen-dunkel.png`, `pruefen-zutaten-hell.png`, `pruefen-schritte-hell.png`: a written
  variant (15c) where the household picked oat cream as the lactose substitute for cream,
  shown once for review, card with the reason ("Hafersahne dickt beim Backen weniger ein als Sahne"),
  "Passt so" / "Beim Original bleiben", the new line "1 TL Maisstärke · neu", longer baking
  time and the extra sentence marked in the steps.

Self-critique (round 2): the review example first used lactose-free cream, which behaves like
cream (our own knowledge base says so); a written variant is only worth it where the
substitute really cooks differently, so the example is oat cream now. The summary line wrapped
to three lines at 390 px and repeated the app's rules on every recipe; it now names only what
changed. Earlier: the first draft said "Angepasst für Standard" in the segment, which wrapped to
two lines at 390 px; the party moved into the summary line. The summary counts must come from
the change list, not be written by hand (15b test). The review card uses the existing
`news-hint` style so it does not read as an error.

## Stages after this one

- **15b `rewrite-deterministic`:** `ratio` on knowledge-base alternatives into `flags_json`
  (`change-schema`, `flags_version` bump), pure `AdaptedRecipe.For`, the switch, `?fassung=`
  through cooking mode, print, share and the list; tests on whole-word replacement only.
- **15c `rewrite-llm`:** `recipe_variants` table (contract version), ingest job on request,
  review state in `recipe-extras.json`, staleness on re-rate.
- **15d `rewrite-everywhere`:** week plan and diary entries remember which version was cooked.
- **43a/43b:** our version on the same table.

## Risks

- A wrong step replacement (e.g. "Sahne" inside "Sahnesteif") would mislead: whole words of
  the line's canonical name only, and a test set of real steps with counterexamples.
- The LLM variant could change more than needed: every change is listed and marked, the
  household reviews once, the original stays one tap away.
- Cost: one call per recipe and set of concerns, only on request, with the existing key.

## Acceptance criteria

- ADR 0034 and this plan answer: where variants live, how they are keyed, rated, reviewed and
  made stale, which surfaces follow the switch, how "our version" stacks.
- Mock-ups light and dark in the project files; no product code changed.

## Out of scope

Building 15b–15d and 43; translations of variant texts (follow ADR 0008 step 2 when built).
