# Plan: food and symptom diary

Status: stage 1 in progress · Date: 2026-12-07 · Origin: Marvin (project chat, 2026-12-07:
"can the app help find out whether someone has a histamine intolerance?")

## Problem and benefit

The app cannot and must not diagnose an intolerance: even doctors have no reliable single
test for histamine intolerance; it is usually narrowed down with a guided elimination diet
and a targeted re-test. What helps on that way is a diary of what was eaten and how one
felt, so patterns become visible ("complaints often after aged cheese, tomatoes and wine")
and the doctor gets a clean overview. DAOlicious already knows the ingredients and their
histamine and lactose loads for every recipe, and people already answer "Tolerated it?".
A diary that builds on both costs little typing and gives hints a paper diary cannot.

Framing everywhere: **hints, never a diagnosis**. No "you have HIT", no probabilities.
The disclaimer rule stays as it is (once under Settings → "How we rate" plus the info icon).

## Stages (one PR each, stacked)

1. **Diary** (`/tagebuch`): per person, log a meal (a recipe from the collection or free
   text, time) and complaints (kind, strength, time, note) in a few taps; a timeline by
   day; "Tolerated it?" answers show up in it; delete entries. Reachable from the settings,
   the "Tolerated it?" section and an app-icon shortcut. Stored in `food-diary.json`,
   included in the backup, in the export ZIP (#86) only with the diaries the downloader may see, and deleted with the person. ADR 0025.
2. **Hints**: pure domain counting (`DiaryPatterns`): which ingredients and which load
   classes (histamine-rich, liberator, DAO blocker, lactose) come up before complaints
   noticeably more often than otherwise, and which seem fine. Only after enough entries;
   "note in profile as not tolerated" reuses `ToleranceSuspects.Note`.
3. **Report for the doctor**: a print page (`/tagebuch/bericht`, print to PDF like the
   recipe print) for a chosen period: complaints, meals, hints, the person's settings, one
   line "self-recorded, not a diagnosis".
4. **Elimination phases** (optional per person): avoidance (10–14 days), test phase
   (re-introduce one food at a time), long-term diet, following the published three-step
   approach of SIGHI. Shows the current phase and day, short guidance per phase, a
   "test food" marker on meals and the test results in the hints. Guidance text only;
   the rating itself already follows the list.

## Alternatives considered

- **A score "likelihood of histamine intolerance"**: rejected (medical promise, CLAUDE.md).
- **Store the diary in `recipe-extras.json`**: rejected. That file is per recipe; the diary
  is per person and time, holds free-text meals and complaints, and needs its own
  visibility rule.
- **Copy "Tolerated it?" answers into the diary**: rejected; the diary reads them from
  `recipe-extras.json` so there is one source and no drift.
- **Look up ingredients of a free-text meal at runtime** (knowledge base): rejected
  (ADR 0001). A free-text meal only counts for the hints when its words name an ingredient
  the collection already knows (plain comparison with stored canonical names, stage 2).
- **LLM summaries of the diary**: rejected (cost, runtime rule, and a summary reads like a
  diagnosis). Counting is enough and explainable.

## Design (stage 1)

- `DAOlicious.Web/Diary/`: `DiaryEntry` (id, person, time, kind meal/complaint, meal:
  recipe id + title + snapshot of the recipe's ingredient lines with their loads, or free
  text; complaint: kinds, strength 1–3, note), `DiaryStore` (`food-diary.json`, lock,
  `JsonListFile`, max 2 years kept), `DiaryAccess` (who may see whose diary),
  `DiaryEndpoints` (`POST /tagebuch/mahlzeit`, `/tagebuch/beschwerden`, `/tagebuch/loeschen`).
- The meal snapshot is taken when the meal is logged (cheap DB read of stored lines and
  flags): hints stay stable when the recipe is edited, re-rated or deleted.
- Times are local (household time zone, `AudienceResolver`) and stored with offset.
- Visibility: a person's diary is visible to the account linked to that person
  ("That's me"); a person without a linked account (a child, a guest) is visible to every
  account of the household; without accounts (local runs) everything is visible.
- Page `DiaryPage.razor` (`/tagebuch?person=<id>`): person chips (only visible diaries),
  two buttons "Meal" and "Complaints" opening sheets, a timeline grouped by day (newest
  first, 14 days, "earlier" link), "Tolerated it?" answers as day entries.
- Meal sheet: today's planned recipes as one-tap chips, a text field with the recipe
  titles as suggestions (exact title = recipe, otherwise free text), time (default now).
- Complaints sheet: kinds as chips (head, stomach/bowel, bloating, nausea, skin/flush/itch,
  nose, heart/circulation, tiredness, other), strength segmented (mild/medium/strong),
  time, short note.

## Architecture

Runtime stores user input and reads stored fields (like favourites, notes and "Tolerated
it?"), no scoring, no knowledge base, no network. A new data store and a new visibility
rule → ADR 0025. File listed in `DataFiles` (ops backup); the export ZIP carries only the visible diaries.

## Tests

- Store: add/remove, order, keep window, reload, person removal, corrupt file.
- Access: linked account sees only own + unlinked people; no accounts = all.
- Endpoints: meal from recipe title stores the snapshot, free text, complaint validation,
  foreign person refused, delete.
- Page: timeline, chips, tried answers, empty state.
- E2E (phone): open sheets, log a meal and complaints, entry shows, delete.

## Risks

- Health data: on the volume like the profiles, never leaves the server except backup and
  the person's own export; the privacy page names it.
- Household accounts can see the diary of people without an account; stated on the page.

## Acceptance criteria (stage 1)

- In under 10 seconds a person logs "headache, medium, now" from the home screen shortcut.
- A meal from the week plan is one tap.
- Entries show by day with time; deleting works; other accounts cannot see a linked
  person's diary.
