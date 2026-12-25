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
3. **New means empty.** A household without any stored data file starts settling in; one that has
   stored something counts as settled and keeps everything. The state is one record in
   `feature-areas.json`: the first day, and what joined when.
4. **Joining is decided when the start page is opened**, before it is rendered: whatever the
   household already uses, and at most one part a day by itself. Never while an open page
   refreshes itself (a short-lived cookie marks that), so nothing appears under somebody's eyes. What has
   joined stays.
5. **It can always be skipped.** "Show everything" on the start page and in the settings ends it;
   a switch in the settings brings in one area. Pages of waiting areas open from links as before.

## Consequences
- Opening the start page can write a household file, at most a few times in a household's life.
- The first-setup card no longer asks for areas; the switches stay in the settings.
- A restored backup without `feature-areas.json` belongs to a settled household:
  `deploy/restore-data.sh` removes the file an empty app wrote before.
- Rejected: a tour or checklist for beginners (work for the person, starts by itself), and opening
  everything after a fixed time (costs and "At home" would show up empty).
