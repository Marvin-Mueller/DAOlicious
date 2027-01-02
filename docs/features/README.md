# Features: how they work

One short document per **live** feature whose working is not obvious from the code: what
it does for people, where it lives in the flow, the rules and limits behind it (what is
stored, what is computed at runtime, what it deliberately does not do) and rejected
alternatives worth remembering. Not a changelog, not a build plan.

- Written by the PR that makes the feature live, from its plan in `docs/plans/` (which
  that PR deletes, see the [plans README](../plans/README.md)). Later PRs keep it true,
  like the README and the help.
- Short: what an agent or a person needs before changing the feature. Details that the
  code, tests or `docs/architecture.md` already say are left out.
- Structural decisions stay in `docs/adr/`; a feature document links them.

Several documents here were feature designs written as ADRs before 2026-12-08; they keep
their numbered points, so references such as "pantry.md point 5" still hold.

## Index

The verdict itself, which every feature below builds on: [How a verdict is made](../verdict.md).

**Rating and knowledge**
- [substitutes.md](substitutes.md): one sheet from the stored flag, household learning only reorders
- [food-overview.md](food-overview.md): "What can I eat?", the foods of the own recipes per person
- [unknown-lines.md](unknown-lines.md): say what we do not know, lines no list knows
- [personal-thresholds.md](personal-thresholds.md): "small amounts" and "up to X g", suggested from the diary
- [pollen-food-fit.md](pollen-food-fit.md): pollen allergy and raw fruit
- [hard-to-find.md](hard-to-find.md): hard-to-find ingredients and what to take instead
- [knowledge-articles.md](knowledge-articles.md): articles with sources, linked from the reasons
- [course-paths.md](course-paths.md): cooking course paths, progress from "Tolerated?"
- [rating.md](rating.md): stars per person, never part of the traffic light
- [kids.md](kids.md): children's portions, "Mag es mild", steps children can help with, appetite
- [learned-taste.md](learned-taste.md): what each person probably likes, learned from stars, repeats and votes; only orders

**Recipes and cooking**
- [our-version.md](our-version.md): the household's own text next to the original
- [written-version.md](written-version.md): adapted steps and times, written at ingest
- [recipe-language-and-units.md](recipe-language-and-units.md): recipe language and units
- [cookbook-pages.md](cookbook-pages.md): book, author and page instead of a link
- [own-photos.md](own-photos.md): recipe picture, photo strip and viewer
- [step-media.md](step-media.md): step pictures and videos
- [techniques.md](techniques.md): technique how-tos for tagged steps
- [split-portion.md](split-portion.md): one pot, one portion taken out before a late line
- [cooking-mode.md](cooking-mode.md): cooking mode and timers
- [after-cooking.md](after-cooking.md): the last screen: one tap, and the pantry follows by itself
- [cooking-together.md](cooking-together.md): two phones, one recipe, the steps divided
- [cooking-on-another-device.md](cooking-on-another-device.md): one tap moves the step and the timers to the tablet
- [ingredient-icons.md](ingredient-icons.md): small drawn icons beside the ingredient lines
- [voice-in-cooking-mode.md](voice-in-cooking-mode.md): on-device voice commands
- [leftovers.md](leftovers.md): recipes from leftovers
- [bring-back.md](bring-back.md): a missed dish as a version that suits, better after every cooking
- [filter-counts.md](filter-counts.md): filters that show what they find

**The whole app**
- [one-field.md](one-field.md): one field on "Today" and in the recipe list that understands a wish
- [history.md](history.md): what the app added in the last 30 days, each with its undo

**Planning and people**
- [guests.md](guests.md): guests fill in what they can't eat through a link
- [host-guide.md](host-guide.md): whoever invites the household gets a link with what to cook
- [discover.md](discover.md): new finds, recipes the app looks for at night
- [dish-vote.md](dish-vote.md): vote on tonight's dish
- [week-fill.md](week-fill.md): fill the week, exchange a dish
- [journey.md](journey.md): a dish from another country each week, a map that fills up
- [occasions.md](occasions.md): named meals with courses and a prep timeline
- [menu-booklet.md](menu-booklet.md): the planned days as a printed menu
- [printed-cookbook.md](printed-cookbook.md): the favourites as a printed book, for us or to give away
- [meal-prep.md](meal-prep.md): batch cooking for later meals
- [budget.md](budget.md): shopping cost from paid prices

**Shopping**
- [pantry.md](pantry.md): "At home" as the list's third state
- [restock.md](restock.md): restocking the basics
- [learned-walk.md](learned-walk.md): the list learns the way through each store
- [learned-market.md](learned-market.md): the usual market, own brands that tell the shop, the product bought again
- [market-logos.md](market-logos.md): logos of the chains, and when they must be switched off
- [in-store.md](in-store.md): the list opens by itself when the app is opened in a saved market
- [multi-market-trip.md](multi-market-trip.md): one trip, several markets
- [shopping-abroad.md](shopping-abroad.md): allowances, export slips, two currencies and the real final price, stocking up
- [shopping-together.md](shopping-together.md): splitting the trip on the live list

**Diary and eating out**
- [reintroduction.md](reintroduction.md): guided test of one food at a time, day check, result into the settings
- [diary-sentence.md](diary-sentence.md): the diary in one sentence, read by fixed words, confirmed in a sheet
- [day-marks.md](day-marks.md): alcohol, stress and other reasons on a day, left out of the counting
- [monthly-review.md](monthly-review.md): a month card that only counts what is stored
- [nutrient-gaps.md](nutrient-gaps.md): fibre and calcium during elimination phases
- [doctor-report.md](doctor-report.md): the report a person hands to their doctor
- [person-in-own-words.md](person-in-own-words.md): a new person from a sentence or an allergy card, every setting confirmed
- [scan.md](scan.md): scan anything: frame around the code, lists, packages, receipts, QR codes
- [plate-photo.md](plate-photo.md): log a meal from a plate photo
- [restaurant-memory.md](restaurant-memory.md): restaurants and who tolerated what
- [travel-packs.md](travel-packs.md): travel mode and label words abroad

**App**
- [redesign.md](redesign.md): the "cookbook under glass" look: two layers, neutral buttons, motion, deliberate deviations from the prototype
- [start-page.md](start-page.md): start page "Today", four tabs, where every feature goes
- [settings.md](settings.md): one pattern for every setting, rows and sheets
- [display-settings.md](display-settings.md): text size, plain language, reading aloud
- [feature-areas.md](feature-areas.md): switching whole areas off
- [usage-counters.md](usage-counters.md): which pages and actions are used, for merging or hiding features
