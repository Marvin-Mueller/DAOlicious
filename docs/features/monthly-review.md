# Monthly review: a month card in the diary that only counts what is stored

> How the feature works and why. Formerly ADR 0052 (2026-12-08); kept as a feature description since the feature is live.

## Context
Wish 32 (Marvin, 2026-12-08, [big-directions.md](../plans/big-directions.md#32-monthly-review)):
per person and month, what was cooked, what was tolerated and which recipes became
favourites, counting only, in the diary, shareable as an image. What the app stores today:

- **Week plan** (`meal-plan.json`): `PlannedMeal(day, meal, recipe, party key)`; nothing
  marks a planned dish as actually cooked.
- **Diary** (`DiaryStore`): `DiaryEntry` per person: meals (with recipe id when logged from
  the collection), complaints with strength, phases. The doctor report already counts
  meals and complaint entries for a period (ADR 0025).
- **"Tolerated it?"** (`RecipeExtras.Tried`): one `TriedEntry(personId, tolerated, on)` per
  person and recipe, the latest answer wins.
- **Favourites** (`RecipeExtras.Favorite`): one flag per household and recipe, **no date**.
- The diary's access rule (`DiaryAccess.Visible`) decides whose diary a device may see.
- Sharing a card as an image exists for the kitchen card (`js/card-image.js`, Web Share,
  canvas, no server round trip).
- Rejected before: diagnosing, a "likelihood of intolerance" and an LLM summary of the
  diary (`docs/product/rejected.md`, 2026-12-07).

Open: which numbers, from which source, where the card sits, what may leave the phone, and
how "new favourite this month" can be counted without a date.

## How it works
1. **Counts only, from stored data, at runtime.** A pure `MonthReview.For(person, month,
   plan, extras, diary, today)` in `Web/Diary/` (no I/O, unit-tested) returns plain numbers
   and short title lists. No score, no ranking of the person, no comparison between people,
   no "because", no trend arrows, no LLM (ADR 0001, rejected.md).
2. **The numbers, per person and calendar month (household time zone).**
   - **Gekocht:** dishes from the week plan on past days of the month whose party included
     the person (a group or "alle" resolved as today, ADR 0006), leftovers counted once with
     their cooking day. Labelled "laut Wochenplan": the plan says planned, not eaten.
   - **Im Tagebuch:** meals the person logged, and of those from the collection.
   - **Vertragen / nicht vertragen:** "Tolerated it?" answers given in the month, with the
     titles (at most five each, then "und 3 weitere").
   - **Neu ausprobiert:** recipes with the person's first answer in the month.
   - **Neue Favoriten (household):** recipes marked as favourite in the month. This needs a
     date: `RecipeExtras` gets an optional `FavoriteSince` (set when the heart is switched
     on, cleared when off). Old favourites have none and are never counted as new; the
     household file reads unchanged.
   - **Beschwerden:** the number of complaint entries, as the doctor report counts them,
     nothing more (no foods next to it, no "worse than last month").
   - **Markierte Tage:** the day marks of the month per mark, in the report's wording
     ("Markierte Tage: Stress 3, Alkohol 1"; [plans/diary-cofactors.md](../plans/diary-cofactors.md)),
     never on the shared image.
   A number that is zero is left out; a month with nothing at all shows one quiet line.
3. **In the diary, as a card of the person's diary.** On `/tagebuch` for the chosen
   person, a "Dein Monat" card above the timeline in the first seven days of a month (for
   the month just ended) and on demand through "Monatsrückblick" next to the report
   button, which opens the current month so far, with arrows to earlier months back to the
   first stored entry. No new tab or page; the diary's person switcher and access rule
   apply unchanged, so nobody sees another account's month.
4. **Shared as an image, health counts stay on the phone.** "Teilen" renders the card with
   `card-image.js` (canvas, Web Share, download as fallback). The image carries the
   person's first name, the month, "Gekocht", "Neu ausprobiert", "Neue Favoriten" and the
   tolerated titles, but **never** complaints or "nicht vertragen" (health data); the
   share sheet says so in one line. Nothing is sent to the server or a third party.
5. **No new store, one optional field.** Everything is read from the existing household
   files; the only change is `FavoriteSince` (additive, through the existing extras store,
   no migration). No ingest change, no contract change with the Python strand.

## Consequences
- One pure helper, one optional field, one card component (`DiaryMonthCard.razor`) and a
  share button reusing `card-image.js`. No new endpoint beyond the month parameter of the
  diary page.
- "Gekocht" depends on the plan being used; a household that cooks without planning sees
  diary meals and "Tolerated it?" answers instead. The label says where the number comes
  from.
- New favourites start counting from the release that sets `FavoriteSince`.
- If cooking mode ever records "cooked" (a separate idea), "Gekocht" switches to that source
  in the same helper.

## Rejected alternatives
- **Insights ("you felt worse after cheese"), streaks, scores, badges:** inference or
  pressure in a health context; the diary hints and the report already exist for patterns.
- **A monthly push or e-mail:** waits for wish 30 and stays opt-in there.
- **A household review across people:** mixes people's health data; the card is per person.
- **Counting favourites from the backup history:** brittle and slow; a date on the flag is
  the honest source.
- **Server-rendered images:** an image library on the one Fly machine for something the
  browser canvas already does.
