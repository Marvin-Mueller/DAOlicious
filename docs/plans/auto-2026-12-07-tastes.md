# Plan: tastes per person ("doesn't like olives")

Status: stage 1 implemented · Date: 2026-12-07 · Origin: automated (Marvin's wish `tastes`,
split prepared in [ADR 0006](../adr/0006-today-for-and-groups.md))

## Problem and benefit

A household cooks for people with different intolerances **and** different tastes. Today the
app only knows what someone does not tolerate. "Robin doesn't like olives" is a reason to skip
or adapt a recipe just as often, but it must not turn a recipe yellow or red: the traffic light
is a statement about tolerability (CLAUDE.md, ADR 0006).

## Alternatives

- **Dislikes as avoided traits (like allergies)**: would change the verdict and hide recipes.
  Rejected: taste and tolerability are two axes and do not mix (ADR 0006).
- **Pick dislikes from a list of known ingredients**: needs the knowledge base or a scan of
  all recipes at runtime, and a long picker on the phone. Rejected for stage 1; free text with
  forgiving matching is enough and costs nothing at runtime.
- **Match against the raw recipe line**: "Olivenöl" would hit "Oliven". Rejected; the
  canonical name stored at import is cleaner.

## Design

- Domain: `PersonProfile.Dislikes` (optional list, the person's own words; old
  `profiles.json` files read as before, empty lists are not written). Pure `TasteRule`:
  - `Clean`: split at commas, semicolons and new lines, trim, drop duplicates
    (case-insensitive), at most 20 entries of 40 characters.
  - `Matches(dislike, canonicalName)`: the whole name or a word of it equals the dislike or a
    likely singular (German plural endings: "Oliven" → "olive", "Bohnen" → "bohne"); forms of
    4+ letters may also be the head of a compound ("Garnelen" → "riesengarnele"). The head of
    a German compound decides what it is, so "Oliven" does **not** match "olivenöl", and short
    words only match whole words ("Eis" not in "Reis").
  - `Find(people, canonicalNames)`: one `TasteNote` (person, dislike, matching canonical name)
    per person and dislike.
- Web: field "Mag nicht" (comma-separated) per person under Settings → People
  (`/profile/speichern` stores it); callers that do not edit tastes keep them.
- Recipe page: below the traffic light panel a quiet, neutral box "Geschmack" with one line
  per note ("Robin mag Oliven nicht", "Im Rezept: 50 g schwarze Oliven") for the people of
  "Today for", and the hint that the traffic light stays the same.

## Architecture

Ingest already stores `canonical_name` per recipe line (`ingredients_json`), so nothing
changes in the ingest or the DB. Runtime only compares strings of the profile with stored
fields: no knowledge base, no scoring, deterministic (ADR 0001). `TasteRule` lives in the
domain next to `VerdictRule` (pure, no I/O); the Razor page calls it with data from
`IRecipeQuery` and `AudienceResolver` (ADR 0004).

## Tests

- `TasteRuleTests` (domain): singular, multi-word and compound matches; no match for
  "olivenöl", "reis" with "Eis", empty values; cleaning and caps; notes per person.
- `TasteTests` (web): recipe page shows the note with the recipe line and keeps the verdict;
  no box without dislikes; saving the form stores cleaned dislikes and the page shows them;
  saving without dislikes keeps them; older profile files load.

## Risks

- Matching is word-based on German canonical names: English or Spanish words ("olives")
  do not match yet; the hint in en/es says to use the German names.
- Unusual plurals or synonyms ("Champignons" for "Pilze") do not match; the person adds the
  word.

## Acceptance criteria

- A person can enter, change and clear dislikes; the traffic light never changes because of
  them.
- A recipe with a disliked ingredient shows who does not like what and which line it is,
  only for the people chosen under "Today for".

## Out of scope (later stages)

- Badge or filter on the recipe list ("without olives for Robin").
- Substitute suggestions for disliked ingredients.
- Matching in other languages via the stored display names.
