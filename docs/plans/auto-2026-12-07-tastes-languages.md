# Dislikes in every language (automatic)

Status: built · 2026-12-07 · origin: developer agent, backlog entry `tastes-languages`
(idea from #18).

## Problem and benefit

Tastes (ADR 0006) compare each person's dislikes with the canonical ingredient names stored
at import, which are German. Someone who uses the app in English or Spanish types "garlic"
or "aceitunas" and gets no note, although the recipe is shown with "garlic" in that language.

## Alternatives considered

- A translation table of ingredient names at runtime: a knowledge base lookup at runtime,
  against `CLAUDE.md`. Rejected.
- Translating the dislike when it is saved: needs a dictionary or an LLM at save time; and
  the profile would show words the person did not type. Rejected.
- Matching single words of translated names like the German rule does: the head of an
  English phrase is at the end ("olive oil"), of a Spanish one at the start ("aceite de
  oliva"), so "olive" would wrongly hit olive oil. Rejected in favour of a strict match.

## Design

- Domain `TasteRule.MatchesTranslated`: the whole translated item equals the dislike once both
  are in the singular (adds English/Spanish "es" and English "ies" → "y"; the German rules and
  the strict own-tolerance match `MatchesWhole` keep their German endings only).
- `TasteRule.Find` takes the translated items as an optional third argument; canonical names
  still match first and broadly.
- Data: `RecipeTranslations.ReadSearchTerms` returns titles and items separately
  (`TranslatedTerms`); the list item carries `TranslatedNames` (null in German or without a
  translation). The search terms are unchanged.
- Web: the recipe list (`RecipeListView.Tastes`) and the recipe page (`TasteNotes`, with the
  translated line items when the recipe is shown translated) pass them on.

## Architecture

Runtime only compares strings that ingest stored (the translated items from
`recipe_translations`, written at import). No lookup, no network, never part of the verdict.
Domain stays pure. No schema or contract change.

## Test strategy

- `TasteRuleTests`: translated matches (plural forms, whole name), no match for phrases with
  another head, German and own-tolerance matching unchanged, `Find` with translated names.
- `RecipeTranslationTests.List_CarriesTranslatedItemsForTastes`: English list carries the
  items, German and untranslated rows do not, `Find` names the translated item.
- Real app, demo seed, English, dislikes "garlic" and "courgette": the list shows
  "Kim doesn't like garlic, Kim doesn't like courgette" on the pasta and "garlic" on the gratin
  and on the gratin's recipe page.

## Risks

A dislike in another language only matches a whole translated item ("young Gouda" is not
"Gouda"): some misses, never a wrong note about another ingredient.

## Out of scope

Accents ("limon" vs "limón"); matching translated items in Swiss German (dialects use the
German names anyway).
