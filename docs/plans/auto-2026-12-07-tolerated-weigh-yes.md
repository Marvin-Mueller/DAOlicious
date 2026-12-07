# Plan: weigh "Yes" answers in the common-ingredient hint

Status: done (PR #128) · Date: 2026-12-07 · Origin: automatic (backlog `tolerated-weigh-yes`, idea from #104)

## Problem and benefit

"What didn't agree with {person}?" (#79, #104) counts the likely causes across the recipes a
person answered "No" for. An ingredient that is simply everywhere (garlic, onion) tops the
list even when the person tolerated it in many other recipes, so the hint points at the
wrong thing and invites noting a harmless ingredient.

## Alternatives considered

- **Drop an ingredient once its "Yes" share reaches its "No" share**: hides information and
  is harsh with one or two "Yes" answers. Rejected: rank lower and say so instead.
- **Statistical test (odds ratio, confidence)**: too few answers per household to mean
  anything; a plain share difference is honest and explainable.

## Design

- `DAOlicious.Domain.CommonCauses.For(untolerated, settings, tolerated = null)`: counts both
  sides with the same rules (red recipes skipped, only likely causes, once per recipe);
  `CommonCause` gains `Tolerated`, `OfTolerated` and `Weight` = No share - Yes share.
  Order: weight, then count, then first appearance; `MinCount` still applies to "No".
- `Web/Recipes/TriedCommonCauses`: a recipe counts as tolerated only when this person never
  answered "No" for it.
- `PersonCommonCauses.razor`: "in 2 of 3 recipes, but also in 1 of 1 tolerated ones" when the
  tolerated side weighed in; the hint says that such ingredients come further down.
  New key `People.Causes.CountTolerated`, hint updated in all five locales.

## Architecture

Pure domain function over stored flags and answers; runtime only reads JSON answers and
stored flags (no knowledge base, no scoring beyond the existing per-person evaluation).

## Tests

Domain: ranking with tolerated recipes, unchanged ranking without them. Web: the existing
test now carries the tolerated count; a page test checks the new line and hint.
The E2E `common-causes.spec.ts` still covers noting a cause (no new control).

## Out of scope

Weighing the food diary's hints (they count complaints, not answers).
