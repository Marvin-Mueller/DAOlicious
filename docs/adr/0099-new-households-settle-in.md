# 0099. A new household settles in: areas join one by one, by one list of rules

- Status: accepted
- Date: 2026-12-25

## Context
A new household saw everything at once: four tabs, a question about which areas it wants before it
knows them, and links that ask it to set something up ("Choose markets"). The maintainer asked
(2026-12-25) for a slow start that can be skipped, where parts appear when they are useful and are
already set up.

## Decision
1. **A third state of the areas, no second mechanism.** Besides on and off
   ([ADR 0078](0078-switchable-feature-areas.md)) an area can *wait*. `FeatureAreaChoice.Shows`
   answers for both, so tabs, page parts, news and tours follow without a check of their own.
2. **One list of rules.** `SettlingRule.All` names every part that waits and when it joins. What is
   not in the list is there from the first moment: the core, the shopping list, and whatever
   protects (verdicts, allergies, warnings, the allergy card). Protection never gets a rule.
3. **New is decided once, when the app takes a household into use.** One without any data file, not
   even its people, starts settling in; every other one keeps everything. The state is one record
   in `feature-areas.json`: the first day, and what joins when.
4. **Parts join overnight.** What the cooking makes ready is noted with tomorrow's date, at most
   one part a day; what the days make ready shows from the first request of a day. So it does not
   matter which request notices it (a page, the service worker, a refresh), and nothing appears
   under somebody's eyes. Pages stored on an earlier day are not opened while something is still to
   join (`X-DAO-Day-Choice`). Only what the household uses or switches on itself shows at once. What
   has joined stays.
5. **It can always be skipped.** "Show everything" on the start page and in the settings ends it;
   a switch in the settings brings in one area. Pages of waiting areas open from links as before.

## Consequences
- Any page can write a household file, a few times in a household's life; that write raises no
  change signal, and when it fails the page still shows.
- While something is to join, the first opening of a day waits for the server instead of showing
  yesterday's page.
- The first-setup card no longer asks for areas; the switches stay in the settings.
- When the start cannot be stored, the household sees everything and the app still starts.
- A restored backup with any household file but no `feature-areas.json` belongs to a settled household:
  `deploy/restore-data.sh` moves the file an empty app wrote before to the backups.
- Rejected: a tour or checklist for beginners (work for the person, starts by itself), letting parts join when
  the start page is opened (the service worker opens it too, so they popped into the page), and opening
  everything after a fixed time (costs and "At home" would show up empty).
