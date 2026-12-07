# Own tolerance as chips

Status: done · Date: 2026-12-07 · Origin: automatic (developer agent, backlog `own-tolerance-chips`, idea from #70)

## Problem and benefit

"Verträgt trotzdem" and "Verträgt nicht" on a person's page were comma-separated text
fields, while "Mag nicht" next to them already uses chips with suggestions from the recipe
lines (#91). Two input styles for the same kind of list feel cheap, and a typo in free text
silently matches nothing. Chips with the recipes' ingredient names as suggestions make the
own experience as easy to enter as dislikes.

## Alternatives considered

- Copy `DislikesInput` twice: three copies of the same markup and script (duplication gate).
- A Blazor interactive component: the settings pages are static SSR with enhanced forms;
  the existing small script already works without JS. Rejected.

## Design

- `Components/UI/ChipInput.razor` (generic, replaces `DislikesInput.razor`): field name,
  label, placeholder, optional hint, values, id of a shared `<datalist>`.
- `Components/UI/IngredientSuggestions.razor`: the `<datalist>` rendered once per page and
  shared by all three chip lists (the list can hold hundreds of names).
- `wwwroot/js/chip-input.js` (was `dislikes.js`), generic `data-chip-input*` hooks;
  CSS `.chip-input*` in `settings.css`.
- `ProfileEndpoints`: one helper `Words(form, field)` for dislikes, tolerated and
  not-tolerated (ticked chips plus the typed rest, cleaned with `TasteRule.Clean`).
- Texts: the hint drops "separate several with commas"; Add/Remove labels become the
  generic keys `People.Chips.Add` / `People.Chips.Remove`.

## Architecture

Web only (Razor component, static asset, endpoint parsing). No change to the domain, the
data model, `profiles.json` or the runtime rule; suggestions come from the stored canonical
names (`IRecipeQuery.IngredientNames`), no knowledge base lookup at runtime.

## Tests

- `OwnToleranceTests`: posting chip values plus a typed rest stores the cleaned lists, and
  the page renders each saved word as a ticked chip.
- E2E `core-flows.spec.ts`: type, Enter, chips appear, tap removes, save, reopen shows the
  chips (phone and desktop); the dislike test targets its own field.

## Risks

Low. Existing saved lists render as chips unchanged; the server still splits at commas,
so old clients posting comma text keep working.

## Acceptance criteria

- Both own-tolerance lists are chips with suggestions; tap removes; save keeps them.
- Works without JS (unticked chips are dropped, the typed word is added).

## Out of scope

Pointing out a common ingredient from "didn't agree" answers (`tolerated-common-ingredient`, #104).
