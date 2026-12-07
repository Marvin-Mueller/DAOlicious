# Fish fillets get the histamine rating of fish

Status: done (PR) · Date: 2026-12-07 · Origin: automatic (backlog `fish-fillet`)

## Problem and benefit

The histamine lookup falls back to the head of a German compound (ADR 0007): "Gemüsebrühe"
→ "Brühe". For fish fillets the head is the cut, and the SIGHI list files "Filet" under meat
(well tolerated, depends on freshness). So "Lachsfilet", "Makrelenfilets" and
"Thunfischsteak" were all rated like a pork fillet, including high-histamine fish (tuna,
mackerel, herring). Fish without an entry of its own ("Lachs", "Zander") and smoked or salted
fish ("Räucherlachs", "Matjes") had no histamine rating at all. The food trait (fish allergy,
pescetarian) was already right; only the histamine axis was wrong. Fish is one of the most
important foods for histamine intolerance, so this is a wrong green on the core axis.

## Alternatives considered

- **Add every fish and cut to the SIGHI cache**: the list is third-party data from the
  private repo (ADR 0016); inventing entries there would blur what SIGHI says.
- **Exception list in the compound rule** (skip "filet" as a head): fixes fillets but not
  "Lachs", "Räucherlachs" or "Thunfischsteak" (no head at all).
- **Chosen**: a fish step in the knowledge base, only for ingredients whose trait match
  says "certainly fish", before the generic head rule.

## Design

`SighiProfileRepository.HistamineOfFish` (new partial `SighiProfileRepository.Fish.cs`),
called by `KnowledgeBase.LookupProfile` after exact name, alias and alcohol, only when the
trait match contains `Fish`:

0. Fish stock (last word ends in "brühe", "bouillon", "fond", "fumet", "sud") → the broth
   entry (avoid): a long-cooked stock is not fresh fish (review round 1).
1. Preserved products by a part of the name (matched across words): canned ("konserve",
   "dose") → canned fish, "in Essig"/"sauer eingelegt" → fish in vinegar, → their generic SIGHI entry: matjes and caviar
   → salted fish, rollmops/bismarck → marinated fish, stockfish/klippfish/bonito flakes/dashi
   → dried fish, fish fingers → frozen fish, anchovies → sardelle, worcester → fish sauce.
2. Smoked ("Räucher…", "geräuchert…") → smoked fish.
3. The listed fish in any word, last word first, with the cut ("filet(s)", "steak(s)",
   "loin(s)") and a plural or linking "s"/"n" stripped, also as compound head of a fish
   entry: "Makrelenfilets" → "makrele", "Heringsfilet" → "hering", "Thunfisch in Öl" →
   "thunfisch".
4. Only if the compound head is missing or a cut filed under meat ("Fischfilet"): the
   entry for fresh fish from the shop shelf (uncertain, depends on
   freshness): a recipe never says how fresh the fish is. With "assume fresh" (default)
   it stays green; without it, it is flagged, as SIGHI intends.

Only generic SIGHI keys are named in code, like the existing histamine aliases; when an entry
is missing (demo excerpt) the step returns null and the head rule runs as before.

## Architecture

Ingest-only knowledge base code (`DAOlicious.Knowledge`), pure, no I/O beyond the existing
loaders. Runtime unchanged: new flags are written at import, existing recipes are re-rated
by `ReevaluateOnStartup` after the deploy (rules changed). No schema change.

## Test strategy

`FishHistamineTests` with a small SIGHI fixture: unlisted fresh fish, listed high-histamine
fish under every cut, listed well-tolerated fish keep their entry, preserved and smoked fish,
fish fingers, meat fillets unchanged, fallback without fish entries, and the verdict with
and without "assume fresh". Probe against the full list in the cloud session (60 fish names
before/after) to check nothing outside fish moved.

## Risks

- More recipes with smoked salmon, tuna or anchovies become yellow/red for histamine. That
  is the correct reading of the list, not a regression.
- Fresh fish now carries "depends on freshness", visible in the reasons.

## Acceptance criteria

- "Lachsfilet" is no longer rated via "Filet"; "Thunfischsteak" and "Makrelenfilets" are
  avoid; "Räucherlachs" is avoid; "Schweinefilet" unchanged.
- All suites green.

## Out of scope

- Shellfish and molluscs (already listed generically).
- Freshness hints in the UI text (unchanged).
