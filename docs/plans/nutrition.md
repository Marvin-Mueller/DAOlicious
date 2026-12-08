# Plan: nutrition values, a nutrition score and tracking

Status: planned · Date: 2026-12-08 · Origin: Marvin (nutrition values per recipe and portion,
tracking, "something like Nutri-Score, ideally official, or a choice of scores", hand-over to
popular tracking apps)

The backlog rows are wishes 12a–12h in [`docs/automation/ideas.md`](../automation/ideas.md).
This file holds what they share: sources, scores, targets and the limits every stage keeps.
Each stage still writes its own `docs/plans/auto-…` plan before building.
Design and architecture (wish 12b) are settled in [ADR 0031](../adr/0031-nutrition-as-its-own-axis.md) and
[auto-2026-12-08-nutrition-design.md](auto-2026-12-08-nutrition-design.md): places, building blocks, texts, stage split.

## Fit in, do not bolt on

Nutrition is a new axis next to the traffic light, and it touches the recipe page, the list,
the diary and the settings. It must not arrive as a block glued under the ingredients
(principles item 3, "fit, not bolted on"). That is why 12a first moves the diary into the main
navigation and 12b is design and architecture only; every later stage follows them:

- **Information architecture**: no new top-level navigation entry. Nutrition lives where
  the decision happens: a calm summary on the recipe page (per serving for "Today for"),
  optional score badge in the list, day totals inside the diary (`/tagebuch`, ADR 0025, its own tab from 12a on),
  per-person switches and targets in the person's settings. Nobody who does not care sees
  more than one quiet line.
- **Hierarchy**: the traffic light stays first (principle 1). The score never competes with
  it in colour: neutral tones, no red/green that could read as "tolerable".
- **Code architecture**: an ADR names nutrition as its own axis (like the trait model in
  ADR 0007): nutrient amounts belong to the ingredient line, decided at ingest; the runtime
  only sums stored per-line values for the chosen variant and scales by portions.

## Sources (ingest only, never at runtime)

| Source | Licence | Use |
|---|---|---|
| **Bundeslebensmittelschlüssel (BLS) 4.0**, Max Rubner-Institut, 2025, DOI 10.25826/Data20251217-134202-0 | CC BY 4.0, name the publisher | **Primary.** 7,140 foods and dishes, up to 138 nutrients, German food names (fits the German ingredient data) and food groups in the code |
| Swiss Food Composition Database (BLV, naehrwertdaten.ch) | free to use; exact terms to confirm on naehrwertdaten.ch before the first import | Swiss products and dishes BLS lacks; values may differ slightly, so one source per food, recorded |
| USDA FoodData Central | public domain (CC0) | fallback for exotic ingredients |
| Open Food Facts | ODbL (share-alike) | not now; only if packaged products come in later |

- Raw source files live in the private data repo next to the SIGHI cache (size, updates);
  the mapping "ingredient → source code" is knowledge base data in this repo
  (`maintain-knowledge-base` skill), credited in `docs/knowledge-base/sources.md` and on the
  app's sources page.
- Amounts to grams: units (g, kg, ml, l) directly; spoons, cups and pieces through a small
  table of densities and piece weights from published sources; "a pinch", "some" count as
  zero and are listed as not counted. An LLM may only suggest a mapping at ingest, marked as
  uncertain; never at runtime.
- Every recipe stores **coverage**: how much of the weight could be counted. Below a
  threshold (e.g. 80 %) the app shows "rough estimate" or nothing.

## Scores

| Score | Verdict |
|---|---|
| **Reference intake per serving** (EU Regulation 1169/2011 Annex XIII, same values in Swiss law) | **Yes, first.** Official, neutral, the base for tracking: energy, fat, saturates, carbohydrate, sugars, protein, salt, plus fibre |
| **Nutri-Score, 2023 algorithm** (solid foods; in force in CH and DE since 2024) | **Yes**, as a letter computed per 100 g of the dish, labelled "calculated with the Nutri-Score method, not an official label". Not the trademarked logo: logo use is registered per brand for products |
| **Balanced plate** (Swiss Society for Nutrition, "optimal plate": vegetables, protein, starch) | **Yes, as the second choice.** Says more about a home-cooked meal than a per-100 g score; uses the BLS food groups |
| Health Star Rating, NOVA | no, see `rejected.md` |

People pick per person which score shows (Nutri-Score, plate, or none). Default: none in the
list, reference intake on the recipe page. Scores are computed at ingest for the original
and the substituted variant; the runtime only chooses which stored one to show.

## Tracking and external apps

- **Tracking = the food diary.** A logged meal snapshots the nutrients of the eaten portion;
  the diary shows day and week totals per person against the reference intake or an own
  target. No second log, no weight loss coaching.
- **Apple Health**: a web app cannot write to HealthKit. A one-time iOS Shortcut can: the
  diary button "Add to Health" opens `shortcuts://run-shortcut` with the meal as JSON, the
  shortcut writes energy, protein, carbohydrate, fat, sugar, fibre and sodium as health
  samples. Works in the installed PWA, no server token, no account.
- **Google Health Connect / native HealthKit**: only with a native app; a request for it is checked against ADR 0018,
  not built now. The cloud Google Health API needs a restricted-scope
  security review and does not list nutrition writes yet; re-check later.
- **MyFitnessPal, Yazio, FDDB, Cronometer, Lose It!**: no public API to write data. A CSV
  export of the diary nutrients (per meal and per day) is the honest way out; see
  `rejected.md` for direct sync.

## Limits (every stage)

- No medical or diet promise: values are estimates from public tables; the text says so once
  (info icon), not on every line. No "healthy/unhealthy" wording, no red for a score.
- Determinism: same recipe, same values. Runtime only sums, scales and picks.
- Accuracy over coverage: rather "not counted: 1 ingredient" than an invented value.
