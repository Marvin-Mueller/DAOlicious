# Kitchen fit: the recipe's steps follow the household's kitchen

A recipe is written for somebody else's kitchen: their oven mode, their number of eaters, their
tin, their pace. Today the household translates in its head while cooking ("we bake with fan, so
20 degrees less", "half the amount, so the smaller tin"). This feature does that translation in
the steps themselves. Three things change a step: the **devices** of the household, the
**amounts** it cooks, and the **time** things take with them. Every changed step keeps its
picture, and the picture shows the change.

## Rules (hold for every stage)

1. **The stored text is never rewritten.** A kitchen change is display, like `StepAmounts` and
   the device's measures (ADR 0080): pure, deterministic string work on the shown step
   (`StepKitchen` in `DAOlicious.UI/Recipes`), German, English and Spanish wording. No LLM, no
   network, no knowledge lookup at runtime (ADR 0001). `?version=original` shows the recipe as
   written, without any kitchen change.
2. **A wrong number is worse than none.** A change is made only where the step can be read in
   exactly one way. Unclear means as written.
3. **Nothing to set up beforehand.** The household never fills in a kitchen. It says a thing
   once, at the step where it matters, with one tap on the thing itself (the temperature), and
   the app keeps it for every recipe from then on. What was learned is listed in the settings
   ("Eure Küche"), where it can be changed or forgotten; nobody has to go there.
4. **Every change is visible and can be traced.** A changed value is a chip in the step (like
   a timer chip); a tap shows the recipe's own value beside the household's, as pictures.
5. **Timers and pictures read the changed text**, so a changed time sets the changed timer and
   the scene shows the changed device and temperature without a second rule set.
6. **Rules of thumb are named as such** where a source only gives "about" (air fryer times):
   the chip carries the "about" mark and the step keeps the recipe's own doneness words.

## What changes a step

### A. Devices

| | What | Rule | Source |
|---|---|---|---|
| A1 | Oven mode: fan or top and bottom heat | fan = top and bottom heat minus 20 °C; a step that names both shows only the household's | Bosch: "von der Temperatur für Ober/Unterhitze einfach 20 °C abziehen" (bosch-home.com/ch/de/blog/backofen-heizmodi); Neff: "um etwa 20 Grad Celsius reduziert" (neff-home.com, Umluft/Ober-Unterhitze) |
| A2 | Air fryer instead of the oven | top and bottom heat minus 20 °C (fan: same number), time minus 20 %, rounded to whole minutes; frozen food is not converted | Instant: "reduce the oven temperature by 20°C and reduce the cooking time by 20–25%" (instantpot.co.uk, Air frying 101) |
| A3 | A device the recipe needs and the household does not have | shown before cooking starts, as a picture on the recipe page; a fixed hand alternative where one exists (whisk for the hand mixer) | tags per step from the ingest (`step_tags_json`, module `step_appliances.py` of the search thread) |
| A4 | Another device for the whole method (Thermomix to stove, oven to pressure cooker) | cannot be done by rule: a written kitchen version, like the written version for substitutes (ADR 0034) | LLM at ingest, **needs the maintainer's yes for the cost** |

A step that names **no mode** is left as written (A1): neither maker says which mode a bare
temperature means, so converting it would be a guess. A later stage may store the convention
of a portal that states one on its site (ingest knowledge with its source).

A2 only for steps the air fryer can take: an oven scene without a tin, dish or tray for many
(`OvenDishes`, `StepScenes`), and a recipe for at most four portions at the shown amounts. The
choice is kept per recipe (not every oven dish fits a basket); that the household has an air
fryer is kept for the household, so the tile is offered from then on.

### B. Amounts (the shown amounts differ from the recipe's)

| | What | Rule |
|---|---|---|
| B1 | Round tin: "Springform (26 cm)" | same height, so diameter × √factor, to the next common size (16, 18, 20, 22, 24, 26, 28, 30 cm); outside that range as written |
| B2 | Serving counts: "auf 4 Teller verteilen", "in 4 Gläser füllen" | only where the number equals the recipe's servings and the noun is a serving vessel: the party's number |
| B3 | Times of a scaled roast, bake or simmer | no rule is reliable; the timer chip gets a mark ("für 4 geschrieben"), nothing is changed |

Amounts of ingredients already follow the party (scaling, `StepAmounts`).

### C. Time

| | What | Rule |
|---|---|---|
| C1 | Preheating at the right moment | the oven (or air fryer) step is known ahead, so the screen about ten minutes of work before it shows a small oven with the temperature; three minutes for the air fryer. Only when the recipe itself does not preheat at that point |
| C2 | "Fertig um" | the timers still ahead plus the household's own pace per screen, learned from cooking (the device's place is already kept for cooking on another device) |
| C3 | Using a wait | "while this bakes: step 5". Needs what depends on what between steps: ingest work, with an LLM for the unclear cases, **needs the maintainer's yes for the cost** |

## Design (stage 1, then the same frame for the rest)

- **`StepKitchen.Apply(step, kitchen)`** returns the step as the household cooks it and the oven
  temperatures in it that can be set another way (`OvenSetting`). `DeviceMeasures.Step(step,
  kitchen)` calls it on the stored (metric) text and then converts, so everything after it
  (measures, substitutes, left-out lines, timers, scenes, the oven's temperature) works on the
  changed text unchanged. `CookingContent`, `RecipeSteps` and the menu's recipe sheet use it;
  `StepText` turns the settings into chips.
- **Oven reading (`StepOven`)**: temperatures in an oven clause (`StepScenes.IsOvenHeat` leaves
  out core temperatures and liquids), with the mode words next to them ("Ober-/Unterhitze",
  "O/U", "Umluft", "Heissluft", the dialect's "Ober-/Underhitz"; "fan", "convection",
  "conventional", "top and bottom heat"; "ventilador", "con aire", "calor arriba y abajo"),
  single, as a range and as a pair in its usual forms ("200 °C Ober-/Unterhitze (180 °C
  Umluft)", "200 °C (Umluft 180 °C)", "180 °C Umluft oder 200 °C Ober-/Unterhitze").
  **A step is read whole or not at all**: a second scale (°F, gas mark), a temperature without
  a mode beside a named one, a mode word without a number, a pair that is not 20 degrees apart
  where one side is unnamed, a bracket that goes on, or an oven named by its mode ("a fan
  oven") leave the whole step as written, without a chip. Grill settings and air fryers stay.
- **Household store `kitchen.json`** (ADR 0012 pattern, one small file per household): `oven`
  (`fan`, `conventional` or absent), later `airFryer`, and the devices the household said it
  lacks. Endpoint `POST /kitchen/oven` (antiforgery) from the chip's sheet, back to the same
  screen (`js/kitchen.js` puts the open step into the return address).
- **The chip and its sheet.** A temperature with a named mode is a chip: mode symbol and the
  number; the mode's word stays in the chip for screen readers and reading aloud. A tap opens
  a sheet with one picture tile per way to cook the step (oven with two bars, oven with fan,
  later the air fryer), each with its temperature under the picture; the recipe's own
  carries a small mark, the household's is selected. Choosing one is the whole interaction. No
  sentence on the sheet.
- **Picture.** The oven scene gets the fan in its back wall when the step is cooked with fan;
  the air fryer gets a scene of its own (stage 2).
- **Motion.** After a choice the sheet closes, the page returns to the same screen and the
  changed chips pop once (`.step-chip--changed`; reduced motion: no pop, the number just changes).
- **Settings.** "Euer Ofen" under Settings → Sprache, below the measures (`OvenPicker`): as in the
  recipe, top and bottom heat, or fan. The place to change or forget what a tap in a step set. It
  grows into "Eure Küche" with the next devices.
- **Native app.** `CookingContent` is shared; the app passes no kitchen until `/api/app/v1`
  carries it (own stage), so the app shows the recipe as written.

## Stages

| Stage | Content | State |
|---|---|---|
| 1 | Frame (`StepKitchen`, `kitchen.json`, chip, sheet, picker in the settings) and A1 oven mode, fan or bars in the oven scene | built |
| 2 | A2 air fryer with its scene and changed timers, C1 preheating | open |
| 3 | B1 tin size, B2 serving counts, B3 mark on scaled times | open |
| 4 | A3 devices a recipe needs (tags of `step_appliances.py`), filter "with what we have" for the search | open, after the search thread's PR |
| 5 | C2 "Fertig um" with the learned pace | open |
| 6 | A4 written kitchen version, C3 using a wait | open, **only after the maintainer's yes to the API cost** |
| 7 | Kitchen in the native app (`/api/app/v1`) | open |

## Tests

`StepOvenTests` (every wording form, three languages and the dialect, what must stay),
`KitchenStoreTests`, `KitchenPageTests` (endpoint, both pages, settings), a fresh-household E2E (tap the chip, pick fan, the next
recipe shows fan), the 389 demo steps before and after as a diff (no change without a kitchen).

## Risks and limits

- Real ovens differ; the chip keeps the recipe's value one tap away.
- Translated steps use other words for the modes; an unknown wording is left as written.
- Shared and printed recipes for another household stay as written.

## Rejected

- **A kitchen questionnaire at the start**: against rule 3.
- **Converting a bare temperature by "recipes mean top and bottom heat"**: no maker states it.
- **Rewriting steps with an LLM at runtime**: ADR 0001.
