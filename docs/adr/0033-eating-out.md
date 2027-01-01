# 0033. Eating out: allergy card from reviewed templates, menu photo as a reviewed draft

- Status: accepted
- Date: 2026-12-08

## Context
Wish 14 (decided 2026-12-08, [big-directions.md](../plans/big-directions.md#14-eating-out)):
in a restaurant a person wants (a) a card that tells the staff, in the local language, what
must be left out and what to ask, and (b) an estimate of each dish on a photographed menu.
Both must fit the existing split (ADR 0001: ingest expensive and offline, runtime cheap and
read-only), the same rating (`VerdictRule`, `FlaggedIngredient`), the five-place navigation
(ADR 0025 addendum in #207: the tab bar is full) and the no-medical-promise rule.

## Decision
1. **Allergy card: what is pure domain, how it is said is data.**
   - `DAOlicious.Domain` gets a pure `AllergyCard.Compose(settings…)`: from one or more
     `IntoleranceSettings` (and dislikes, never shown as "must avoid") it returns a
     language-neutral, ordered list of card items: `Avoid(<topic>)` and `Ask(<question>)`
     keys, merged and de-duplicated for a party (strictest wins, like "everyone together"
     in ADR 0006). Unit-tested like `VerdictRule`.
   - The sentences are **fixed, reviewed templates** per language in one data file,
     `src/DAOlicious.Web/EatingOut/allergy-card.json` (`de`, `en`, `es`, `fr`, `it`, `pt` to start), not UI locale
     keys: they are domain text for a third party, in a language independent of the UI
     language (ADR 0008 covers only the UI). Allergen names follow the official term lists
     of Regulation (EU) 1169/2011 Annex II in each language. Every language carries
     `reviewed: true|false`; an unreviewed language shows a quiet "translation not yet
     checked" line under the card. No machine translation at runtime, no LLM.
   - Histamine is described by **hand-written categories** (aged cheese, cured meat, smoked
     or canned fish, fish that is not fresh, wine and vinegar, fermented foods, leftovers
     kept warm), never generated from the SIGHI list (ADR 0016).
   - The web app loads the file once at start (`EatingOut/AllergyCardTemplates`, like the
     locale catalog) and renders the items; a missing template key fails a unit test that
     checks every key the domain can return against every language.
2. **Menu photo: an ingest job, a reviewed draft, a household store.**
   - Reading the photo is a background job in the Python strand with one vision call, as the
     photo import (ADR 0011). Without `ANTHROPIC_API_KEY` the menu part is off; the card
     still works.
   - The result is a **draft** in the existing `DraftStore` with a new kind `menu` (dishes:
     name, described ingredients, menu language, dish type), reviewed on a menu variant of
     the draft review page. No second draft system. The photo is deleted once the draft
     exists.
   - Rating after review runs through `DAOlicious.Ingest.Cli` exactly like a recipe, one
     "recipe" per dish: described ingredients plus **likely hidden ingredients** from a
     curated knowledge-base table per dish type (`src/DAOlicious.Knowledge/data/hidden-ingredients.json`: stock in sauces
     and risotto, cream in soups, butter on vegetables, aged cheese on pasta, wine in
     sauces…), each marked `likely` in the flag. The output (dish lines, `flags_json`,
     `flags_version`) is stored by the web app in a household store `menus.json`
     (`Household/HouseholdFolder`, listed in `DataFiles`, in the backup), as markets are
     loaded by the ingest (`PythonMarketLoader`) and kept by the web app (ADR 0014). `recipes.db` and its contract
     do not change; the job's JSON output gets its own versioned shape, tested on both sides
     like the DB contract (ADR 0026).
   - At runtime `VerdictRule` rates every dish per person from the stored flags (no second
     rating path). A pure domain rule `DishEstimate` then maps the verdict to the only two
     answers a menu may give: **"probably not"** (a *described* ingredient is problematic
     and load-bearing) or **"ask about X"** (everything else, X = the flagged described and
     likely ingredients). A dish is **never Green**, also when nothing is flagged
     ("ask how it is made").
   - Menus are kept until the household deletes them; the list shows the last ten.
3. **Place: a page under the Recipes tab, no new tab.** `/eating-out` ("Auswärts essen")
   belongs to the Recipes tab (the tab stays active, as for import and recipe pages). It
   follows "Today for" (party chips on top, ADR 0006) and has a segmented control
   **Küchenkarte · Speisekarte**. Entry points: a row in the "Today for" sheet ("Auswärts
   essen"), an app-icon shortcut, a quiet "Küchenkarte" link on the person page (UI word then; renamed „Allergiekarte“ on 2026-12-09, see the end), help
   and a tour. The card page joins the pages the service worker keeps (ADR 0017), because
   restaurants often have no signal.
4. **Sharing the card** uses the existing share pattern (`RecipeShare`, Web Share API with
   text) plus a client-side canvas image of the same lines (`wwwroot/js/allergy-card.js`,
   no server image library); print uses the existing print stylesheet.

## Consequences
- The card works without AI, offline, and for guests in "Today for" with details.
- Six reviewed template languages are a content task with a review step; until then the
  card says so. Adding a language is one JSON block plus its review.
- One vision call per menu photo (cost like a photo import, same size limits).
- `menus.json` is household data: households (wish 17) must move it with the other stores.
- Wording stays a starting point for the conversation with the staff: the card text and
  the menu answers say so; nothing on the menu reads as "safe".
- Architecture test wanted (automation cannot edit `tests/DAOlicious.Architecture.Tests`):
  `DishEstimate` and `AllergyCard` must not be referenced from ingest code paths, and the
  Web project must not call the vision job outside `EatingOut/`.

## Rejected alternatives
- **Card sentences as UI locale keys:** the card language is the restaurant's, not the
  person's UI language, and the texts are reviewed domain content with their own life
  cycle.
- **LLM-written card per person:** not reviewable, varies between calls, and an LLM in the
  runtime path breaks ADR 0001.
- **Menus as recipes in `recipes.db`:** would fill the recipe list with half-known dishes,
  need list filters everywhere and a DB contract change for household data that wish 17
  must separate again.
- **Green for a dish with nothing flagged:** a menu lists only a few ingredients; claiming
  "tolerable" from it breaks the no-medical-promise rule.
- **A sixth tab or a header button:** the tab bar is full (five places) and eating out is
  the same job as the recipe list (what can this party eat?), so it lives under Recipes.
- **Server-side card image (SkiaSharp):** a heavy native dependency for one image; the
  browser canvas does it.

## Addendum 2026-12-08: eating out is a tab

Settings left the tab bar for a round button at the top right (ADR 0025 addendum 2), which
freed a slot. The maintainer's household eats out often, and under Recipes nobody found the kitchen
card (it hung off the "Today for" sheet and the person page). `/eating-out` is now the fourth
tab (`nav-eating-out`, between Shopping and Diary); the "Today for" sheet and the person
page keep their links. This replaces the rejected "sixth tab" alternative above: there is
no sixth tab, the slot came from settings.
(2026-12-25: a row on the start page replaces the tab, and it opens on the allergy card; see
[the start page](../features/start-page.md). 2026-12-31: the menu half is gone. The round scan button
of [ADR 0095](0095-one-scan-for-everything.md) reads menus, the kept ones are folded under the
restaurants, and a menu links to the card in its own language.)
The tab opens on the menu (`/eating-out/menu`), which also comes first in the segmented
control: at the table the menu is read before the card is shown to order (the maintainer,
2026-12-08). The service worker keeps and pins that page too, so the tab opens without
signal and the pinned card stays one tap away.
The UI word "Küchenkarte" read like a menu; the maintainer chose „Allergiekarte“ (2026-12-09), the
term guests and staff know, although the card also covers intolerances (en "allergy card",
es "tarjeta de alergias", dialects "Allergiechärtli").

## Addendum 2026-12-10: the card starts with you

In a restaurant each person usually shows their own card; a card for the whole household
mixed everyone's lines into one list (decided 2026-12-10). The card no longer follows "Today
for": it starts with the signed-in person (or the person whose settings page opened it;
without accounts, "Today for" as before). A "For" pill that looks like the "Today for" pill
adds others, but the choice lives in the address only (`fuer`, repeated) and never changes
"Today for". With more than one concerned person the "leave out" lines come in one part per
person under their name; the questions are about the dish and stay one shared list. Pure
logic in `EatingOut/CardParty.cs` and `KitchenCard`.

## Addendum 2026-12-23: the card names traces

Someone who avoids traces of an allergen too (`IntoleranceSettings.TracesToo`, ADR 0032
item 6) needs the kitchen to know it. `CardItem.TracesToo` marks that allergen's line, and the
card adds the reviewed words "not even traces" under it; other lines stay as they are, because
people are strict for one allergen and relaxed for another. The "nuts" line takes over the
switch of a single nut it stands for. A sentence that ends on what is fine (wheat: "rye, barley
and oats are fine") has its own words that name the allergen (`<key>.traces`). Any line
with traces also brings the question about separate preparation. The card asks, it does not
promise: a kitchen may still say no.
