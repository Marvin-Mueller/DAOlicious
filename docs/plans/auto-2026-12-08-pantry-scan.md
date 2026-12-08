# Scan into the pantry (wish 20c)

- Status: built, automatic (developer agent)
- Date: 2026-12-08
- Origin: Marvin's wish 20c ([big-directions.md](big-directions.md#20-pantry)); design in
  [ADR 0040](../adr/0040-pantry-as-the-shopping-lists-third-state.md), item 3 ("a scanned
  product that matches no open line can go straight in"). Stacked on the pantry store (20b,
  #282); uses the scanner of 13c (#240).

## Problem and benefit

"Zu Hause" fills from ticked list lines and by typing. Things bought without a list line
(an offer, a refill) have to be typed in again, although the person just scanned them in
"Produkt prüfen" and the app knows name and package size.

## Alternatives considered

- **Scan button on "Zu Hause" with its own sheet:** a second scan flow next to the list's;
  rejected (one scanner, ADR 0032). The answer is reachable from the list one tap away.
- **Put the name from the form into the pantry:** simpler, but trusts posted text. The
  endpoint posts only the barcode and reads name and size from the stored product.
- **Guess amounts from multipacks ("6 x 0.5 l") or ranges:** rejected, "unknown" is honest
  and the item sheet sets the amount in two taps.

## Fit

1. **Flow and navigation:** no new place. The scan answer's action row (next to "Auf die
   Liste") gets "Zu Hause einräumen"; the sheet stays open on the same answer and confirms
   with a status line and a link to "Zu Hause". Nothing else moves.
2. **Concepts:** no new store or item model: the row is a normal `PantryItem` with
   `Source = "scan"` (named in ADR 0040), keyed and merged like a trip row (same key adds
   the amount, keeps the opened date). The department comes from the list's own guess
   (`OwnEntryDepartment`), like a typed entry.
3. **Design system:** existing `.btn--secondary` with the `home` icon of 20b, a calm status
   line in `--color-ok`; one small CSS file `css/pantry-scan.css`.
4. **Code architecture:** pure rule `Pantry.PutAwayProduct` + `Pantry.ParseQuantity` in
   `DAOlicious.Data` next to the other pantry rules; `PantryStore.PutAwayProduct`; endpoint
   `POST /einkauf/zuhause/scan` in `PantryEndpoints`. Runtime: one stored-product read and
   one file write, no network (the lookup already happened in the scan step).

## Design

- `Pantry.ParseQuantity("500 g")` → 500 g; "1,5 l", "0.75L", "6 Stück", "4" work;
  multipacks, ranges, "ca." and zero are unknown.
- Endpoint: barcode normalised (`Gtin`), product must be stored, named and not "not found";
  otherwise nothing changes. Redirect `/einkauf?scan=<code>&eingeraeumt=1`.
- `ProductScanAnswer`: button only when the product has a name (same rule as "Auf die
  Liste"); the confirmation reads `eingeraeumt` from the address, so a reload keeps it.
- Tapping again puts another pack away (amounts add up), which is what a second pack is.

## Test strategy

- `PantryScanTests` (Data): new row with size, second pack adds and keeps opened date and
  name, empty name, quantity parsing (good and refused forms).
- `PantryScanEndpointTests` (Web): stored product goes home with confirmation address,
  unreadable label still goes in without amount, unknown/unnamed/not-found change nothing,
  wrong number goes back to the scanner.
- E2E `pantry-scan.spec.ts` (phone): open the answer by address, tap, status in the open
  sheet, link to "Zu Hause", row with amount, used up again.

## Risks

- 13e (#254, scan to tick off) sits in the same answer: its "Auf deiner Liste" block comes
  first, the confirmation and "Zu Hause einräumen" after it. "Zu Hause einräumen" is only
  offered when no open line matches and none was just ticked: a ticked line goes home with
  the trip's "Einräumen", so both would put the product away twice.

## Acceptance criteria

- A scanned product goes into "Zu Hause" with one tap from its answer, with package size
  when readable, under the scan source.
- The sheet stays open and says so, with a way to "Zu Hause".

## Out of scope

- Scanning from the "Zu Hause" page itself; offline queueing (20b part 2).
