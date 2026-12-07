# 0021. Cooking mode: own page, step text read at display time, timers in the browser

- Status: accepted
- Date: 2026-12-07

## Context
Marvin asked for a step-by-step guide with timers while cooking. The recipe page shows all
steps in one list in reading size; in the kitchen you need one step at a time, large type,
the ingredients of that step with their substitute, timers for the times named in the step,
and a screen that does not turn off. The phone is often offline in the kitchen (ADR 0017).

## Decision
1. **Own page `/recipe/<id>/kochen`** (`CookingMode.razor`), linked from the method section
   of the recipe page. A page of its own gives a clean back button and a link that works
   offline: `sw.js` keeps it like every `/recipe/*` page, and the recipe page asks the
   service worker to pre-store it (`data-offline-keep`). Only `/recipe/<id>` itself is
   listed on `/offline`. The app's top bar and tab bar step aside (CSS `:has`).
2. **Static first**: without JavaScript the page is a list of all steps in large type,
   back/next are anchors. `js/cooking.js` turns it into one step per screen (buttons, swipe,
   arrow keys; the step sits in the URL hash via `replaceState`, so "back" leaves the
   cooking mode), keeps the screen on with the Screen Wake Lock API while the page is
   visible, and lets you tick off ingredients on the first screen (sessionStorage).
3. **Durations and step ingredients are read from the stored step text at display time**
   (`StepTimers`, `StepIngredients` in `DAOlicious.Web/Recipes`). This is presentation,
   like `IngredientMarks`: deterministic string matching on stored fields, German, English
   and Spanish wording, no knowledge-base lookup, no network, no rating. The verdict and
   the substitutes still come from the flags of the import (ADR 0001). Ranges use the lower
   end; times over 24 hours are not offered as timers. A step that names no ingredient line
   shows none rather than guessing.
4. **Timers live in the browser** (`localStorage`, end time instead of a countdown), so
   they survive a reload and an enhanced navigation, and ring on any page of the app:
   three beeps (Web Audio, prepared on the tap that starts the timer), vibration, and a
   notification through the service worker when the person allowed it (asked on the first
   timer). No server state, no push: a phone that freezes the page in the background rings
   when it comes back, which the kept-on screen makes rare.

## Consequences
- Moving step parsing into the ingest would need a schema change and a re-rating of every
  recipe for a display detail; if the matching needs knowledge (synonyms, "das Gemüse")
  later, that is the place, with a new column.
- Unusual wording ("einige Minuten", "über Nacht") gets no timer; the step text stays
  readable as written.
