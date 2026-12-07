# Plan: markets open now

- Status: implemented
- Date: 2026-12-07
- Origin: automatic (Marvin's wishes #3, stage 1 of `docs/plans/markets-in-store.md`)

## Problem and benefit

Markets show the raw OSM `opening_hours` text ("Mo-Fr 08:00-12:00,13:30-18:30; Sa
08:00-16:00; Su,PH off"). Standing in the kitchen you want to know at a glance whether the
market is open now and until when. Stage 1 of the markets plan; stages 3 and 4 build on it.

## Alternatives considered

- **Parse at runtime in C#**: puts parsing on the runtime path, against the core principle
  (ingest expensive, runtime cheap). Rejected.
- **A full opening_hours library** (Python `humanized_opening_hours`, JS `opening_hours`):
  heavy dependency for a handful of common forms; the uncommon ones fall back to the raw text
  anyway. Rejected.

## Design

- Ingest: new module `ingest/daolicious_ingest/opening_hours.py`. `parse(text)` returns
  `(hours, complete)` with `hours = [{"day": 0-6 (Mon=0), "from": "HH:MM", "to": "HH:MM"}]`.
  Reads `;`-separated rules, weekday ranges/lists (also wrapping like `Fr-Mo`), several
  spans, `off`/`closed`, `24/7`, spans past midnight (`to <= from`). A later rule replaces
  the days it names. `PH`/`SH` are skipped (not modelled); months, dates, comments, open ends
  (`+`), `||` and unreadable times make the result incomplete. `markets.py` stores `hours`
  and `hoursComplete` per market in `markets.json`.
- Runtime: `Market` gets `Hours` and `HoursComplete` (optional, old files keep working).
  `OpeningStatus.Of(hours, complete, localNow)` (pure) builds the spans from yesterday to a
  week ahead, merges touching ones and returns Open until / Closing soon (≤ 30 min) /
  Opens (today, tomorrow, weekday) / Always open / Closed / Unknown.
  Local time comes from `AudienceResolver.LocalNow()` (household zone, default
  Europe/Zurich, the same as the nightly "Today for" reset).
- UI: `MarketRow` shows the status with the clock icon and the raw text as a small second
  line (left out for "always open"). Unknown or incomplete hours: raw text as before.
  Texts in all locales (`Markets.Open.*`), times formatted with the language's culture.
- Favourites store a copy of the market and so keep their hours.

## Architecture

Parsing in the ingest (Python), comparison at runtime (C#, `DAOlicious.Web/Shopping` next
to `MarketStore`, no I/O, no network). No schema change of `recipes.db`; the markets file
is a side file written by the ingest (ADR 0014). No new ADR needed.

## Test strategy

- Python: parser table (common forms, holidays, overrides, wrapping, broken input,
  empty).
- C#: `OpeningStatusTests` (open, closing soon, opens today/tomorrow/Monday, overnight
  from yesterday, 24/7, closed all week, incomplete/unreadable), store reads `hours` and
  old files without, page test renders a status.
- Phone screenshots light and dark of `/einkauf/maerkte`.

## Risks

- OSM data is sometimes wrong; the raw text stays visible below the status.
- Public holidays are not modelled: on a holiday a market may say "open" while it is
  closed. The raw text shows `PH off`.

- Times are compared as local wall-clock times: on the two daylight-saving nights a status
  can be an hour off. Markets found via the map in another time zone use the household's
  zone.
- Text made of holiday rules only (`PH off`) counts as incomplete (raw text); a dropped
  broken entry in `markets.json` makes the hours incomplete too, never "closed".

## Acceptance criteria

- A market with readable hours shows "Offen bis 20:00", "Schließt in 20 Min.",
  "Geschlossen, öffnet morgen 08:00" or similar, in every UI language.
- Unreadable or missing hours show the raw text as before; old `markets.json` files work.

## Out of scope

Public holidays per canton, special opening hours, sorting by "open" (stage 3).
