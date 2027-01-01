# 0025. Food and symptom diary: own store per person, hints from counting

- Status: accepted
- Date: 2026-12-07

## Context

The maintainer asked whether the app can help find out if someone has a histamine intolerance.
It cannot diagnose (no reliable single test exists; diagnosis goes through a guided
elimination diet and re-tests). A diary of meals and complaints can show patterns and give
the doctor an overview. This is health data of a single
person, and so far all household state was shared by every account.

(2026-12-25: a row and "How are you?" on the start page replace the diary tab; see
[the start page](../features/start-page.md).)

## Decision

1. **Own store `food-diary.json`** next to the profiles, one list of entries with the
   person's id, listed in `DataFiles` (ops backup and restore). The household export ZIP
   leaves the file out and writes only the entries the downloading account may see
   (rule 2). Entries of a deleted person are
   removed with the person. Entries older than two years are dropped on the next change.
2. **First visibility rule per person.** A diary is visible to the account linked to the
   person ("That's me"). People without a linked account are visible to every account of
   the household. Without any account (local runs) everything is visible. The rule lives
   in one place (`DiaryAccess`) and every diary endpoint and page goes through it.
3. **Meal snapshot at logging time.** A meal from a recipe stores the recipe's ingredient
   names and their histamine/lactose load classes as they are stored in the DB at that
   moment (a read, no rating). Later edits, re-ratings or deleting the recipe do not
   change what was eaten.
4. **"Tolerated it?" stays the single source** for those answers (`recipe-extras.json`);
   the diary reads and shows them, it does not copy them.
5. **Hints are counting, not judging.** Patterns are a pure, deterministic count in the
   domain (meals followed by complaints within a time window versus all meals, per
   ingredient and per load class) with minimum numbers before anything is shown. No LLM,
   no probabilities, no diagnosis wording; texts say "came up before complaints more
   often", never "causes".

## Consequences

- The runtime rule of ADR 0001 holds: storing input and counting stored fields.
- Free-text meals count only through words that match canonical ingredient names already
  in the collection; anything else is visible to the person and the doctor, not counted.
- If more household state becomes personal later, `DiaryAccess` is the pattern to follow.

## Addendum 2026-12-08: the diary is a main tab

The diary first lived under Settings → Health, one row on `/profile`. It is daily use
(log a meal, log complaints) and will hold nutrition tracking (`docs/knowledge-base/nutrition.md`),
so it is now the fourth place in the main navigation (`NavMenu.razor`): Recipes, Week,
Shopping, Diary, Settings. That is the five-tab maximum of the design system; a sixth
place must replace one or move under another. The Settings row and its "Health" section
are gone, the app-icon shortcut and the "Tolerated it?" link already pointed at
`/diary`. Visibility (rule 2) is unchanged: an account without a visible diary sees
the empty state, as before.

## Addendum 2 2026-12-08: settings leave the tab bar

The maintainer asked whether Settings belongs in the main navigation. Most of `/profile` is the
household (people and what they tolerate, guests, access, invites, groups); the rest is
language, theme, accent and "How we rate". It is set up once and changed rarely: who eats
today is picked daily with the "Today for" chips, guests are added there too. So it is not
a place of the daily flow. The tab bar now holds four places (Recipes, Week, Shopping,
Diary); household and settings sit behind a round button at the far right of the top bar
with the signed-in person's initial (the people icon without one), as iOS apps place the
profile. Help was the "?" next to it and is now the first row of the settings. The page and its
address `/profile` are unchanged;
the tour target `nav-settings` moved to the button.

The freed slot goes to eating out (`/eating-out`, ADR 0033). It used to hang off the "Today
for" sheet and the person page, which nobody would search under Recipes, and the household
eats out often. The tabs are now Recipes, Week, Shopping, Eating out, Diary: full again,
so a sixth place must still replace one or move under another.

## Addendum 3 2026-12-10: a missing entry is not a good day

Rule 5 counted every meal without complaints afterwards as a meal without complaints, so a day
the person simply did not log read like a good day. One more entry kind, `NoComplaints` (one
per person and day, the day mark "Ohne Beschwerden" in the timeline's day row), records a good
day. A meal without complaints afterwards now counts only when its day has such a mark or a
complaint entry (`DiaryPatterns.Known`); otherwise it is unknown and left out of the hints and
the threshold offers, and the hints say how many meals that is. "Tolerated it?" answers are
explicit and count as before. The store, visibility, retention and export are unchanged.

## Addendum 4 2026-12-11: other triggers on a day

One more entry kind, `DayMark` (at most one per person and local day, stored at noon), with the
field `Factors` (`DayFactors` flags: alcohol, painkillers, exercise, period, stress, sick), set in
the timeline's day row or with the complaint sheet ([how it works](../features/day-marks.md)). A meal
counts for neither the hints nor the threshold offers when its day is marked, or when a complaint
that followed it within the window falls on a marked day (`DiaryDays`); the hints say how many
meals and days that is, the report lists the marks. Counting only: no weights, no verdict changes.
Store, visibility, retention and the household backup are unchanged. Kinds are stored as names:
an image older than this kind cannot read a diary that holds a mark and moves the file aside as
`food-diary.json.defekt` (`JsonListFile`), so a rollback past this change means restoring that copy.

## Addendum 5 2026-12-11: a guided test is a diary entry

The guided reintroduction ([features/reintroduction.md](../features/reintroduction.md)) stores a test
as one more entry kind, `Test`, in the same file: the food (canonical name), its FODMAP group,
the three day amounts (`DayGrams`), the first test day (`At`) and, when the person ends it
early, `EndedAt`. Test meals stay ordinary meal entries with `IsTest`, `TestGroup` and the
test's id (`TestId`); the day check writes the existing `NoComplaints` day mark. The running
test, its day, the next amount and the pause are computed at request time by the pure
`Reintroduction` rule from these entries; nothing else is stored. Test entries stay out of the
timeline, the report and the CSV export (`DiaryStore.For`), but go with the household data
export and its restore. As with day marks (addendum 4), kinds are stored as names: an image older
than this kind cannot read a diary that holds a test and moves the file aside as
`food-diary.json.defekt`, so a rollback past this change means restoring that copy.

Stage 2 (2026-12-12) adds three optional fields to the test entry: the result the person chose
(`Outcome`, stored as a name), the amount of an "up to" result (`ResultGrams`) and when it was
chosen (`ResultAt`). The effect itself lives only in the person's settings (ADR 0029 rule 2);
the fields are the history for the list of finished tests. An older image ignores them.

## Addendum 6 2026-12-31: a diary outlives the account

Rule 2 shows people without a linked account to the whole household. That fits a child, but not
someone who had an account that was removed or deleted: their diary now stays private
(`AccountStore.KeptPeople`, in `accounts.json`) and nothing is deleted. An invitation for that
person, made on their page, gives it back; "That's me" and a matching name do not link them.
The diary page and the person's page say that the diary is kept. Deleting the person deletes
their diary, as before. An older image ignores the list, so a rollback shows these diaries to
the household again.

All accounts of a household are equal (ADR 0015), so whoever makes the invitation could open it
themselves; the rule keeps a diary from being read by accident or in passing, not from a
determined member of the same household. An account that has a person keeps it: "That's me" is
answered only for an account without one. The dish vote is no diary data, so people whose
diary is kept can still be picked for there.

The list starts with the version that brought it: accounts removed earlier are not in it, and
their people count as people without an account.
