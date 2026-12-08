# Kids profiles: age group and child portions (wish 26b, stage 1)

- Status: stage 1 built, automatic (developer agent)
- Date: 2026-12-08
- Origin: Marvin's wish 26b; design in [ADR 0045](../adr/0045-kids-as-people-with-an-age-group.md)
  and [the 26a plan](auto-2026-12-08-kids-design.md) (mock-up `docs/design/mockups/kids-profiles.js`)

## Problem and benefit

The app counts a three-year-old as a full portion: the recipe page, the cooking mode and the
shopping list buy and cook too much for families. This stage adds the age group on a person
and lets children count as part of a portion.

## Split (as the 26a plan allows)

26b is split into stages so each stays one review:
1. **This PR:** age group, portion factors, portions on the recipe page, cooking mode and the
   single-recipe shopping list, help text.
2. `kids-mild` (later): "Mag es mild" with hot notes (contract change `tastes`, re-rating).
3. `kids-help-steps` (later): "kids can help" step tags at ingest and the cooking-mode chip.
4. Week plan portions: the plan's head count still counts people (see "Known limits").

## Alternatives considered

As in ADR 0045. For this stage also: replacing `Headcount` everywhere by a double (ADR point 3)
in one go; kept `Headcount` (people + guests, used for wording and the week plan) next to a new
`Portions` (double) and `PortionsToBuy` (rounded up) to keep the PR small. The plan and the
week's shopping follow in stage 4.

## Fit

1. **Flow and navigation:** the age group sits on the person page right under the name and
   the household switch, as one group "Kind oder erwachsen" (ADR 0045); portions show in the
   existing "Für … " line of the recipe page and its portion form. No new page or setting.
2. **Concepts:** two things only: `PersonProfile.AgeGroup` (stored in `profiles.json`,
   default `Adult`) and the factor table. Head count stays the one source of amounts.
3. **Design system:** existing `group__set`, `field`, native `select.input`, `field__hint`,
   `hint`. Nothing styled by hand.
4. **Code architecture:** `AgeGroup` in the domain, `PortionFactors` (pure lookup, embedded
   JSON) in `DAOlicious.Data` next to `Portions`, the person component `PersonAgeGroup.razor`.
   **Deviation from ADR 0045 point 2:** the table lives in
   `src/DAOlicious.Data/data/portion-factors.json`, not in `DAOlicious.Knowledge`, because the
   runtime (Web) does not reference the knowledge project (architecture rules); it is still
   data with its source and raw numbers, recomputed by a test.

## Data and source

DGE reference values for energy intake (D-A-CH), guide values at PAL 1.4 (the ADR's choice):
children 1-<4 years 1100/1000 kcal (boys/girls), 4-<7 1400/1300, 7-<10 1700/1500, 10-<13
1900/1700 (DGE 2025 edition, as tabulated by kita.de, "Kalorienbedarf beim Kind", sources
DGE "Energie" and "FAQ Energiezufuhr"); adults 25-<51 years 2300/1800 (DGE, as given by
Verbraucherzentrale NRW). Factor = band mean / adult mean (2050 kcal), rounded to quarters:
Toddler 0.5, Small 0.75, School 0.75, Older 1.0. Guests count 1.

## Test strategy

`PortionFactorsTests` (stored factors equal the recomputed ones, order of bands, sum with a
guest, bad bands rejected), `PersonAgeGroupTests` (save, page shows the share, unknown values
keep the stored band, old files read as adults), `AudienceEndpointsTests` (recipe page:
2 adults + 1 toddler = 2.5 of 4 portions, "Für 2 Erwachsene und 1 Kind"). Phone E2E
`kids-portions.fresh.spec.ts` (fresh household): create a person outside the household,
choose "1 bis 3 Jahre", see the share line, add them under "Today for", see "… und 1 Kind".

## Known limits

- The week plan and its shopping still count people, not portions (stage 4, done in
  [kids-plan-portions](auto-2026-12-08-kids-plan-portions.md)).
- Guests have no age group (ADR 0045).
- The shopping list buys whole portions (rounded up), since list lines keep an integer count.

## Out of scope

"Mag es mild", step tags, nutrition note for children (ADR 0045 point 6, comes with the
nutrition summary once it shows the share of reference intake per person).
