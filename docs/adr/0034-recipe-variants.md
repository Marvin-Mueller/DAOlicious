# 0034. Adapted recipes: variants next to the original, one switch the whole app follows

- Status: accepted (15b: derived view on the recipe page; 15c: written versions, see addendum and [features/written-version.md](../features/written-version.md))
- Date: 2026-12-08

## Context
Today a Yellow recipe shows the original text with a substitute per line ("Sahne →
laktosefreie Sahne"). The cook has to translate the rest in their head: amounts, the steps
that still say "Sahne", cooking times where a substitute behaves differently (oat cream does
not reduce like cream, lactose-free cheese melts differently). Wish 15 (big-directions.md)
asks for a whole compatible version, first deterministic (15b), then written once at ingest
by an LLM where cooking changes (15c), and wish 43 asks for a household's own version next to
the original. Both need one model, or the recipe page, cooking mode, print, share and the
shopping list each grow their own idea of "which text is this".

## Decision
1. **Two kinds of adapted text, one view.** An *adapted view* is the recipe as the party of
   "Today for" can cook it. It comes from one of two sources:
   - **Derived (15b), at runtime:** pure function over stored data
     (`AdaptedRecipe.For(recipe, evaluation)` in `DAOlicious.Runtime`, no I/O). It takes the
     substitutes the runtime already picked for the party (`VerdictRule`), scales the amount by
     the substitute's stored `ratio` (knowledge base, default 1:1, written into `flags_json`
     at ingest; `flags_version` bump in 15b) and replaces the original's name in a step only
     where the stored canonical name of that line matches a whole word of the step. No LLM, no
     knowledge-base lookup at runtime: only text over stored fields, so ADR 0001 holds.
   - **Written (15c), at ingest:** a stored *variant* in a new table `recipe_variants` of
     `recipes.db` (contract change, ADR 0026), key `(recipe_id, base, concerns)`, where
     `concerns` is the sorted list of trait names and intolerance axes the variant resolves
     (`histamine|lactose|Milk`) and `base` is `original` or `own` (wish 43). It holds its own
     `ingredients_json`, `instructions_json`, times, `flags_json`, `changes_json` (every
     change with a short reason) and the `source_hash` of the base it was written from. The
     ingest rates its lines with the same pipeline as any recipe; a variant is written only on
     request for one recipe and one party (job like an import, ADR 0011), never in bulk.
2. **Which one shows.** For the party's concerns that the recipe triggers, the runtime takes a
   stored variant whose `concerns` cover them, whose `source_hash` still matches its base and
   whose own flags evaluate for the party to Green or Yellow, and that the household has
   reviewed; else the derived view. A written variant that still evaluates Yellow for the
   party is shown with the same per-line substitutes on top that a Yellow recipe shows today
   (the remaining flagged lines keep their "→ substitute" hint and count in the summary line),
   so the page never hides a substitute the party still needs. A Red recipe (load-bearing, not replaceable) gets no
   adapted view: the switch is not shown, the traffic light stays Red.
3. **Review once.** A newly written variant shows once with "Neue angepasste Fassung: einmal
   prüfen" and its changes marked; "Passt so" accepts it, "Beim Original bleiben" hides it.
   The answer is household data: `recipe-extras.json` (ADR 0012) gets
   `variants: { "<base>|<concerns>": { "state": "accepted" | "declined", "hash": "…" } }`.
   A changed `source_hash` (base edited, re-rated) makes the variant stale: not shown, the
   derived view takes over until a new one is written on request.
4. **One switch, everything follows.** The recipe page shows a segmented control
   "Original · Angepasst" below "Heute für", only when an adapted view exists; a Yellow
   recipe whose only advice is to leave lines out has one too (the lines leave the list;
   decided 2026-12-11), and a folded "Weggelassen" line under the list names them. A written
   version only works the substitutes in, so the same lines leave its list and steps too
   (page, cooking mode, share text, printed menu). The lines and steps show each change inline; the sentence naming
   what changed ("Für Standard und Gast: 1 Zutat ersetzt, 1 Schritt angepasst"), the
   substitutes, adapted step numbers, left-out lines and the written version's reasons sit
   together in the verdict's "Warum?" sheet, each ingredient named once with its way to the reason
   (and the avatars of whom it is for when several people need changes), and a Yellow verdict shows only its label
   (redesign, 2026-12-22);
   that the other surfaces follow the switch is explained once in the tour and help, not on
   every recipe. The
   choice is a query parameter (`?version=original`, default adapted), not a cookie, so cooking
   mode (`/recipe/{id}/cook`), print, the share text and "Auf die Einkaufsliste" carry it
   in their links and the same URL always shows the same text. The page carries the other text of the
   same base (adapted view and that text as written) in a `<template data-version-alt>`;
   `js/version-swap.js` swaps it in on a tap and updates the address, so switching needs no
   request, keeps the scroll position and works offline (decided 2026-12-11). The original
   next to our version is another text and stays a page load. The shopping list keeps its
   rule (substitutes instead of originals) and adds lines a written variant introduces. The
   recipe list shows one row per recipe, never a second recipe for the variant.
5. **Every change is named.** In the adapted view a replaced or new text is marked
   (`mark.adapted`, accent-soft background) and the ingredient says what it replaces ("statt
   Sahne", "neu"). The original is always one tap away.
6. **Our version (wish 43) stacks below.** A household's own version is stored the same way,
   with `base = original` and empty `concerns`, written by the ingest from an edit (like edits
   today, #63, but next to the original instead of in place). When the household keeps it, it
   becomes the base, and adapted views (derived or written) are computed on top of it
   (`base = own`); the switch then reads "Unsere · Angepasst" and the original stays reachable
   from the recipe's menu.

## Consequences
- Easier: one place answers "which text am I cooking", so cooking mode, print, share and the
  list stay consistent; 15b ships without schema change beyond `ratio` in the flags.
- Harder: 15c adds a table and a contract version; re-rating (ADR 0019) must also re-rate
  variants and recompute their staleness.
- Attention: the derived step replacement must stay conservative (whole words of the line's
  canonical name only); a wrong replacement is worse than none. Texts in the variant are German
  first and translated like recipes (ADR 0008 step 2).
- Deliberately out of scope: Red recipes get no adapted view, also not a written one. A
  written variant could in principle replace a load-bearing ingredient, but that is a
  different dish, not an adaptation; if wanted, it is its own wish, not an oversight here.
- No medical promise: an adapted view is "tolerable according to the list with these
  changes", the same wording as Yellow today.

## Rejected alternatives
- **A second recipe row per variant:** doubles the list, favourites, plan and diary entries,
  and they drift apart.
- **LLM rewrite at runtime:** violates ADR 0001 (cost, latency, no determinism).
- **Variant per person instead of per set of concerns:** two people with the same concerns
  would trigger two calls for the same text; the key is what is resolved, not who eats.
- **Cookie for the switch:** a printed page or a shared link could show another text than the
  one on screen.

## Addendum 2026-12-08: stage 15c, storage and key

- **Key by swaps, not by trait names.** `recipe_variants.concerns` holds the swaps the variant
  resolves, `line=substitute` by line, joined with `|` (`1=Hafersahne|4=Reismehl`;
  `swaps_key` in `write_variant.py`, `StoredVariant.SwapKeyOf` in C#). The runtime already
  knows the substitutes it picked for the party (the derived view of 15b), so it finds the
  matching variant by string equality, without naming concerns or re-deriving axes from
  flags. It still holds what decision 1 wanted: the key is what is resolved, not who eats;
  two parties with the same substitutes share one variant, and two parties with the same
  concerns but different chosen substitutes (oat cream or lactose-free cream) get the text
  that fits their substitute. The column keeps its name (contract, ADR 0026). Substitutes are
  trimmed on both sides, and a substitute holding `|` or `=` is refused by the job.
- **Stale means removed.** Writing a recipe row with other text (edit, re-import:
  `upsert_recipe`) deletes its variants whose `source_hash` (the same hash as the translations)
  no longer matches; re-rating (`rerate.py`, ADR 0019) also removes variants of unreadable or
  changed recipes and re-rates the others from their stored lines, with the same role
  classifier as the recipes, when the rules changed. The runtime therefore never compares hashes; a removed
  variant falls back to the derived view until one is written again on request.
- **Every line says what it stands for.** Each stored line carries `replaces` (index of the
  base line, -1 for a helper ingredient), so the page can name "statt Sahne" and "neu"
  without matching text. The ingest rejects an answer that rewrites an untouched line, leaves
  out a swap, drops or reorders a base line, changes the number of steps, adds more than two
  helper ingredients, lists a change without a reason, or changes anything it does not list
  (every changed step, every changed time, every helper line needs its own listed change).
