# Plan: reuse the alternatives component

Status: done (PR #129) · Date: 2026-12-07 · Origin: automatic (backlog `dedupe-razor-alternatives`, duplication sweep 2026-12-07)

## Problem

jscpd found four Razor clones: the recipe row markup in `Home.razor` and
`TolerableAlternatives.razor` (two clones, 24 lines), the "recipe not found" empty state in
`EditRecipe.razor` and `RecipeDetail.razor`, and the iPhone/Android switch in
`ShareSetupPage.razor` and `TimerSetupPage.razor`. A change to one copy (a new meta item, a
fixed label) silently misses the other.

## Alternatives considered

Using `TolerableAlternatives` itself on the home page (the backlog wording) does not fit: it
queries its own recipes and adds a section heading. The shared part is the row, so the row
becomes the component and both lists use it.

## Design

- `Components/UI/RecipeRow.razor`: link, picture or initial, title, traffic light, time, a
  `ChildContent` slot for what a list adds (favourite, flags, "Tolerated it?"), then the
  taste note; parameters `OfflineKeep` and `MetaTour` keep the home list's attributes.
- `Components/UI/RecipeNotFound.razor`: the empty state with the way back to the list.
- `Components/UI/GuideDeviceNav.razor`: the segmented device switch; each guide passes its
  own `Link` function and current device.

Markup and classes stay the same, so CSS, tours (`data-tour="verdict"` on the first row) and
offline keeping (`data-offline-keep`) are unchanged. The only difference: the home list now
escapes the recipe id in the link, like the alternatives already did (ids are slugs).

## Tests

Existing Web tests and E2E flows cover the list, alternatives, not-found and the guides;
`scripts/duplication.sh` shows the clones gone. No behaviour change, so no new tests.
