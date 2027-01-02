# Shopping abroad: allowances, export slips, stocking up

> All stages are built.

## Problem
Households near a border often shop on the other side. What they may bring home free of duty, from which
receipt on the foreign VAT comes back and what is worth stocking up on is in their heads or
nowhere. The app knows the list, the people, the markets and the prices, so it can count along.

## Principles
- **The app notices by itself.** A market abroad on the trip is enough. There is no setting and no mode; a
  household that never shops abroad sees nothing.
- **Rules are data** (`Shopping/Abroad/border-rules.json`): value, official page and the day it was
  checked. Another home country or shop country is another entry. A rule with a known end has an
  `until` date and vanishes then. Unknown country: say nothing rather than something wrong.
- **Stay within the limits or declare.** No tricks, no legal promise: the sheet shows the date and the official links.
- **Never buy to reach a limit.** Nothing is suggested that would be thrown away or that someone
  who eats along does not tolerate.
- Runtime only counts what is stored: no network, no scraping of shops (`docs/product/rejected.md`).

## Fit in the flow
On the shopping list, under the trip's market: the price on a slim scale with two marks (the export slip's limit and the
value limit of everyone along), as soon as one price paid there is known, and a small ring per allowance the list
comes near (three quarters). A tap opens who comes along and a bar per allowance; all rules, the links and "stop showing" are folded below. The "⋯" menu opens the
same sheet at any time. No new page.

- **Concepts:** the markets, the trip and the paid prices are the existing ones. A line keeps the market it was ticked
  at (`ShoppingEntry.BoughtAt`), because the trip may have moved on. Who comes along is a choice of its own next to
  "Today for": whoever eats does not always travel.
- **Design system:** the people picker and guest stepper of "Today for", `ShareRow` for the allowances. New and in the
  catalogue: `BorderScale` (a bar with two limits) and `FillRing` (a limit in one symbol).
- **Architecture:** `Shopping/Abroad` in the web project, rules as data, the count is a pure function; one new
  household file through the usual stores. Pages never use the network; the daily exchange rate comes in the
  background, which is why stage 2 has its own decision ([ADR 0102](../adr/0102-prices-in-two-currencies.md)).

## Stages
| Stage | What | State |
|---|---|---|
| 1 | Allowances (Switzerland) and the price against the two limits on money on the shopping list, who comes along | built |
| 2 | Currencies with a daily rate | built |
| 2a | Where to buy what by the real final price (2-3) | built |
| 2c | The same by kind of food (2-4) | built |
| 2b | Several purchases in a day: one total, each receipt above the slip's limit | built |
| 3a | Export slips by themselves from a receipt, with deadline: open, stamped, redeemed; what to take along; the question at the next receipt | built |
| 3b | Reading the stamped slip with the round button, the digital slip | built |
| 3c | The reminder before leaving, on the start page and as a daily reminder | built |
| 4 | What to stock up on, how much and when | built |
| 5 | Is the trip worth it, holidays abroad, cold chain | built |

### 1. Allowances and the distance to the slip
- **Country of a market** (`MarketCountry`): postcode and place first, a chain that exists in one country only is
  the fallback, else unknown (nothing is shown). **Home**: Switzerland for a Swiss app language or when at least half
  of the favourite markets with a known country are there.
- **What counts:** open lines at a market abroad, a line without a market belongs to the current one, and ticked
  lines at the market where they were ticked, as long as that was today: the allowances are per day, so an
  earlier trip of the same day still counts and one of another day is left out. Ticked lines that went home by themselves
  ([pantry.md](../features/pantry.md), point 3) count the same way while a trip runs. Meat is meat words or the meat counter without fish and game (the Swiss rule leaves game out). Soup stock is
  not counted; whether ready meals count as "meat preparations" is not stated clearly by customs.
  Lines without a weight, or with a number the reading cannot place, are named, never guessed. "Above 10 kg" (a higher duty) is not shown.
- **Who comes along:** the people of a running [shopping together](../features/shopping-together.md)
  are in the shop, so they count. Opening the list at home does not make anyone a traveller. Everyone
  else (children, people without a profile) is one tap in the sheet, remembered for the next trip.
  Without a choice it is the household. The people are picked like in "Today for", but the choice is kept apart:
  who eats does not have to travel. Children and people
  without a profile add no alcohol. Age 13 to 16 cannot be told from adults, the label says "from age 17".
- Whether *quantities* may be pooled is not stated officially (the value limit may not be
  transferred), so the sum is what everyone carries together, not a promise.
- **Price:** the sum of all markets abroad, from prices paid at that very market, in its currency. "≥" instead of "≈" says that items without a price are missing; the sheet names them.
- **Pictures first:** the row holds only the sum, the scale and symbols (meat, butter, oil, slip, people); a reached slip
  changes its symbol, so colour is never the only sign. The value limit shows as many people as come along, up to five
  figures, then the number and one. Words stand in the sheet and for screen readers, except the warning above
  the value limit ("declare it"), which the row says itself.
- **Motion:** when someone joins or leaves, bar, marks and rings glide and the numbers roll; the warning never waits.
- **Three zones**, each with a symbol and a colour that is no verdict colour: below the slip's limit; above it (more than
  50 euros on one receipt, exactly 50 is not enough); above the value limit. That one is CHF 150 a day per
  person along, children too, after deducting the foreign VAT the receipt shows; above it Swiss VAT is due on
  the whole value. The app compares with a dated ECB rate and the reduced German rate of 7 %: goods at 19 %
  are worth less net, so it warns early rather than late. A single item above CHF 150 is always taxed, that is not shown.
  The rate is the daily one (stage 2); the one in the rules file stands in until the first was read.
- With several markets abroad the value counts together and the slip's mark goes, because each receipt stands alone: every shop has a ring of its own (2b).

### 2. Currencies and the real final price
**2-1 and 2-2 are built** (decision and reasons: [ADR 0102](../adr/0102-prices-in-two-currencies.md)).
- `PaidPrice.Currency` comes from what was typed ("2,40 €"), else the market's country, else a receipt that names one
  currency only. Older prices get theirs from their market while reading; the stored file is not rewritten.
- `PriceBook` gives every page the prices in the household's currency; `ShoppingPriceStore` keeps what was paid.
- Shown: what was paid, and "≈" with the own currency on the line; a market's part in the money paid there; sums, week and recipe in
  the own currency. A household with one currency sees no currency and no setting.
- The own currency follows the home country; "Currency" in the settings changes it. A weekly budget keeps the currency it was
  set in and is converted for the comparison.
- The suggestion of a cheaper market compares across the border (2-3).

**2-3 Where to buy what is built** (`FinalPrices`, pure; tests: `FinalPricesTests`).
- Prices compare as paid, for different packs per kilogram, litre or piece.
- A shop abroad: without its VAT only while the known prices on the list already bring its receipt above the slip's limit
  (7 %, the least that comes back); above the value limit the Swiss 2.6 % on the net value are added, also where no
  refund is known for the country.
- No duty is calculated: where an allowance has no room left for a line, it gets neither arrow nor suggestion. No suggestion
  takes so much out of a shop that its receipt drops below the slip's limit, and neither arrow nor suggestion takes the
  trip over the value limit, which would make the home VAT due on everything (known prices only). Suggestions of every kind (usual market,
  product, price) count together (`BorderRoom`).
- Said only from 5 % and 0.20 on and with prices of the last half year. A usual market or product stays.
- Shown as an arrow with the percentage at the other market's price on the line, and in the suggestions of a round with
  several markets; a receipt beside it means the slip is counted in, a globe the VAT at home. Where the final price is not
  the number beside the arrow, it is named. The sheet explains the arrow and both symbols under "All allowances".
- A line planned for another stop shows that market's price first, and stands under that market's heading.

**2-4 By kind of food is built** (`KindPrices`, pure; tests: `KindPricesTests`): "vegetables are mostly cheaper at ...".
- The kind is the department of the list. Two shops compare by what the household paid at both for the same items, as final
  prices of the last half year: at least three items, two of three cheaper by 5 % or more; the number is the median.
- It stands beside the department's heading as the arrow with the shop's name; a tap shows a bar per item, the dearer ones too.
- Only while an open line below has no comparison of its own, no usual shop and, from abroad, still fits the allowance: where
  a line has both prices, its own arrow is the better answer. Compared with the shop the lines are bought at; without one, the
  shop that no other undercuts, with its smallest lead.
- Also for shops on one side of the border only.

No shop prices from the internet (`docs/product/rejected.md`).

### 2b. Several purchases in a day
Built: `BorderCount.Shops`, `MarketSuggestions` (reason `Slip`); tests in `BorderCountTests`, `FinalPricesTests`.
- **One total for the day** over all shops. A receipt saved that day counts with its real amount and replaces the estimate
  for what was ticked off at its shop before; open lines and what is ticked later count with estimates. It starts again the next day. Quantities still come from the
  lines, a receipt does not say them reliably.
- Every receipt from abroad is kept in `export-slips.json`, also one without a slip (`Earns` is false): undoing
  the receipt takes it along, and it is dropped with the next receipt two days later. The same receipt read again (shop, day, printed time)
  replaces its amount; without a printed time only the same amount is recognised. A stamped slip
  keeps its amount. A covered line unticked and ticked again counts a second time until the next receipt: too high rather than too low.
- **Each shop its own way to the slip:** as soon as there is more than one receipt, a ring per shop beside the price, and
  a bar with its name in the sheet. What is still open at a shop with a receipt is a new receipt once it has a known price; a
  paid one below the limit only shows its amount.
- **One suggestion:** when a later stop of the round is at most 15 euros short, the fewest open lines (up to three) that lift it
  over the limit, as one suggestion with one tap among the others of the round. Only what was bought there before, is not
  cheaper at the current stop and is nobody's usual buy elsewhere; never when the current stop would lose its own slip, an
  allowance or the value limit speaks against it, and never only a part that would not be enough.
- When both limits cannot be met, both are shown; what is cheaper then is not calculated.

### 3. Export slips
The app cannot learn from customs what became of a slip.
- **Open:** created by itself when a receipt above the limit from a market abroad is saved. What counts is the
  printed total, without one the sum of the lines. The page after saving shows the slip with "Stamped" and
  "No slip". Undoing the receipt in the history takes the slip along.
- **Stamped:** one tap, a second tap takes it back, or the scan of the slip (below).
- **Redeemed:** one tap, or the receipt check asks in one switch, only when older slips of this
  shop are open: all of them are meant, single ones can be left out. No answer leaves
  them open. Reading the refund off the receipt itself waits for real receipts that name it reliably.
- **Expired:** after the deadline (goods must leave by the end of the third month after the month of
  purchase, `months` in the rules) an unstamped slip is no longer shown. A stamped one stays: customs names no
  deadline for redeeming it.
- **Take along while planning, not in the shop:** in the shop it is too late, the slip lies at
  home. As soon as a market with stamped slips is on the trip, "Take along" shows
  the slips, an ID, and a cool bag when chilled food is on the list, each a chip to tick. Once everything is packed or
  the first line is ticked, only how to redeem is left.
- **Before leaving (3c, `Departure`):** the day is the household's usual one at the shops with paper slips to redeem
  (`ShoppingDay` over the ticks at those shops only), or today once a trip there is started; a trip started elsewhere
  today wins over the habit. From the day before, the start page shows the same chips until everything is packed or
  the first line is ticked off at one of these shops or without a chosen market (bread from the baker at home ends nothing). The daily reminder has a kind for it, offered once the household has had a slip: in
  the morning for the same day, later for the next. It names only what is not packed yet. What was packed since the
  start of the day before counts, whenever the shop is chosen, so also for a second trip the same afternoon; older ticks
  were for another trip. A trip chosen the evening before is the trip of the day until somebody has shopped on it. A form
  the server gives no slip for comes back with the reason and with the shop and day that were chosen.
- **On the list:** one line with a symbol per slip and what they bring back (the reduced VAT in the total, an estimate,
  since some goods carry the higher rate and shops may keep a fee): the slips of the trip's shops, else those that
  still need their stamp. Stamped slips for a trip that is not planned wait in the "⋯" menu.
- **At the till or in cash?** Deducting old slips can pull the amount paid under the limit, and the new
  receipt may then earn no slip. The app says so only when it matters: the purchase is above the limit and
  would not be after the deduction. Then the safe way is cash or a separate payment, where the chain offers it.
  The [ministry's leaflet of 2025-03-12](https://www.steuerschroeder.de/blog/wp-content/uploads/2025/03/2025-03-12-merkblatt-ausfuhrlief-nichtkom-rv.pdf)
  (no. 1.6) takes the invoice amount as the measure and says nothing about offset refunds, so the hint must be
  worded as "may". How each chain pays out is up to the shop; to be checked per chain and stored
  with its source.
- **Scanning a paper slip** (official title
  ["Ausfuhr- und Abnehmerbescheinigung"](https://www.zoll.de/SharedDocs/Downloads/DE/FormulareMerkblaetter/Privatpersonen/ausfuhr_abnehmerbescheinigung.pdf?__blob=publicationFile),
  often "Ausfuhrkassenzettel"): to the scan it is a receipt. The reader writes shop, day and amount, never the buyer's
  data, and says whether the customs field is stamped, empty or hard to tell (`receipt_extract.py`).
  `PaperSlip` looks for the household's slip with that amount that nothing printed speaks against.
  - One slip and a clear stamp: marked at once, with the usual message and its undo in the history.
  - No clear stamp, or only the shop and the day fit: the page shows the slip with its steps, one tap is left.
  - Not known yet: shop, day and amount are saved with one tap and make the slip, stamped if the paper is. A form
    that lists the items goes through the ordinary receipt check.
- **Digital slip (dAKZ):** the customs app replaces paper and stamp: the shop scans the customer's card, the goods are
  announced in the app, and it [records the crossing by itself](https://www.zoll.de/DE/Fachthemen/Steuern/Umsatzsteuererstattung/umsatzsteuererstattung.html).
  In regular operation since [November 2026](https://www.zoll.de/SharedDocs/Fachmeldungen/Aktuelle-Einzelmeldungen/2026/vst_digitaler_ausfuhrkassenzettel_ueberfuehrung_in_regelbetrieb.html).
  The chip "Digital" says a slip is one. On the day of the purchase the list names the app, from the next
  day on the slip waits to be redeemed: nothing to stamp, to confirm or to take along. The next slip of that shop
  is digital too, until its newest one is on paper. The app cannot be read from outside.
- **Suggesting the digital slip:** a link to the app of customs, in the border sheet of a trip to a chain that takes part
  and on its open slips, until the household has had a digital one there. Branches take part, not chains, so the words
  say "at some branches". The chains are data with source and date (`digital` in the rules). Customs has no page
  with the branches that could be read; the source quotes its list of 2026-12-27.

### 4. Stocking up (built)
- **What:** only what the household buys regularly anyway (`BuyingHabits`, [restock.md](../features/restock.md) point 7),
  that keeps long enough (`stock-foods.json`, months with source and date) and is cheaper at a shop abroad on the
  trip than at every shop at home whose price is still known (`FinalPrices.AgainstHome`). Fish and cured meat are left out on
  purpose (a cut counts only with its animal in the name): they keep only briefly in the freezer, and every day before it counts for histamine.
- **How much** (`StockUp`, pure): what the household uses up within 60 days, or within half the time the food keeps if that
  is shorter, minus what is at home (the counted amount there, else what earlier purchases still last for). At most six packs, at least two, and nothing more while a stock lasts longer than one usual gap. The allowances
  and the value limit of everyone along hold for all rows together (`BorderRoom`), so meat stays within them and more people bring more.
  Without a known pack size on both sides nothing is suggested, nor is meat counted in pieces, and a line with an amount stays as it is.
- **Where:** a folded block `ShopStockUp` below the trip, at most three rows: amount, how much lower the price is, how long it lasts, and a
  snowflake when it must be frozen right away. One tap puts a row on the list. It is never suggested because of the 50 euros.
- **Afterwards:** the line carries its packs (`StockBatch`), the purchase keeps them (`Purchase.Packs`), so
  the item comes back only when the stock is used up and the rhythm stays as it was.
- Open: spreading more meat over several days, packs with two units, cans (not in the list yet).

### 5. The trip itself
- **Is it worth it?** (`TripGain`, pure): what the goods of the list cost less than the household's cheapest price at home,
  per kilogram, litre or piece and after the VAT that comes back, minus duty and home VAT (on everything the list knows
  a price of), minus the car. It needs a price on both sides, from the last half year, for at least two and for half of the
  items; else nothing is shown. The result stands behind the sum on the row, the sheet has a bar each on one scale.
- **The way** is never asked for: from the middle (median) of the shops at home to the farthest shop abroad and back, times 1.3
  for roads. The rate is data (`car` in the rules): the variable part of the TCS sample car, because the car is there
  anyway. "By car" in the sheet is one tap and remembered (`BorderTrip.NoCar`); without a place on the map there is no way.
- **Holidays:** the row names the next day within six on which a shop of the trip is closed although it is usually open.
  Only a holiday that surely holds at the shop counts. `PublicHolidays` knows the regional days of Baden-Württemberg and Bavaria by the postcode, since most people who cross
  the Swiss border shop there. The reminder to take slips along does not count such a day as a shopping day.
- **Cold chain:** the list ends with chilled and frozen food anyway, unless the household's own way through the shop says
  otherwise, and the cool bag is part of what to take along. When fresh meat or fish from abroad has gone home, the
  shopping page names it and says to freeze it at once; cured, cooked, tinned and frozen goods do not count, and in doubt it is named (`fresh` in `stock-foods.json`).

## Sources (checked 2026-12-25)
- Swiss allowances: [BAZG](https://www.bazg.admin.ch/en/duty-free-allowances-foodstuffs-alcohol-and-tobacco),
  value limit: [BAZG](https://www.bazg.admin.ch/de/wertfreigrenze-mehrwertsteuer-einreise-150-franken).
- German export slip: [zoll.de](https://www.zoll.de/DE/Privatpersonen/Reisen/Reisen-nach-Deutschland-aus-einem-nicht-eu-Staat/Zoll-und-Steuern/Tax-free-einkaufen/tax-free-einkaufen_node.html).
  The 50 euro limit ends on 2028-12-31 (tax act 2026, passed by both chambers; promulgation was pending).
- Car: [TCS, 2026](https://www.tcs.ch/assets/docs/presse/2026/250106-medienmitteilung-kilometerkosten.pdf), 74 centimes a
  kilometre, 4,135 of 11,112 francs a year variable: 28 centimes (checked 2027-01-02).
- Regional holidays: [Baden-Württemberg](https://im.baden-wuerttemberg.de/de/service/feiertage),
  [Bavaria](https://www.gesetze-bayern.de/Content/Document/BayFTG-1?view=Print) (checked 2027-01-02).

## Tests
`TripGainTests` (stage 5), `PublicHolidaysTests` (regions). `CurrencyTests` (currencies, rate, job, sums). `BorderCountTests` (country, words, sums, slip, party, store), `BorderPageTests` (row, sheet, hiding).

## Out of scope
Austria, France and Italy as shop countries only lack their refund rule; other home countries lack all rules. Tobacco.
