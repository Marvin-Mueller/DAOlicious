# Remove duplicates on the recipe page

Status: implemented · Date: 2026-12-07 · Origin: automatic (backlog `recipe-duplicates`, UX walkthrough)

## Problem and benefit

The recipe page said two things twice. "Rated for: …" sat in the traffic light box right
above the "Today for" chips, which show the same choice with pressed chips. The total time
stood in the header and again in the times list above the preparation. Every repeated line
pushes the ingredients further down on a phone.

The recipe list showed "Rated for" only with a single person, but the "Today for" chips
are there with a single person too (the person's chip plus "+ Guest"), so it repeated as well.

## Alternatives considered

- **Drop the "Today for" chips on the recipe page**: rejected, choosing the party right
  where you read the verdict is the main path and the chips carry the guest count.
- **Drop the total time from the header**: rejected, the header is what you see first;
  the times list keeps the parts (working, cooking, resting time) that only matter when
  you start cooking.

## Design

- `RecipeDetail.razor` and `Home.razor`: the "Rated for" text is gone (the chips always
  render on both pages and show the pressed choice); the key `Audience.RatedFor` is
  removed from all five locales. The "How we rate" info link in the traffic light box
  stays (it leads to the disclaimer). The times list no longer has a "Total" row and only appears when a part of
  the time is known. The edit page keeps its "Total" field.
- `app.css`: the info link loses its left margin when it stands alone.

## Architecture

Web project only (one Razor page, one CSS rule). No domain, data or ingest change.

## Test strategy

`RecipePageDuplicatesTests`: with one and with two people neither page says "Rated for",
the chips and the info link are there, total time only in the header, no times list with only a
total.

## Risks

Low. Someone used to "Total" in the list finds it at the top instead.

## Acceptance criteria

- No "Rated for" next to the chips on list and recipe page; info link stays.
- Total time once per recipe page.

## Out of scope

Further layout changes of the recipe page.
