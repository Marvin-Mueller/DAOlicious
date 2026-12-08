# All about a substitute (wish 36b)

Status: built · 2026-12-08 · origin: automatic (developer agent, wish 36b)
Design: [ADR 0056](../adr/0056-substitute-sheet-and-household-learning.md) (decisions 1, 2
and 6), [substitutes design plan](auto-2026-12-08-substitutes-design.md). Learning (36c)
follows in its own PR.

## Problem and benefit
"Was statt Crème fraîche?" gets one name today. What a cook needs at the stove is in the
stored flag but hidden: how much, where it works, how it tastes, what to look for when
buying, and which other substitutes exist and whom they suit. The sheet makes Yellow
recipes cookable with confidence.

## Alternatives considered
- A substitutes page or index, richer facts from the knowledge base at runtime: rejected in
  ADR 0056 (second place to look things up; breaks the ingest/runtime split).
- Expanding the facts inline in the "why" row (`details`): the row is already three to five
  lines; a sheet keeps the verdict panel short and works the same in "Check an ingredient".

## Fit (developer.md 4b)
- **Flow and navigation:** no new page, tab or button row. The substitute's name, already
  shown in the "why" rows and in "Check an ingredient", becomes the opener (`SwapTarget`
  with `SheetId`). Print, share text and shopping list keep the plain name.
- **Concepts:** reuses the flag's stored `Alternatives` and the same fit rule as the choice
  of the substitute (`PartialSubstitution.IsFineFor`, now public), so the sheet never says
  "fits" where the page would not offer it. No new term: "Ersatz", "passt".
- **Design system:** the existing bottom sheet, `.why__detail`, `.product-hint`. New and
  added to the catalogue (`/design`, `docs/design/README.md`): the facts list `dl.facts`
  and the text button `.swap-link`.
- **Code architecture:** pure `SubstituteFit` in Data next to `RecipeEvaluation`; wording
  in `SubstituteText` (Web, like `FlagText`); one component `SubstituteSheet` for both
  places. No DB, contract or ingest change; runtime reads stored fields only.

## Design
- Sheet title "{substitute} statt {original}", facts: Menge (ratio in words, missing ratio
  = "gleiche Menge", ADR 0034), Wofür ("überall" / "nur in Saucen"), Geschmack
  ("gleichwertig", "kaum anders", "schmeckt anders"), Bringt mit ("nichts, was euch
  stört" when the stored load suits everyone; in "Check an ingredient", where the
  substitute is per person, "Passt nicht für Lena. Enthält Milcheiweiß."), Hinweis (note);
  product hint; "Andere Möglichkeiten" with "Passt für alle." / "Passt nicht für …".
  A row without data is left out.
- One sheet per "why" row with a real substitute; in "Check an ingredient" one per distinct
  substitute. Ids are a stable hash of flag and substitute.
- Texts in de, en, es, gsw-zh, gsw-be (`Swap.Sheet.*`); the help answer on adapted recipes
  mentions the tap.

## Test strategy
- Data: `SubstituteFitTests` (fits all, not for an allergy with the trait named, own
  experience against the substitute, legacy candidate, remaining load as a flag).
- Web: `SubstituteTextTests` (ratio, context, quality words, fit sentences, sheet ids).
- E2E (`handy` and `desktop`): `substitute-sheet.spec.ts` taps the substitute on the recipe
  page and in "Check an ingredient", sheet opens with the facts, "Fertig" closes it, no
  horizontal scroll or console error; the a11y gate covers the recipe page's sheets.

## Risks
- Many sheets on a page: one per substitute row, a handful per recipe, server-rendered.
- A name button inside the flowing "why" head: 44 px tap height may push the context
  detail to the next line on narrow phones (checked at 390 px, reads fine).

## Acceptance criteria
- Tapping a substitute in a "why" row or in "Check an ingredient" opens one sheet with the
  facts the stored flag carries and the other substitutes with whom they suit.
- Nothing is shown that the flag does not carry; the verdict and the chosen substitute are
  unchanged.

## Out of scope
- "Hat der Ersatz geklappt?" and the household ranking (36c).
- Choosing another substitute for one recipe by hand.
