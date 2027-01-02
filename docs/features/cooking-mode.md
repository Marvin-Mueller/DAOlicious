# Cooking mode: own page, step text read at display time, timers in the browser

> How the feature works and why. Formerly ADR 0021 (2026-12-07); kept as a feature description since the feature is live.

## Context
The maintainer asked for a step-by-step guide with timers while cooking. The recipe page shows all
steps in one list in reading size; in the kitchen you need one step at a time, large type,
the ingredients of that step with their substitute, timers for the times named in the step,
and a screen that does not turn off. The phone is often offline in the kitchen (ADR 0017).

## How it works
1. **Own page `/recipe/<id>/cook`** (`CookingMode.razor` around the shared `CookingContent.razor`), linked from the method section
   of the recipe page. A page of its own gives a clean back button and a link that works
   offline: `sw.js` keeps it like every `/recipe/*` page once it was opened. It is not
   pre-stored for every recipe read (that would take half of the 80 page slots); offline
   without a copy, `sw.js` shows the stored recipe instead. Only `/recipe/<id>` itself is
   listed on `/offline`. The app's top bar and tab bar step aside (CSS `:has`). The first
   screen shows the verdict for the chosen people; when the flags cannot all be tied to
   their lines (`IngredientMarks`), it lists the flags with their substitute, so no
   substitute gets lost while cooking. The info button next to a substitute line opens the
   recipe page's substitute sheet ([substitutes.md](substitutes.md)). Lines the adapted
   recipe page leaves out (no substitute, not load-bearing:
   `LeftOutLines.IndexesOf`) are not laid out or ticked off here either and are
   named under the list in the recipe's own words ("Weggelassen: Knoblauchzehe",
   `LeftOutLines.WordsAt`, without the preparation behind the food), also when a written version is shown; as written (`?version=original`) they stay.
   A portion taken out for somebody ([split-portion.md](split-portion.md)) is said at the top of
   the step that adds the line; the line shows the others' amount and what the portion gets.
   **Amounts stand in a column of their own** (`AmountLine`, here and on the recipe page): `IngredientAmount.Split`
   cuts the line as it is shown, already scaled and adapted, so scaling stays the one source. A line that starts with no
   number, or with an amount longer than 9 characters, stays whole.
2. **Static first**: without JavaScript the page is a list of all steps in large type,
   back/next are anchors. `js/cooking.js` turns it into one step per screen (buttons, swipe or a sideways trackpad gesture,
   arrow keys; the step sits in the URL hash via `replaceState`, so "back" leaves the
   cooking mode), keeps the screen on with the Screen Wake Lock API while the page is
   visible, and lets you tick off ingredients on the first screen (sessionStorage).
3. **Durations and step ingredients are read from the stored step text at display time**
   (`StepTimers` and `StepIngredients` in `DAOlicious.UI/Recipes`). This is presentation,
   like `IngredientMarks`: deterministic string matching on stored fields, German, English
   and Spanish wording, no knowledge-base lookup, no network, no rating. The verdict and
   the substitutes still come from the flags of the import (ADR 0001). Fractions and mixed
   numbers count as one amount ("1/4 Stunde", "1 1/2 hours"); ranges use the lower end, also
   in words ("zwei bis drei Stunden"); times over 24 hours are not offered as timers. A step
   word that names a line exactly does not also count as the start of another line's name
   ("Tomatenmark" is not "Tomaten"). A name the recipe lists twice ("150 g Zucker" for the
   dough, "450 g Zucker" for the filling) goes to one step each in list order: the first step
   that names it gets the first line, the next the second, later ones the last; a single
   step that names it keeps both. A step that names no ingredient line shows none rather
   than guessing.
   **Amounts in the sentence** (`StepAmounts`): the app puts a line's amount, scaled and with its
   substitute, at the ingredient's word ("**200 g Kartoffeln** schälen", "den **Rahm (50 ml)**"
   where an article or adjective stands before it, or a bare count and the word differ in number: "Zwiebel (2)"). The stored text is not rewritten. Only where the
   whole line surely goes in there. The words that lead up to the food must be known, plain ones (article, adjective, preposition, "dann",
   a vessel; `StepShare`), so an unknown word before it means no amount. Not either with "die Hälfte", "etwas", "der Grossteil", "bis auf 2 EL",
   a rest in a later step unless that one surely is of something else ("restliche Zutaten", "restlicher Zucker"),
   "bei Bedarf", "wenn ..." or "ist der Teig zu fest, ..." in the same sentence, a number of the step's own before or behind the word, a food on two lines,
   a wider name than the recipe's own ("Käse" for Gouda), a food another step may take unnamed ("alle Zutaten"), what only
   greases, dusts, coats or is sprinkled (a spoonful or a handful stays),
   or a food named in several steps, unless the first one only cuts it. Named again is also a shorter name ("Öl" for the
   Olivenöl), its kind ("Käse" for the Gouda, "Kräuter" for the parsley, "Fett" for the butter), "Schichten wiederholen" or "noch zwei
   Schichten", and fat in which one piece is fried after another. A wrong amount is worse than none.
   **The list below** ("Dafür brauchst du") shows what no sentence has said, every line with a warning or a
   portion taken out, and from four ingredients on all of them, to tick off.
   **The picture** (`StepScenes`, `StepPicture`): board, bowl, pan, pot, oven with its temperature, dish, fridge or plate,
   picked from the step's words as shown (without what is left out), with up to three of the step's ingredients in it (the ids stamped at
   import, drawn in colour in `img/foods.svg`). Own drawings, so no cost per recipe and nothing at
   runtime. A step that says nothing certain has no picture; one that goes on cooking
   without naming its pan or pot keeps the one before (`StepHeat`): once a step named it, frying stays in that pot unless a liquid is in
   it, and simmering stays in that pan unless the food has water of its own ("Nudeln in Salzwasser kochen"). A vessel only guessed from a verb gives way to the next verb. A named pan or dish wins over the verb and over what is carried along. German
   "backen" without a vessel is a pan for pancakes, in hot fat or when it goes on in the heated pan ("darin", "auf beiden Seiten"), the oven
   with a tin, a temperature or a long time, and has no picture when it may be either, nor has a waffle iron. The oven
   shows a temperature only when exactly one can be meant. Decorative for screen readers, which keep "Schritt 2 von 4".
   The first screen shows the ingredients as tiles with the same drawings.
   **Oven temperatures** whose mode the recipe names are chips like the times: a tap offers fan or top and bottom
   heat as two oven pictures, the household keeps the answer, and the step, its picture and the recipe page show that
   temperature from then on (`StepOven`, [plans/kitchen-fit.md](../plans/kitchen-fit.md)).
4. **Timers live in the browser** (`localStorage`, end time instead of a countdown), so
   they survive a reload and an enhanced navigation, and ring on any page of the web app:
   a chime of three rising notes (Web Audio, woken on every tap on the cooking page, so a timer that survived
   a reload rings too), vibration, and a notification through the service worker when the
   person allowed it (asked on the first timer); tapping it returns to the step. Only the
   finished timer is announced to screen readers, not the countdown. The server only keeps a copy to move them to
   another device ([cooking-on-another-device.md](cooking-on-another-device.md)). No push: a phone that freezes the page in the background rings
   when it comes back, which the kept-on screen makes rare.
5. **Large timer (2026-12-07).** The maintainer found the small ring in the tray "not that exciting".
   A timer opens full screen when it starts, when it finishes and when its row is tapped
   (`<dialog>`, js/timer-hero.js reading the same timers through `window.daoCook`): big
   digits, +1 min, other timers as small rings. Only display; ringing stays in cooking.js.
   Since 49f stage 2 (2026-12-10) a time named in the step opens it **set, not running**:
   dragging around the ring changes it in whole minutes, relative to where the finger went
   down, so a mere touch changes nothing (one turn is an hour, 1 to 240 minutes; the ring is a `role="slider"`, arrow keys, Page Up/Down ±5),
   and "endet um 12:28" shows the end time while setting and while running. "Timer starten"
   starts it; closing drops it. A changed time renames it ("Schritt 3: 12 Min."). The clock
   button in the bar opens it at 5 minutes for a timer the step does not name ("Timer: 5 Min.").
   Voice ("Timer starten") still starts the step's time right away. The markup lives in
   `CookTimerHero.razor`.
   **On its own step** a running timer stands in the step (`.step-timer`, `renderStep` in timer-hero.js): the digits
   large above the words, +1 min beside them, and in an oven scene the window's rim empties like the ring. A tap on
   the digits opens the large view, where it is cancelled. Its tray row is hidden there and back on every other
   step; a finished timer always shows in the tray.
6. **Lock screen through the Clock app (2026-12-07).** A web app cannot show a running timer
   on the lock screen (iOS Live Activities and Android's ongoing chronometer notification
   need native code, ADR 0018). On an iPhone a one-time Shortcut named „DAOlicious Timer“
   (action "Start Timer", duration = shortcut input in seconds) takes over: with the switch
   on `/guide/timer` turned on (per device, `localStorage`), a tapped time opens
   `shortcuts://run-shortcut?name=DAOlicious%20Timer&input=text&text=<seconds>`, the Clock
   app runs and rings the timer on the lock screen, and the page keeps showing it without
   ringing twice. iOS always shows the Shortcuts app while it runs; in Safari the call uses
   `shortcuts://x-callback-url/run-shortcut` with `x-success` pointing back to the step, an
   app on the home screen cannot be addressed by a URL, so there iOS's "‹ DAOlicious" link
   leads back. Android browsers cannot start the Clock app (Chrome only opens activities
   marked BROWSABLE, the Clock's set-timer activity is not), so there the in-app timer stays.

5. **Long steps become several screens** (`StepSplitter`, added after the maintainer's feedback
   "ganz schöne Wall of Text"): the stored step is cut into sentences (not after
   abbreviations like "ca." or "z. B."), sentences are joined while a part stays within
   about 120 characters, and a short sentence ("Dann herausnehmen.") stays with the one
   before. Remarks at the end ("Anmerkung:", "Hinweis:", "Tipp:", "Note:", "Tip:", "Nota:")
   become a quiet note on the step's last screen. Each part is its own screen with its own
   timers and ingredients ("Schritt 4 von 4 · Teil 2 von 3"); the progress bar counts
   screens (a turn fills or empties its segment, opening on a step shows it at once).
   Deterministic and free, so no LLM at import: the sources' sentences are already
   single actions often enough, and the text stays exactly as written. The recipe page keeps
   the steps whole.

7. **In the native app** (docs/plans/native-app.md, 18c-4c) the same component and scripts run under
   the system's bar. A timer rings there as a system notification, on any page, in another app and
   on the lock screen (18c-4e, "Timer alarms as built"). On Android the time left shows there too while
   it runs (18e-1, "Running timers as built"). Where the system may not ring or would not
   be heard, the page on screen that shows the timers (cooking mode or recipe) rings itself, once it
   has been touched: each page has a web view of its own, which can make a sound only after a touch
   or key inside it, and a hidden or silent one must not use up the ring. An untouched page shows
   the finished timer large and announces it at once, and rings from its first touch on.
   A paired Apple Watch shows the same step and timers (18f, "Watch app as built").

## Consequences
- Moving step parsing into the ingest would need a schema change and a re-rating of every
  recipe for a display detail; if the matching needs knowledge (synonyms, "das Gemüse")
  later, that is the place, with a new column.
- Unusual wording ("einige Minuten", "über Nacht") gets no timer; the step text stays
  readable as written.
