# Plan: choose market chains

Status: built (automatic, developer agent), 2026-12-07. Origin: backlog `markets-chain-choice` (idea from #75).

## Problem and benefit

A search around home lists every supermarket of every known chain (up to the list cap).
Most households shop at two or three chains; the others are noise in the list and on the
map, and the favourites are only a partial answer (they are single markets, not chains).
Tapping "Migros" and "Coop" once keeps the page about the markets that matter.

The second half of the backlog entry ("set the radius") is already covered: "Search this
area" on the map posts a radius that matches the visible map (`MarketMap.razor`). Nothing
to build there.

## Alternatives considered

- **Chain choice stored per household** (a JSON store next to the DB): every new store
  adds to the `household-store` risk from the architecture review, and which chains one
  person passes on the way home is a per-device habit like the theme. Rejected for now.
- **Filter the ingest's Overpass query by chain**: would make the choice cost a new search
  (and the 60-second throttle) and lose the markets when the choice changes. Rejected: the
  filter runs over the stored snapshot at render time, no network.
- **JS-only filter**: would not work without scripts and would need its own state. The page
  is static SSR with form posts everywhere; chips are form posts like "Today for".

## Design

- `Web/Shopping/MarketChains.cs` (pure): available chains of the nearby markets (most
  markets first), cookie parse/format, toggle, active = chosen ∩ available (empty = all, so
  a choice from another area never hides every market), filter, brand spelling of a key.
- `POST /einkauf/maerkte/ketten` (antiforgery, like the other market posts): `kette=<key>`
  toggles one chain, `alle=1` clears; stores the cookie `maerkte-ketten` (HttpOnly, Lax,
  1 year, deleted when empty) and redirects to `?ketten=1`, which scrolls back to the chips.
- `Components/UI/MarketChainChips.razor`: chips "All" + one per chain with `aria-pressed`,
  shown above the nearby list when it has at least two chains; a hint that "Your markets"
  always stay. `MarketsPage.razor` filters the nearby list and the map markers; favourites
  are never filtered.
- Texts: `Markets.Chains`, `Markets.Chains.All`, `Markets.Chains.Hint` in de, en, es,
  gsw-zh, gsw-be. Chain names are brand names (data, not UI texts).
- Styles in `wwwroot/css/market-chains.css` (tokens only).

## Architecture

Runtime only, read-only: the snapshot the ingest wrote is filtered in memory. No new
store, no network, no change to the ingest or the data contract. Code lives next to the
other market code in `DAOlicious.Web/Shopping`.

## Tests

- Unit: `MarketChainsTests` (order, parsing hostile cookie values, toggle, format, filter,
  choice from elsewhere shows all, brand spellings).
- E2E: `e2e/tests/market-chains.spec.ts` on phone and desktop: tap Coop, list narrows,
  chips stay in view, choice survives a reload, Migros added, "All" resets. `scripts/e2e.sh`
  seeds `e2e/fixtures/markets.json` (three made-up markets, two chains). Map tiles are
  answered locally in the test.

## Risks

- A household member on another device sees all chains until they choose too (by design,
  per device; noted in the hint).

## Acceptance criteria

- With two or more chains nearby, chips appear; tapping one shows only its markets in the
  list and on the map; favourites stay; "All" resets; the choice survives a reload.

## Out of scope

- Using the chain choice on the shopping list trip picker (favourites already drive it).
