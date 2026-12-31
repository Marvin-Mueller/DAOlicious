# Market and product are learned from the shopping

## What it does
Nobody has to say where they shop or which product they buy:
- **The usual market comes first** among the household's markets, on the list and on the receipt check.
- **Own brands tell the shop:** two scanned products of one chain set the trip's market.
- **The product bought twice in a row becomes "our product"** of that item at that market.

## Rules
- **A choice by hand always wins.** A market chosen for the trip is never replaced, and a product set
  by hand, or confirmed on the receipt check, is never overwritten. A product somebody
  removes does not come back by itself at that market, whoever had set it; removed without a
  market, it stays away at every one, and removed at one market, it is not learned from purchases
  without a market either. "Always buy our product
  there" moves it, which is no removal: the old market may teach one again, but the moved one wins.
- **Order of what counts for the market:** receipt, chosen or located market
  ([in-store.md](in-store.md)), own brands, habit.
- **Usual** means at least three days with ticks at a market (`MarketTrip.UsualTrips`), read from the
  ticks of past trips, by tap or by scan ([learned-walk.md](learned-walk.md)). Most trips first; open markets still
  come before closed ones. A receipt that names no chain takes the usual market when the trip has none;
  it is shown on the check and can be changed there.
- **Own brands** (`OwnBrands`): at least two different products checked within an hour, all of one
  chain, when a line is ticked by a scan. One product is only a hint, and two chains side by side
  settle nothing. With several markets of the chain, the usual one is taken, or none. A market
  ended by hand does not return within three hours of the ending (only the market that was the current one at the end), and a list split between people is left alone.
  The line that settles the market counts as bought there; lines ticked before it stay without a market,
  so the customs count ([shopping-abroad.md](../plans/shopping-abroad.md)) leaves them out.
- **Bought twice in a row** (`BoughtProductStore`): the same barcode, or the same printed name, on two different
  days at the same market. Counted are lines ticked by a scan and receipt lines saved with a price.
  A scan goes before the shortened name on a receipt.
- **Learned stays learned:** ticking the same product again, or saving the item unchanged, does not
  turn it into a choice by hand. "Keep as our product" does, on a scan and on the receipt check; both
  offer it, not ticked ahead, while the product is only learned.
- **Usual market of an item:** the market of its product ([multi-market-trip.md](multi-market-trip.md)
  point 2). Learned at several markets, an item has no usual one.
- A product never changes a verdict. Nothing is asked from the retailers.

## Own-brand list
Checked 2026-12-25 against published sources, not in the shops:

| Chain | Brands | Source |
|---|---|---|
| Migros | M-Budget, M-Classic, Anna's Best, Farmer, Blévita, aha!, V-Love, Oh! | report.migros.ch (2016), corporate.migros.ch |
| Coop | Prix Garantie, Naturaplan, Betty Bossi, Jamadu, Karma, Qualité & Prix | Wikipedia "Coop (Schweiz)", lebensmittelpraxis.de |
| Denner | Primess | Wikipedia "Denner" |
| Aldi | Retour aux sources, Saveurs Suisses, Maître Boulanger | ALDI SUISSE sustainability report 2024 |
| Lidl | Milbona, Fromani, Maestade, Bonvalle, Qualité Suisse | organisator.ch, esmmagazine.com |
| Volg | Feins vom Dorf | frc.ch, regional labels (2017) |
| Spar | Natur Pur | esmmagazine.com |
| Landi | Natürlich vom Hof | frc.ch, regional labels (2017) |

A brand that begins with the name of Migros, Coop, Denner, Volg or Spar counts too. The list is only for the
brand field of a product: "Karma" or "Farmer" are ordinary words elsewhere. Left out are labels that several
chains use (IP-Suisse, Bio Suisse), names that are too common ("Good Choice") and brands whose other
sellers are not settled (Alnatura, Frey).
