# Plan: amounts for the people at the table

Status: stage 1 implemented · Date: 2026-12-07 · Origin: Marvin's UX feedback

## Wish

Marvin (2026-12-07): when people are added to or removed from "Today for", the amounts on
the recipe page and in the shopping list should change. Guests should be a simple count
instead of a person each time, and "Today for" should not always show every person, only
the household, with the rare ones behind an expander. "For these recipes" belongs at the
top of the shopping list.

## Design

**Two numbers, one factor.** Amounts are scaled by `people / servings`:

- `servings` (portions the recipe's amounts are for) is read **once at ingest**: from
  schema.org `recipeYield` (raw value, because recipe-scrapers turns "12 Stück" into
  "12 servings"), from the draft (`servings`, the photo/text reader asks for it), or kept
  on re-rating and editing. Stored in `recipes.servings` (nullable). A yield in pieces
  ("12 Stück", "1 Blech", "1 Kuchen") is not portions and stays NULL: scaling a cake by
  people would be wrong.
- `people` = the chosen people plus **guests** under "Today for".

The runtime only multiplies (`Data/Portions.cs`): no knowledge base, no network. Unknown
portions = factor 1, the page says "Amounts as in the recipe" and offers to set them.

**Household correction.** A wrong or missing number of portions is set on the recipe page
("Recipe: 4 servings" → disclosure with a number field). It lives in
`recipe-extras.json` (`Servings`), like notes and categories, so a re-import never loses
it, and setting the recipe's own number again stores nothing.

**Older recipes.** Rows from before the column are filled in by
`daolicious_ingest.servings.backfill`, after the re-rating at startup and only on a start
with nothing to re-rate (ADR 0019, addendum): at most 30 web recipes within 45 s, 2 s
between pages, robots.txt via the scrapers, deleted recipes skipped. A row is marked once
its page answered or is gone; network trouble leaves it for a later start. Photo, text and edited recipes cannot be
fetched; the household sets their portions by hand.

**Guests.** Shown only on the recipe page, where amounts are. A count (0 to 20) in the cookie `dao-gaeste`, reset at 04:00 like the
selection (`dao-fuer`). Guests count for the amounts only, never for the verdict: nothing
is known about what they tolerate. A guest with an intolerance is still added as a person
("More" → "Guest with an intolerance"), as before.

**Household first.** The default group is the household. Its members, plus whoever is
chosen today, are shown as chips; all other people wait in the "More" sheet. Without a
default group everyone is shown.

**Shopping list.** Adding a recipe scales its entries to today's head count and remembers
it per entry (`ShoppingEntry.Portions`), shown as "For 3 people" next to the recipe in
"For these recipes", which now sits at the top of the list. The list does not follow later
changes of "Today for" by itself: "Update shopping list" on the recipe page does that.
Only scaled amounts are rounded; unscaled sums stay exact.

## Rounding

By unit, the way it is bought and measured: pieces (no unit, Stück, Zehe, Dose, …) are
rounded up to whole ones; metric units keep decimals (steps of 5 from 100, whole from 10,
one place from 1, two below: "0.15 l"); spoons and the like go to quarters, shown as
fractions on the recipe page ("1 ½ EL"). The number in the line that matches the stored
amount is replaced, so wording, unit and language stay; "1 ½" and "1 1/2" are one amount
(the parser now stores 1.5), ranges ("2-3", "2 - 3", "2 bis 3") scale both ends, lines
without an amount ("Salz") stay.

## Open (later stages)

- Week plan: each dish is already scaled to its party's people (a recipe planned twice
  shows the portions added up); guests per dish are still open.
- Cooking mode (PR 24): show the scaled amounts per step too.
- Per-person portion sizes (child = ½) only if Marvin asks; today everyone is one portion.
