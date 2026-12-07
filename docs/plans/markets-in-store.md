# Plan: markets that help while shopping

- Status: planned
- Date: 2026-12-07
- Origin: Marvin's feedback "you can't do much with the markets yet". Continues
  `docs/plans/shopping-list.md` (stages 1 to 4 implemented).

## Problem

Today the markets are a reference: map, favourites, the raw OSM `opening_hours` text, the
chain's own-brand lines for substitutes (stage 4) and a route link. Nothing changes on the
shopping list when you are about to go shopping or stand in the store. Retailers offer no
product, price or stock data (research in `shopping-list.md`, scraping is rejected), so the
value has to come from data we have (OSM) and from what the household knows.

## Stages (by benefit per effort, one auto PR each)

### 1. Open now (`markets-open-now`)

- Ingest (`markets.py`) parses `opening_hours` into weekly intervals
  (`hours: [{ "day": 0-6, "from": "08:00", "to": "20:00" }]`, plus `hoursComplete: false`
  when a rule could not be read). Common forms only: day ranges and lists, several time
  spans, `off`, `24/7`, overnight spans. Public holidays (`PH`) and exceptions are not
  modelled: the raw text stays available.
- Runtime: a pure comparison of the stored intervals with the local time (time zone of the
  household, default Europe/Zurich): "Offen bis 20:00", "Schliesst in 30 Min.",
  "Öffnet morgen 08:00", "Geschlossen". Unreadable hours fall back to the raw text.
- Old `markets.json` without `hours` keeps working (raw text) until "Neu laden".
- Tests: parser table in Python (incl. broken input), C# status for edge cases (overnight,
  closing in less than 30 minutes, Sunday closed, empty).

### 2. Household notes per market (`market-notes`)

- Free-text notes per favourite market ("laktosefreier Rahm: Kühlregal hinten links"),
  shared by the household, stored in `market-notes.json` next to the profiles (listed in
  `DataFiles`, so it is in the backup). Edited on the market row (favourites only), with
  who wrote it and when.
- Shown on the markets page and, for the chosen market, on the shopping list (stage 3).
- No knowledge base, no rating: plain text the household keeps.

### 3. "Where are you shopping?" on the shopping list (`market-trip`)

- The favourites section on `/einkauf` sorts open markets first, then by distance, and
  shows the status from stage 1.
- Tapping a market chooses it for this trip (stored with the shopping list, shared, cleared
  when the list is emptied). The chosen market shows its notes, own-brand lines and the
  route link on top of the list.

### 4. List by department in your walking order (`shopping-aisles`)

- Ingest sets a department per ingredient line (`produce`, `dairy`, `meat-fish`, `bakery`,
  `chilled`, `frozen`, `pantry`, `spices`, `drinks`, `other`) from a hand-kept knowledge
  file in the ingest; substitutes get theirs from `substitutions.json`. Stored with the
  flags (skill `change-schema`), old recipes via a backfill like servings. No lookup at
  runtime; own entries land in `other` unless the person picks one.
- The list groups open items by department in a default order.
- Per chosen market the household can move departments up and down once ("our walking
  order"), stored with the market notes. No fixed order per chain: we have no source for
  it and a guessed order would mislead.
- Needs an ADR (new persisted field, ingest knowledge file).
- Status: department per line and the grouped list built in
  `auto-2026-12-07-shopping-aisles.md` (ADR 0024); the walking order per market in
  `auto-2026-12-07-shopping-aisles-order.md`. Choosing a department for own entries is
  still open.

## Alternatives considered

- **Department order per chain from the retailers**: no source, would be guessed.
- **Live stock or prices**: no API, scraping rejected (`docs/product/rejected.md`).
- **"Open now" parsed at runtime**: would put parsing on the runtime path; the ingest
  parses once, runtime only compares times.

## Out of scope

- Public holidays per canton, special opening hours.
- Prices ("last paid", backlog `shopping-own-prices`), chain choice and radius
  (backlog `markets-chain-choice`).
