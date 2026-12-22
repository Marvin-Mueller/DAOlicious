# Shopping together: a split of the trip on top of the live list, no new channel

> How the feature works and why. Formerly ADR 0064 and the plan `docs/features/shopping-together.md`
> (2026-12-08); kept as a feature description since wishes 42b and 42c are live.

## Context
Wish 42 ([big-directions.md](../plans/big-directions.md#42-shopping-together-live)): two
or more people shop the same list at the same time, in one market or in several, and see
each other's ticks live. The live half was already there: `GET /live`
(`LiveEndpoints`) streams the household's data stamp and open lists reload in place, ticks
are explicit states (ADR 0017). What the feature adds is **who takes which part**.

## How it works
1. **A split of the list, not a new page or mode.** "Gemeinsam einkaufen" is a quiet link
   at the end of the count line under the switch (`TripTogether.razor`). Its sheet picks who
   shops along (chips of the household's people, this device's person preselected);
   "Los geht's" stores the suggested split. While it runs, the row below the count shows each person's part
   with its open count, every department or market as a chip that gives it to the next
   person, and "Beenden". Without a chosen market the departments follow the default walking
   order. With fewer than two people (guests do not count) the link is not shown.
2. **One market (42b): parts are departments, in walking order.** `ShoppingSplit.Suggest`
   (pure, `DAOlicious.Data`) cuts the departments with open lines, in the market's walking
   order, into one contiguous run per person so that the largest part is as small as
   possible; ties go to the earlier person. Single lines are never assigned.
3. **Several markets (42c): parts are markets.** When open lines wait in at least two of the
   trip's markets (`ShoppingSplit.ByMarket`, counted like the list's market sections of 48b,
   [multi-market-trip.md](multi-market-trip.md)), `ShoppingSplit.SuggestMarkets`
   cuts the trip's markets in trip order the same way. The person who started gets the
   current market, so lines bought anywhere (which join it) stay with them. Each market
   section of the list says whose it is ("Migros · Tom"). A market added to the trip later
   belongs to the starter (`MarketOwner`); one taken off the trip disappears from the card.
   With all open lines in one market the split falls back to departments.
4. **Stored with the trip, household-wide.** `shopping-together.json` next to
   `shopping-trip.json` (`ShoppingListStore.Together.cs`, in the backup): started at, the
   parts, and whether they are markets. Every change bumps the household's stamp, so all open
   lists reload with it. It ends with "Beenden", with "Liste leeren", when the trip ends, and
   on its own after 6 hours (a forgotten split must not shape tomorrow's list). A split by
   department also ends when the current market changes; a split by market survives
   "Jetzt hier", because each person is at a different market anyway.
5. **No new channel, no new service.** The version stream carries the split's changes; one
   machine stays one machine. No network or LLM at runtime.

## Limits (built on purpose, or not yet)
- No "only my part" view, no "who ticked it" line and no "Wer bist du?" for households
  without accounts yet: the card shows all parts, everyone can tick any line. Listed as
  ideas for later in the 42c PR.
- Sharing as text, print and Bring! stay the whole list; the split is for walking the store.
- Native app (18c): the split is not part of `/api/app/v1` yet.

## Rejected alternatives
- **Websockets, SignalR or a Blazor circuit for live ticks:** the version stream already
  does it with one idle connection per open list and works with the offline sync.
- **A separate "shopping together" page or tab:** the list itself is where the household
  already says where and how it shops.
- **Assigning single lines to people:** dozens of taps before leaving; departments and
  markets are what people actually split.
- **Claiming lines live ("Ich nehm's")**: a race that ticking already settles.
- **Splitting by recipe:** a recipe's lines are spread over the whole store.
- **Location tracking to suggest parts:** privacy cost for a choice made in a second.
- **A share link for a helper without an account:** the public list is read-only on
  purpose; ticking without an account would be a security change for a rare case.
