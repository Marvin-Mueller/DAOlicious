# Shopping together in one market (wish 42b)

- Status: stage 1 built (this PR), stage 2 open
- Date: 2026-12-08
- Origin: automatic (developer agent), Marvin's wish 42b; design in ADR 0064 and
  `auto-2026-12-08-shop-together-design.md` (#357, this PR is stacked on it)

## Problem and benefit
Two people in the same supermarket walk the whole store twice with the same list. The list is
already live (ticks show on every phone, `GET /einkauf/live`), but nothing says who fetches
what. Splitting by department ("you take produce and dairy") is what people do by voice; the
app now suggests that split from the open lines and the market's walking order.

## Alternatives considered
- Assigning single lines: dozens of taps before leaving (ADR 0064, rejected there).
- A second live channel (websockets, SignalR): the version stream already carries every change.
- A separate page or mode: the trip card is where the household says where and how it shops.

## Fit (developer.md 4b)
1. **Flow:** the trip card on `/einkauf` ("Hier kaufst du ein") gets one more block under the
   market: a hint and "Gemeinsam einkaufen". No new page, tab or setting. Hidden without a chosen
   market (the card is not there) and with fewer than two people in the household.
2. **Concepts:** reuses departments and the household's walking order per market (ADR 0024,
   `MarketWalkOrderStore`), the household's people (`ProfileStore`, guests left out) and the
   trip (`shopping-trip.json`): the split is a property of the trip and ends with it. No new
   person list, no new market list.
3. **Design system:** the sheet is the standard popover sheet; people are the existing checkbox
   chips (`chip-choices`); departments in a running split are plain chips that are buttons. One
   small style file `css/together.css`.
4. **Architecture:** the split is a pure function in `DAOlicious.Data` (`ShoppingSplit`, next to
   `ShoppingDepartments`), the stored split lives with the list and the trip in
   `ShoppingListStore` (partial file `ShoppingListStore.Together.cs`, same lock, same version
   bump), endpoints in their own file mapped from `MapShoppingEndpoints` (Program.cs unchanged).
   Runtime stays read-only and offline: no network, no LLM, no scoring.

## Design
- `ShoppingSplit.Suggest(people, openByDepartment)`: departments with open lines in walking
  order, cut into one contiguous run per person; the largest part is as small as possible
  (binary search over the limit, greedy cut), earlier people take a department on a tie, every
  person gets at least one department while there are enough. `Move` gives a department to the
  next person (last to first), keeping walking order. Deterministic.
- `shopping-together.json` (household folder, in `DataFiles` and `deploy/restore-data.sh`):
  `{ startedAt, parts: [{ personId, departments }] }`. Ends with "Beenden", with "Liste leeren",
  when the trip's market changes or ends, and on its own after 6 hours. Needs a chosen market
  and at least two people.
- Posts: `/einkauf/zusammen` (start with the picked people, this device's person first),
  `/einkauf/zusammen/verschieben` (department to the next person), `/einkauf/zusammen/beenden`.
  All with antiforgery, enhanced (the page patches in place).
- UI (`TripTogether.razor` in `TripMarketCard`): before, hint plus "Gemeinsam einkaufen" opening
  the sheet "Wer kauft mit ein?" (this device's person preselected when signed in) and
  "Los geht's"; while running, each person (this device's as "Du") with the open count of their
  departments, every department a chip that gives it to the next person, and "Beenden".

## Stages
1. **This PR:** split, store, sheet, give on, stop, counts; unit tests and a phone E2E.
2. **Next (stage 2, same wish):** "Nur meinen Teil" view per device (cookie for the length of the
   split), department headings in the list carry their person ("Milchprodukte · Tom") and other
   parts look quieter, "Wer bist du?" once without an account (cookie `dao-ich`), and who ticked
   a line (`ShoppingEntry.DoneBy`, "Tom hat es"). Then help entry and a tour.

## Test strategy
- `ShoppingSplitTests` (Data): balanced contiguous parts, ties, more people than departments,
  determinism, moves (also with an own walking order), and 500 generated cases against a brute
  force: every department once, in order, largest part optimal, nobody empty while possible.
- `ShoppingTogetherStoreTests` (Web): needs a market and two people, version bump, move is
  stored, 6-hour end, ends with "Beenden", "Liste leeren" and a market change; people filter.
- E2E `walk-order.spec.ts` (phone, same file as the walking order so they never share the trip
  at the same time): pick both people, start, every department belongs to someone, a tap moves
  one, "Beenden".

## Risks
- Shared trip state in E2E: kept in one spec file with the walking order test.
- The split is household-wide: two phones see the same split, which is the point; it is never
  a permission (anyone can still tick any line).

## Acceptance criteria
- With a chosen market and two or more people, "Gemeinsam einkaufen" splits the open
  departments into contiguous, balanced stretches and every phone shows the split.
- A tap on a department gives it to the next person; "Beenden" ends it; emptying the list or
  ending the trip ends it too; after 6 hours it is gone.

## Out of scope
- Different markets per person (42c, waits for 48b), live claiming of single lines, location.
