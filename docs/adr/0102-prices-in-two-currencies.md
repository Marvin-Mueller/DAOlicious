# 0102: Prices in two currencies: kept as paid, added up in the household's own

- Status: accepted
- Date: 2026-12-31
- Feature: [features/shopping-abroad.md](../features/shopping-abroad.md)

## Context

Paid prices had no currency. A household that shops on both sides of a border got sums of euros and
francs, and the suggestion of a cheaper market had to skip every trip across it. A conversion needs a rate,
and the runtime makes no network calls ([ADR 0001](0001-ingest-and-runtime.md)).

## Decision

1. **A price keeps what was paid.** `PaidPrice` has an amount and a currency; nothing converted is
   stored. The currency comes from what was typed, the market's country or the receipt. Uncertain stays empty.
2. **One place converts.** `PriceBook` hands the pages every price in the household's currency with
   the original beside it, so sums, budget and comparisons need no currency logic of their own.
3. **Unknown does not count.** With two currencies, a price whose own nobody knows stays on the line but out of
   sums and comparisons. With one currency nothing changes and none is named.
4. **The rate comes in the background.** `ExchangeRateJob` reads the European Central Bank's daily list
   (free to use with the source named) while the machine is awake: it looks about twice a day and asks
   only while the rate of the day is missing. It stores the franc with its day. A page never waits for it. A list without a plausible rate is ignored, the last
   one stays, and the rate shipped with the customs rules stands in before the first. The request
   carries nothing about any household. It runs in production; `Daolicious:ExchangeRates` turns it on or off.
5. **The own currency is worked out** from the home country and can be changed in the settings,
   where the row shows only for a household with two.

## Alternatives

- **Convert when saving:** the original amount would be lost and an old rate frozen in.
- **Rate in the ingest job queue:** a Python process and a queue place for one number.
- **A paid rate service:** a key and a contract for what the central bank gives away.

## Consequences

Only franc and euro are known. A third currency needs its code in `Currency`, its rate in `ExchangeRates` and a
country in `MarketCountry`. Old purchases are converted with today's rate, good enough for "about".
