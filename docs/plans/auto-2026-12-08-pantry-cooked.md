# Plan: "What is used up?" after cooking (wish 20b, part 2)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), wish 20b·
(`pantry-cooked`), follow-up of #282 (part 1, "At home"); design in ADR 0040 point 4 and
`auto-2026-12-08-pantry-design.md`.

## Problem and benefit

Things come into "Zu Hause" with one tap after shopping, but they only leave by hand, row
by row. After a few cooked dinners the pantry is wrong, and "Cook with what I have" (20d)
suggests recipes for potatoes that were eaten on Monday. Taking out what a recipe used, at
the moment cooking ends, keeps the pantry true without extra typing.

## Alternatives considered

- **Take out silently when the cooking mode ends:** rejected, ADR 0040 says nothing changes
  without "Speichern"; amounts in other units would be guessed.
- **Ask on the recipe page or in the diary ("Gekocht"):** the diary has no "cooked" action of
  its own yet; the cooking mode's last screen is where cooking really ends and already asks
  "Tolerated it?". The diary hook can reuse the same component later.
- **Convert every unit (EL, Stück, Prise into grams):** rejected, no stored densities; the
  sheet asks instead ("Menge unklar"). Only g/kg and ml/cl/dl/l convert.

## Fit

1. **Flow:** the sheet sits on the cooking mode's last screen, under "Tolerated it?", where
   cooking ends (ADR 0040 point 4). No new page, tab or setting; it appears only when the
   pantry holds something the recipe used, so households without a pantry see nothing new.
2. **Concepts:** no second matching rule. The lines are exactly what "Add to shopping list"
   would add (`ShoppingList.FromRecipe`: substitutes applied, scaled to "Today for"), matched
   to pantry rows by item key or `PantryCoverage.Covers` (20d's rule: "Basmatireis" covers
   "Reis"); staples are left out as in 20d. A pack taken from counts as opened (the existing
   opened date), which later feeds the opened-too-long hint.
3. **Design system:** the existing bottom sheet (`popover` form, `.sheet__head`,
   `.sheet__actions`), `.btn--secondary` with the `home` icon (as "Einräumen"), a checkbox
   label like the scan answer's "keep" (44 px), a `role="status"` line after saving. Only a
   small `css/cook-used-up.css`; no new pattern.
4. **Architecture:** pure rule `Pantry.Used`/`Pantry.TakeOut` in `DAOlicious.Data`
   (`PantryCooked.cs`), `PantryStore.TakeOut`, endpoint and shared computation in
   `Shopping/PantryCookedEndpoints.cs` (mapped from `MapPantryEndpoints`, `Program.cs`
   untouched), component `CookUsedUp.razor`; `CookingMode.razor` gets one line per last
   screen. Runtime only reads the stored recipe and the household file (ADR 0001).

## Design

- `PantryUse(Key, Name, Taken, Left, Unclear)`; `UsedUp` = nothing unclear and nothing left.
- Sheet rows: "300 g abgezogen, 700 g bleiben", "200 ml abgezogen, nichts mehr da" or
  "Menge unklar", each but the used-up ones with a checkbox "Leer". "Nichts ändern"
  closes, "Speichern" posts `recipeId`, `leer[]`, the screen number and the cooked version.
- The post recomputes the rows (same function as the sheet), removes used-up and ticked
  rows, sets the rest and their opened date, and redirects to the last screen with
  `?aufgebraucht=<changed>#schritt-<n>`, which shows "Zu Hause angepasst: 2 Sachen".
- Help: "Wie kommt etwas von „Zu Hause“ wieder weg?" next to the pantry question.

## Test strategy

- `PantryCookedTests` (Data): same unit, never below zero, g/kg and dl/l conversion, other
  unit or no amount asked, general name and plurals, staples left out, several lines summed,
  take-out keeps opened dates, unticked unclear row unchanged.
- `PantryCookedEndpointsTests` (Web): sheet on the cooking page, post takes out and
  redirects, status line, no sheet with an empty pantry, unknown recipe changes nothing,
  return address keeps the version.
- E2E `pantry-cooked.fresh.spec.ts` (phone, fresh household): add at home, page through the
  cooking mode, open the sheet, tick "Leer", save, status line, row gone at home.

## Risks

- Matching by names can take from a row the cook did not use (e.g. two kinds of milk): only
  the first matching row is used per line, and nothing happens without "Speichern".
- Saving twice (reload of the post) is prevented by the redirect; a second visit to the last
  screen shows the sheet again with the new amounts, which is correct.

## Acceptance criteria

- The last cooking screen shows "Was ist aufgebraucht?" only when the pantry has something
  the recipe used; same-unit amounts are taken out, the rest asked; nothing changes
  without "Speichern"; texts in de, en, es, gsw-zh, gsw-be; help entry.

## Out of scope

- Offline pantry changes through the outbox (ADR 0040 point 7): next stage
  (`pantry-offline`), since the cooking mode's post needs the network today.
- A "Gekocht" action in the diary and the opened-too-long hint (storage rules, 20d part 2).
