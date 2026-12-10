# Filters that show what they find (wish 49k)

Stage 49k of the look-and-feel wishes ([plans/look-and-feel.md](../plans/look-and-feel.md)).

## What it does

- **Counts on every choice.** In the filter sheet each chip and switch shows how many
  recipes the list would show with that choice, everything else as it is (search, the
  "Passende/Alle" segment, the other groups, the party of "Heute für"). A choice in a group
  replaces the group's current one, so "bis 30 Min." counts without "bis 1 Std.". A choice
  that would leave nothing steps back (`.is-none`) but stays tappable.
- **The button counts.** "12 Rezepte anzeigen", "Keine Treffer" at zero, plain "Anzeigen"
  when the counts cannot be refreshed (offline).
- **Groups fold.** Time, category, diet and "Mehr" (the switches) are `<details>`; a dot on
  the heading marks a group where something is chosen (CSS `:has`, follows the taps without a
  round trip). Categories start folded when there are more than eight and none is chosen.
- **Reset clears in place.** "Filter zurücksetzen" clears every choice in the sheet and the
  button shows the new count; the person then taps it. Without JavaScript it is a link to the
  list without filters. The order is not a filter and stays.
- **Above the results** a row with the active filters (× removes one) and the order. The
  order opens a small sheet of links (fit, in season first, quickest, newest, most stars,
  A to Z); "in season first" only when a recipe has a season. Search and filters keep the
  order through a hidden field.
- **The search row** sticks under the top bar in the bars' glass and slides away while
  scrolling down the list, back on the first scroll up; never while it has focus or the sheet
  is open.

## How it works

- `RecipeFilterCounts.Of` runs `RecipeListView.Count` once per choice over the list the page
  already evaluated: the same rule as `Apply`, without ordering. Stored fields only, no
  lookup and no scoring at runtime (ADR 0001). The page renders the counts, so they are
  right without JavaScript.
- `js/filter-sheet.js` sends the sheet's fields (the list's query string) to
  `GET /rezepte/anzahl` while the person taps and writes the answer (`total`, `options`
  keyed `name=value`) into the `[data-count]` elements and the button. Stale answers are
  dropped; a failed one leaves the chips and sets the button to plain "Anzeigen".
- Texts for the button come from `data-text-*` on it (zero, one, other with `{0}`, plain).

## Deliberately not

- No count in the "Ich habe noch" field per word: the words are free text; the button counts
  them together.
- No sort inside the sheet any more: one place for the order, above the list.
