# Shopping list: no primary button on red recipes

- Status: implemented (automated)
- Date: 2026-12-07
- Origin: backlog "Ready" (`shopping-red-without-cta`, review #26, note 12)

## Problem and benefit

On the recipe page, „Auf die Einkaufsliste“ ("Add to shopping list") is always the main
button, even when the recipe is red for "Today for" (load-bearing ingredient without a
substitute). So the app invites you to exactly the recipe it warns about.

## Alternatives considered

- Hide the button on red recipes entirely: rejected, anyone cooking for others or
  adapting the recipe themselves should still be able to shop.
- Extra warning on the button: rejected, the verdict is right above it.

## Design

`RecipeDetail.razor`: for `Verdict.Red` (for the selected people) the button gets
`btn--secondary` instead of `btn--primary`. No new texts, tokens or components.

## Architecture

Presentation only in `DAOlicious.Web`, uses the verdict evaluated at runtime. No ADR needed.

## Test strategy

Web test: red case `btn--secondary`, yellow case `btn--primary`. Screenshots light/dark.

## Risks

None; purely the weighting of a button.

## Acceptance criteria

- Red recipes: button secondary. Green and yellow: unchanged, primary.

## Out of scope

Substitute per axis on the list (`shopping-substitute-per-axis`).
