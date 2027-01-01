# Plate photo: own recipes first, any other dish as an estimate to correct

> How the feature works and why. Formerly ADR 0061 (2026-12-08); kept as a feature description
> since the feature is live. Reopened 2026-12-23: a dish that is no own recipe is estimated.

## Context
Logging meals is the chore that decides whether a diary is kept at all (ADR 0025), and a photo
is quicker than typing. The first version (wish 38,
[big-directions.md](../plans/big-directions.md#38-plate-photo-into-the-diary)) matched a photo
with the household's own recipes only and had nothing to say about a meal in a restaurant.

The reasons against guessing still hold: cream, wine, spices or flour in a sauce are on no
photo, amounts are rough, and a wrong food in the diary adds noise to the hints. So the guess is
a proposal, and the rules below keep it from counting for more than the person confirmed.

## How it works
1. **Today's dishes come first, without a photo.** The meal sheet offers what is planned today
   and what was cooked today (a "Tolerated it?" answer or stars from today,
   `PlateCandidates.CookedOn`).
2. **Two places, one flow.** "Foto vom Teller" in the diary's meal sheet (`PlatePhotoForm`)
   uploads to `/diary/plate`; the round scan button (ADR 0095) hands over what it recognises as a
   dish. From the diary the household's recipes go along (at most 150 titles with main
   ingredients, today's first); from the scan none do, it may be a restaurant's dish.
3. **One vision call in a background job** (`ImportJobKind.MatchPlate`, `plate_photo.py`), never
   at runtime (ADR 0001). It returns up to three ids from the sent list and the dish it probably
   is: name, dish type, and per food whether it is seen or only likely, with a span of grams.
   The dish is then rated like a menu dish (`rate-dishes`, ADR 0033), which adds the likely
   hidden ingredients of its type. Without `ANTHROPIC_API_KEY` both buttons are hidden.
4. **Own recipes win.** With matches the sheet asks "Ist es eines davon?" and offers the estimate
   as one more chip; without, the estimate is the main button. A picked recipe logs as a planned
   chip does, with calculated values.
5. **The estimate is corrected on its own page** (`/diary/plate/{id}`, `PlateDishPage`): name,
   foods to untick, foods to add, size of the serving. Every tap is kept in the folder
   (`plate-review.json`); an added food is rated by the same job without a
   second vision call. It may be typed in the language of the app: `TypedFoods` finds the German
   name in `data/typed-foods.json` and `names.json`. A food no list knows, or one of which only a
   part would match a German word ("coconut butter"), is named on the page as not rated, so
   silence is never read as harmless. A food added again under another name ("Sahne" after "no"
   to "Rahm") is back on the plate, and one that could not be rated returns to the field.
6. **It asks instead of approving.** The answer is "Eher nicht" or "Nachfragen", never "passt"
   ([rejected.md](../product/rejected.md)). Likely foods that matter to the person become
   questions ("Ist Rahm drin?" yes, no, not sure); the others are only named. One food is asked about
   once, whatever the photo and the table call it (cream as "Sahne" or "Rahm").
7. **Values are a span.** The low end counts the confirmed foods at their fewest grams, the high
   end also everything still open at its most, so an answer narrows it (`DishGuess`).
   Confirmed and open foods without grams or values are named below the span as not counted. Nutrients
   come from the food table (ADR 0031), never from the model. Energy is rounded outwards to
   50 kcal. When the table knows less than 80 % of the confirmed grams, no values are shown.
8. **The diary keeps only what is confirmed.** Foods still open are not stored, so hints never
   count a guess. The values are marked as an estimate (`MealNutrition.Estimate`): the entry and
   the day's line show them with "ca.", while averages, weeks, nutrient gaps, the CSV export and
   Apple Health / Health Connect leave them out (`DiaryNutrition.Calculated`).
9. **Privacy.** The photo goes to Anthropic for this one call and is deleted right after it, on
   success and on failure. Nothing about people goes along. The folder is deleted when the meal is
   logged, or after 24 hours. Only people who may see the owner's diary can open the page.

## Files in the plate folder
Written by the web app: `plate-candidates.json`, `plate-added.json`, `plate-review.json`. Written
by the job: `guess.json`, `dish.json`, and last `candidates.json`, which means "done". The shapes
are in the head of `plate_photo.py`, `dish.json` in [data-contract.md](../data-contract.md).

## Alternatives considered
- **Log the guess as it is:** rejected: a wrong meal in the diary is worse than one more tap.
- **One number instead of a span:** rejected: it looks measured.
- **Nutrition from the model:** rejected: not repeatable, and two sources would disagree.
- **Count estimates in averages and gaps:** rejected: a conclusion about a person must not rest
  on a guess of their portion.
- **Keep the photo in the diary:** rejected for now: health data, bigger backups, and the export
  would need image handling.
- **On-device recognition:** rejected: no model in the PWA is good enough; the native app might
  reconsider.

## Not built
The native app shows estimated meals but has no photo button yet; it opens the page in the browser.
