# Share a vetted recipe with another household (wish 17e)

Status: built · 2026-12-08 · origin: automatic (developer agent), wish 17e
Stacked on #325 (17c, households-invite). Design: [households design](auto-2026-12-08-households-design.md), ADR 0036.

## Problem and benefit
A household that found a recipe that works for its people (tolerated, with its own note and
photos) wants to pass it on to family or friends who use the app in their own household.
Today they can only copy the text; the receiver would import it again, lose the note and the
photos, and not know that it went well elsewhere.

## Alternatives considered
- **Public link to a recipe page** (`share-recipe-link`): rejected earlier (no unauthenticated
  page, no republishing of third-party recipe texts); still rejected.
- **Copy of the recipe row** into the receiver's household: double rows, a second rating, and
  re-rating would treat them apart. ADR 0036 already planned "membership plus copied extras".
- **Pick any household or account from a list**: would show every household's name to
  everyone once sign-up is public (17f). Limited to households that know each other instead.
- **The receiver accepts first (inbox)**: one more state and page for a family use case; the
  receiver can delete the recipe like any other (only their membership goes).

## Fit
1. **Flow:** sharing a recipe lives in the share sheet of the recipe page ("Rezept teilen").
   The sheet gets one section below the text, "An einen anderen Haushalt", only when this
   household knows another one. No new page, tab, header button or setting.
2. **Concepts:** no second recipe store: a membership in `recipe_households` (ADR 0036
   decision 5) plus the receiver's `recipe-extras.json` entry (note, categories, photos) and
   one new field `SharedFrom` there. The sender's "Tolerated?" answers belong to people the
   receiver does not have, so they travel as counts ("2 of 3 tolerated it"), never as answers.
3. **Design system:** existing sheet, `.hint`, `.btn--secondary`, `.field`/`.input select`,
   `role="status"` line with the check icon; the sender line is a hint with the home icon.
   Own stylesheet `css/share-household.css`.
4. **Architecture:** cross-household code lives in `Household/RecipeSharing.cs` (the only
   place that touches two households' stores); the membership write is `IRecipeCommands.Share`
   next to the purge in `SqliteRecipeCommands`. Runtime path: file and membership writes, no
   scoring, no network. Nothing restructured.

## Design
- **Who can send to whom:** household one to every household it started (17c), a started
  household back to household one. Not between two started households (they do not know each
  other), not for the agent's demo household (own DB).
- **Send** (`POST /rezept/teilen/haushalt`, antiforgery): only a recipe the sender has
  (`Share` checks the membership in one serializable transaction; an unclaimed row first gets
  household one's membership, as `write_db.py` does). Then the receiver's extras:
  note and categories only when they have none, photos copied under new names (deleting on
  one side never removes the other's), a deleted mark lifted, `SharedFrom` (sender, day,
  tolerated count, answered count).
- **Receiver:** the recipe is in their list, rated for their people like every recipe; the
  page shows "Von «Name» geschickt am …, dort von 2 von 3 vertragen." Household one has no
  name; started households see it as "Haupthaushalt".
- **After sending** the sheet opens again with "Geschickt an «Name»." (`?geschickt=<id>`).

## Test strategy
- Data: `RecipeHouseholdsTests` (share adds the membership and keeps the sender, unclaimed
  row stays household one's, only what the sender sees, nothing without the table).
- Web: `RecipeSharingTests` (targets both ways, note/photos/counts, own note kept, deleted
  mark lifted, unknown targets and recipes refused).
- E2E: `accounts.spec.ts` (phone): household one sends a recipe to the freshly started
  "Nachbarn", sees the status in the reopened sheet, the neighbour sees the recipe with the
  sender line.

## Risks
- Photos still share one folder for all households (ADR 0036, still open for 17d); copies
  use new random names, so nothing is shared by reference.
- The receiver cannot refuse; they delete the recipe like any other.

## Acceptance criteria
- Household one sends a recipe to a started household; it appears there with note, photos
  and the tolerated count; nothing of the receiver's own is overwritten.
- No household sees a target it does not know; the demo household has none.

## Out of scope
- Sending between two started households, a chooser of accounts, an inbox, sending several
  recipes at once, keeping the copies in sync after later edits.
