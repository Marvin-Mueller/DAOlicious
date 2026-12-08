# Monthly review: design (wish 32a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 32a
(`month-review-design`), direction 32 of [big-directions.md](big-directions.md#32-monthly-review).
Decision: [ADR 0052](../adr/0052-monthly-review-counts-stored-data.md).
Mock-up: [`docs/design/mockups/month-review.js`](../design/mockups/month-review.js).

## Problem and benefit
Living with an intolerance often feels like a list of what is not allowed. A short look
back ("18 dishes cooked, 5 new ones tried, 4 of them tolerated") shows the opposite: what
worked. It also makes the "Tolerated it?" answers and the diary feel worth keeping, and
gives something to share with family. All the data is already stored; nothing sums it up.

## Alternatives considered
- **Insights, streaks, scores, badges:** inference or pressure in a health context; the
  diary hints and the doctor report already cover patterns, with their own caveats.
- **A monthly push or e-mail:** waits for wish 30, opt-in there.
- **One review for the whole household:** mixes people's health data.
- **Server-side images:** `card-image.js` already draws cards in the browser.
- Details in ADR 0052, "Rejected alternatives".

## Fit (developer.md 4b)
1. **Flow and navigation:** looking back belongs to the diary, the place for "how did it go"
   per person. The card sits on `/tagebuch` of the chosen person: shown by itself in the
   first seven days of a month (for the month just ended), otherwise opened with
   "Monatsrückblick" next to "Bericht fürs Arztgespräch". No new tab, page, header button
   or settings section.
2. **Concepts:** no new store and no new list. The numbers come from the week plan, the
   diary and the "Tolerated it?" answers; the person switcher and `DiaryAccess.Visible`
   decide whose month a device sees, exactly as for the diary. "Beschwerden" counts like
   the doctor report. The only addition is an optional `FavoriteSince` date on the
   existing favourite flag.
3. **Design system:** a surface card, the standard sheet, `icon-btn` arrows, hint text and
   buttons exist. New: a row of up to three large numbers with a label under each
   (`<dl>`). 32b adds it to `docs/design/README.md` and `/design` as "number row" so later
   features (budget totals, nutrition) reuse it.
4. **Code architecture:** a pure `MonthReview` in `Web/Diary/` next to `DiaryHints`, a card
   component `DiaryMonthCard.razor` rendered by the diary page (one line there), styles in
   `wwwroot/css/diary-month.css`, sharing through `card-image.js`. Runtime only, no network,
   no LLM (ADR 0001).

Nothing had to be restructured.

## Design

### Numbers (per person, calendar month, household time zone)
| Line | Source | Rule |
|---|---|---|
| gekocht | week plan | dishes on past days of the month whose party included the person; leftovers once |
| neu ausprobiert | "Tolerated it?" | recipes whose first answer of the person falls in the month |
| neue Favoriten | favourites | `FavoriteSince` in the month (household-wide; old favourites without a date never count) |
| Vertragen / Nicht vertragen | "Tolerated it?" | answers given in the month, up to five titles each, then "und n weitere" |
| Im Tagebuch | diary | meals, of those from the collection; complaint entries |

Zero lines are left out; an empty month shows one hint naming the three sources.

### UI (draft wording, German; keys in `Locales/*.json` for all languages when built)
- **Card:** "Dein November", arrows to the previous and next month (back to the first
  stored entry, forward up to the current month), the number row, the groups above, one
  source line ("„Gekocht“ zählt Gerichte aus dem Wochenplan, bei denen du mitgegessen
  hast."), "Teilen". For another person the title is "November" without "Dein"; the
  person is already chosen in the switcher above.
- **Share sheet:** one hint ("Das Bild zeigt Gekochtes, Neues, Favoriten und was du
  vertragen hast. Beschwerden und „Nicht vertragen“ bleiben auf deinem Handy.") and "Als Bild
  teilen"; the image has the first name, the month and those lines only.
- **Help:** one common question "Was zählt der Monatsrückblick?".

## Architecture
- `Web/Diary/MonthReview.cs` (pure, takes plan entries, extras, diary entries, person,
  month, resolver for party keys).
- `RecipeExtras.FavoriteSince` (optional, additive JSON field, set and cleared in
  `RecipeExtrasStore.SetFavorite`).
- `Components/UI/DiaryMonthCard.razor`; month parameter `?monat=2026-11` on `/tagebuch`.
- No ingest change, no schema change, no new endpoint besides the page parameter, verdict
  API untouched.

## Stages
- **32b `month-review`:** everything above. E2E (phone, fresh household): a planned past
  dish and a "Tolerated it?" answer show in the card; arrows change the month; the share
  sheet opens and its button is visible where canvas exists.

## Test strategy
- Unit: `MonthReview` (party resolution, leftovers once, first answer only counts as new,
  favourites without date never new, month edges in the household time zone, empty month,
  title lists cut at five), `SetFavorite` sets and clears the date.
- E2E as in the stage; `sheets.spec.ts` gets the share sheet.

## Risks
- **"Gekocht" is "planned":** labelled with its source; switches to a cooked marker if
  one is ever stored.
- **Health data in a shared image:** complaints and "nicht vertragen" are never drawn;
  a unit test on the image model asserts it.
- **Feels like a score:** no comparisons with other months or people, no colours of the
  traffic light for numbers.

## Acceptance criteria
- ADR 0052 proposed, plan and mock-up in the repo, row 32b matches the stage.
- Mock-up rendered at 390 px in light and dark (card, share sheet, empty month) without
  horizontal scrolling or console errors.

## Out of scope
- Any product code (32b), push or e-mail, year reviews, comparisons between months.
