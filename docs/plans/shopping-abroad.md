# Shopping abroad: allowances, export slips, stocking up

> Stage 1 is live with the PR that adds this file. The other stages are open.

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
On the shopping list, under the trip's market: one slim row with a small ring per limit the list comes near
(three quarters of an allowance, half of the export slip's limit), nothing while all are far away. A tap opens
who comes along and a bar per limit; all rules, the links and "stop showing" are folded below. The "⋯" menu opens the
same sheet at any time. No new page.

## Stages
| Stage | What | State |
|---|---|---|
| 1 | Allowances (Switzerland) and distance to the German export slip on the shopping list, who comes along | this PR |
| 2 | Euro and francs kept apart | open |
| 3 | Export slips with deadline: open, stamped, redeemed | open |
| 4 | What to stock up on, how much and when | open |
| 5 | Is the trip worth it, holidays abroad, cold chain | open |

### 1. Allowances and the distance to the slip
- **Country of a market** (`MarketCountry`): chain that exists in one country only, else postcode
  plus coordinates, else unknown. **Home**: Switzerland for a Swiss app language or when at least half
  of the favourite markets with a known country are there.
- **What counts:** open and ticked lines of markets abroad; a line without a market belongs to the current
  one. Meat is meat words or the meat counter without fish and game (the Swiss rule leaves game out). Soup stock is
  not counted; whether ready meals count as "meat preparations" is not stated clearly by customs.
  Lines without a weight are named, never guessed. "Above 10 kg" (a higher duty) is not shown.
- **Who comes along:** the people of a running [shopping together](../features/shopping-together.md)
  are in the shop, so they count. Opening the list at home does not make anyone a traveller. Everyone
  else (children, people without a profile) is one tap in the sheet, remembered for the next trip.
  Without a choice it is the person at the device alone, so a limit is never shown too high. Children and people
  without a profile add no alcohol. Age 13 to 16 cannot be told from adults, the label says "from age 17".
- Whether *quantities* may be pooled is not stated officially (the value limit may not be
  transferred), so the sum is what everyone carries together, not a promise.
- **Slip:** only prices paid at that market count, because another market's may be in another
  currency. With fewer than half of the items priced no distance is shown.

### 2. Currencies
`PaidPrice` gets a currency, from the receipt or the market's country. Sums, comparisons between
markets, "cheaper elsewhere" and the budget then never add euros to francs. The value limit of
CHF 150 can be counted only after this stage.

### 3. Export slips
The app cannot learn from customs what became of a slip.
- **Open:** created by itself from a receipt above the limit at a market abroad.
- **Stamped:** scan the slip with the round button, or one tap.
- **Redeemed:** the refund on the next receipt of that shop, if real receipts turn out to name it
  reliably (to be checked). Otherwise the receipt check asks in one line, only when slips of this
  shop are open: "Redeemed?", all of them preselected, one tap, single ones can be left out. No answer leaves
  them open, and the same receipt never asks twice.
- **Expired:** after the deadline (goods must leave by the end of the third month after the month of
  purchase) an unstamped slip closes by itself.
- **Take along while planning, not in the shop:** in the shop it is too late, the slip lies at
  home. As soon as a market with stamped slips is chosen for a trip or the trip is planned, "Take along"
  stands on top with the slips and what they bring, an ID, and a cool bag when chilled food is
  on the list. Each is ticked off when packed. If the day is known, the opt-in reminder may name it
  before leaving. In the shop only a quiet line at the end says to redeem them at the till.
- **At the till or in cash?** Deducting old slips can pull the amount paid under the limit, and the new
  receipt may then earn no slip. The app says so only when it matters: the purchase is above the limit and
  would not be after the deduction. Then the safe way is cash or a separate payment, where the chain offers it.
  The [ministry's leaflet of 2025-03-12](https://www.steuerschroeder.de/blog/wp-content/uploads/2025/03/2025-03-12-merkblatt-ausfuhrlief-nichtkom-rv.pdf)
  (no. 1.6) takes the invoice amount as the measure and says nothing about offset refunds, so the hint must be
  worded as "may". How each chain pays out is up to the shop; to be checked per chain and stored
  with its source.
- **Recognising a paper slip:** the scan reads the form (official title
  ["Ausfuhr- und Abnehmerbescheinigung"](https://www.zoll.de/SharedDocs/Downloads/DE/FormulareMerkblaetter/Privatpersonen/ausfuhr_abnehmerbescheinigung.pdf?__blob=publicationFile),
  often called "Ausfuhrkassenzettel"), shop, date and amount, and matches them to the saved receipt. It looks for the stamp in the
  photo and asks "Stamped?" only when unsure.
- **Digital slip (dAKZ):** the customs app replaces paper and stamp: the shop scans the customer's card, the
  app recognises the crossing, the proof arrives in the app. Voluntary, from age 18. Such a slip needs no "stamped" step and
  nothing to take along. No way to read that app from outside and no export function was found, nor a number that links a slip
  to its receipt. So the slip comes from the receipt, and "exported" is one tap or a shared screenshot.
- **Suggesting the digital slip:** once, when a trip to a shop that takes part is planned or after the first
  receipt from there, with a link to the customs app. Afterwards it is assumed for that shop; a scanned paper
  slip corrects it. Support belongs to a branch, not a chain (Lidl started with some border branches), so the
  list is data with source and date, and what the household reports counts first. Without a reliable source:
  "ask at the till". Open: press reports disagree whether it is still a pilot or, since
  [November 2026](https://ms-aktuell.de/?p=186374), regular; no page of customs with the branches was found.

### 4. Stocking up
From storage times, what is at home (pantry, freezer), how often something is used and the prices
on both sides: what to buy, how much and when. More meat than the allowance is spread over people or days. When
little is missing for the slip, only durable things the household uses anyway are offered.

### 5. The trip itself
Savings against the usual prices minus travel cost; public holidays of the shop's country before the
trip; chilled food last, then portion and freeze at once (matters most with histamine).

## Sources (checked 2026-12-25)
- Swiss allowances: [BAZG](https://www.bazg.admin.ch/en/duty-free-allowances-foodstuffs-alcohol-and-tobacco),
  value limit: [BAZG](https://www.bazg.admin.ch/de/wertfreigrenze-mehrwertsteuer-einreise-150-franken).
- German export slip: [zoll.de](https://www.zoll.de/DE/Privatpersonen/Reisen/Reisen-nach-Deutschland-aus-einem-nicht-eu-Staat/Zoll-und-Steuern/Tax-free-einkaufen/tax-free-einkaufen_node.html).
  The 50 euro limit ends on 2028-12-31 (tax act 2026, passed by both chambers; promulgation was pending).

## Tests
`BorderCountTests` (country, words, sums, slip, party, store), `BorderPageTests` (row, sheet, hiding).

## Out of scope
Austria, France and Italy as shop countries only lack their refund rule; other home countries lack all rules. Tobacco.
