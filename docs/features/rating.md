# Rating per person: stars next to "Tolerated it?", never part of the traffic light

> How the feature works and why. Formerly ADR 0055 (2026-12-08); kept as a feature description since the feature is live.

## Context
Wish 35 ([big-directions.md](../plans/big-directions.md#35-rating-per-person)): stars and
"cook again?" per person and recipe, a taste axis separate from tolerance. Three later
features read it: "Fill the week" (favourites everyone rated well, [week-fill.md](week-fill.md)), the monthly review
(32, counts) and a sort order "liked by everyone".

What exists today:
- **Favourite** (`RecipeExtras.Favorite`): one heart per household and recipe.
- **"Vertragen?"** (`RecipeExtras.Tried`, `TriedEntry`): per person yes/no, date and note,
  after cooking on the recipe page and on the cooking mode's last screen; feeds the diary,
  personal thresholds ([features/personal-thresholds.md](personal-thresholds.md)) and the list filter "Von allen vertragen".
- **Dislikes** (ADR 0006, "Tastes"): per person, ingredients someone does not like; list
  filter "Schmeckt allen" and a notice on the recipe page. Separate from the traffic light.

Open questions: what a rating is (stars, a yes/no "cook again", both), where it is stored,
where it is asked without a second prompt, how it shows in the list, and which words it
uses (German "Bewertung" already means the traffic light: "So bewerten wir").

## How it works
1. **One answer per person: one to five stars.** "Cook again?" is not a second question:
   it is what the stars say, written under them in words (1–2 "lieber nicht wieder",
   3 "geht so", 4–5 "gern wieder"). One tap per person, no second control to keep in sync,
   and the words keep the meaning clear for people who do not think in stars. Optional:
   a person who only answers "Vertragen?" has no stars, and that is not a zero.
2. **Stored in recipe extras, next to `Tried`, not inside it.** A new optional list
   `RecipeExtras.Ratings` of `RatingEntry(PersonId, int Stars, DateOnly On, DateOnly? First)`, one entry per
   person (the latest answer replaces the earlier one, the date moves; `First` keeps the day of the
   first one, for the [culinary journey](journey.md)). Taste and tolerance
   stay two axes (ADR 0006): a dish can be tolerated and not liked, or liked and not
   tolerated, and a rating never needs a tolerance answer first. `recipe-extras.json` lives
   in the household folder and is already in the backup and the export (ADR 0027, 0036).
   When a person is deleted, their ratings go with their `Tried` entries.
3. **Asked where "Vertragen?" is asked, in the same row.** The section on the recipe page becomes "Wie war's?" with one row per person of
   "Today for": the tolerance answer as today, and below it a row of five star buttons
   (44 px tap targets, `aria-pressed`, label "4 von 5 Sternen für Lena"). One tap stores
   the stars (an instant action, `js/instant.js`: lit at the tap, saved in the background,
   a plain form post without script, like the tolerance buttons); tapping the
   chosen star again clears it. The edit sheet of a row shows both answers. No extra
   prompt, no pop-up after cooking, no reminder. The cooking mode's last screen asks both at once
   with "Alles gut" or "Nicht ganz" ([after-cooking.md](after-cooking.md)).
4. **Never part of the traffic light, never a filter by default.** Stars do not change the
   verdict, the "why" or any suggestion that is about tolerance, and never move a recipe across
   verdicts. They are read by:
   - **Learned taste** ([plan](../plans/learned-taste.md)): among recipes that suit equally well, the
     default order "Passt am besten", the search, "Woche füllen", the vote and the new finds put
     what the party likes first and what somebody dislikes last. The person page shows it under
     "Taste" (`LearnedTasteField`): up to eight ingredients the person probably likes and four they rather do
     not, each from at least two dishes, the clearer the larger. What is in very many dishes and kitchen
     basics (water, salt, pepper, oil, sugar, flour, baking powder and other sachets) are left out, and so is what stands under "Does not like". Unticking one takes
     it back for good (`PersonProfile.NotLearned`, the only part that is stored); it stays there to be
     brought back, under "Taken back" once its signs are gone.
   - **List sort "Meiste Sterne"** (`sort=sterne`): recipes that every person of "Today
     for" rated 4 or 5 first, then by the lowest stars of the party, then by the mean, then
     unrated recipes in the usual order. A person without stars for the recipe counts as
     unrated, so a recipe only one person tried is not "liked by everyone". The verdict
     segment still applies first (Red stays hidden).
   - **Recipe row in the list:** nothing new; the list stays calm. The stars show on the
     recipe page only.
   - **Fill the week:** "rated well by everyone" = every person of the party 4 or 5.
   - **Monthly review (32):** counts of ratings given in the month and the dishes everyone
     rated 4 or 5; no averages over people.
   - **Vote (31):** may prefer recipes the party rated well when it picks candidates; that
     ADR decides.
5. **Words.** German texts use "Sterne" and "geschmeckt", never "Bewertung" or "bewerten",
   which mean the traffic light. The existing filter "Schmeckt allen" (no disliked
   ingredient) keeps its name; the new sort is about stars and says so. The glossary
   in `docs/design/README.md` gets a row "Sterne, „hat geschmeckt“" (don't say "Bewertung",
   "Rating", "Note"): how much a person liked a dish, never the traffic light.

## Consequences
- One optional list on `RecipeExtras` (no DB change, no contract change, no re-rating),
  one store method `SetRating(recipeId, personId, stars?)`, one endpoint, one sort value,
  one star icon and a star row component in the design system (`/design`), reused by 37.
- The "Vertragen?" section is renamed "Wie war's?" and grows by one row per person; the
  tolerance question and its diary and threshold effects do not change.
- The cooking mode's last screen gets the stars with one tap for everybody (`CookFinishCard`).
- A household that never rates sees nothing new except the star row and the sort option.

## Rejected alternatives
- **Stars plus a separate "cook again?" switch:** two answers that can contradict each
  other (five stars, "not again") for one feeling; the words under the stars carry it.
- **"Cook again?" only (yes/no):** too coarse for "Fill the week" and the sort; "geht so" is
  the most common answer and needs its own place.
- **Stars inside `TriedEntry`:** couples taste to tolerance; a rating would need a
  tolerance answer first, and the diary and threshold logic would have to ignore a field.
- **Household rating instead of per person:** the party changes from meal to meal; "liked
  by everyone" only works per person.
- **Stars on every list row:** noise on the main list, which is about the traffic light;
  the sort brings the liked ones up without decorating every row.
- **Stars that outrank the fit:** the default order is about fit for the party (ADR 0006), so
  stars never move a recipe across verdicts or above a better search hit. Among recipes that suit
  equally well, the [learned taste](../plans/learned-taste.md) orders them since its stage 2 (it
  replaced "taste never touches the default order").
- **A rating prompt after cooking** (pop-up, notification): the existing row on the last
  cooking screen is enough; reminders are wish 30 and opt-in.
