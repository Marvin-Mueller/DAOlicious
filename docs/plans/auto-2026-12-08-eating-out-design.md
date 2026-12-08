# Plan: Eating out, design and architecture (wish 14a)

Status: proposed · Date: 2026-12-08 · Origin: automatic (developer agent), Marvin's wish 14a
([big-directions.md](big-directions.md#14-eating-out)) · ADR: [0033](../adr/0033-eating-out.md)

Docs only. No code before this is merged; the stages 14b–14d build on it.

## Problem and benefit

At home the app knows every ingredient. In a restaurant the person has to explain their
intolerances to staff, often in another language, and guess from a menu that names three
ingredients per dish. Two things help, in this order:
1. **Allergy card** (14b): what must be left out and what to ask, in the restaurant's
   language, full screen to hand over or show. Works without AI and offline.
2. **Menu photo** (14c, 14d): each dish estimated for the party, never better than
   "ask about X", with the questions to ask in the menu's language.

## Alternatives considered

- **Only a free-text note per person** ("show this to the waiter"): the person writes it
  themselves, in one language, and it drifts from their settings. Rejected: the settings
  already know what to avoid.
- **Generic printed allergy cards from the web:** no histamine or per-trait questions, no
  party. Rejected.
- **LLM-written card or translation at runtime:** not reviewable, breaks ADR 0001.
- **Dish estimate as a traffic light:** a menu names too little to call anything Green.
  The answer set is deliberately smaller ("probably not" / "ask about X").
- Placement alternatives: see "Fit".

## Fit

Answers to developer.md 4b, walked against the current app (recipe list with "Today for",
person page, import page, #207's five-tab navigation).

1. **Flow and navigation.** Eating out is the same job as the recipe list: *what can this
   party eat?* So it lives **under the Recipes tab**, as import and recipe pages already
   do, on one page `/auswaerts` ("Auswärts essen"). The tab bar is full after #207 (five
   places, a sixth must replace one); a header button on the list would compete with the
   list's one main task. Entry points, each where the need comes up:
   - the **"Today for" sheet** ("Weitere"): a row "Auswärts essen" under the guest row,
     because the party is picked right there;
   - an **app-icon shortcut** "Küchenkarte" (opens the card for the current party; the
     card page is kept offline, ADR 0017);
   - the **person page**: a quiet link "Küchenkarte" after the trait fields, opening the
     card for that person only;
   - help ("Auswärts essen") and a tour (`auswaerts`) when 14b ships.
   The menu photo is **not** a fourth import source in the "+" sheet: a menu produces
   dishes to choose from, not a recipe to keep, and the "+" stays "add a recipe".
2. **Concepts.** Reused, not duplicated:
   - the party is "Today for" (`AudiencePicker`, ADR 0006), including guests with details;
   - what to avoid comes from `IntoleranceSettings` (traits, histamine, lactose), no
     second "allergy list" per person;
   - the menu draft is a `DraftStore` draft of kind `menu` on a variant of the draft review
     page (ADR 0011), not a second draft system;
   - dishes are rated by `VerdictRule` from ingest flags, the "why" is `FlaggedIngredient`
     with a `likely` mark; `DishEstimate` only narrows the answer;
   - the hidden-ingredient table is knowledge-base data next to `traits.json`.
   New: the term **Küchenkarte** (glossary; not „Allergiekarte“, because the glossary keeps
   „Allergie“ out of intolerance texts) and the **dish estimate** (two answers).
3. **Design system.** Carried by existing blocks: `page-header`, segmented control,
   `AudiencePicker` chips, `.list`/`.row`, `VerdictBadge` colours for the two answers
   (red for "probably not", yellow for "ask", the green style is never used), `Notice`
   for "translation not checked", `EmptyState` for "no menus yet", `PrintButton`, the
   share pattern of `RecipeShare`. **New block** for 14b: `.allergy-card`, a calm
   full-width surface with large type (Fraunces title "Bitte beachten", body in Hanken
   Grotesk at `--text-lg`), high contrast in both themes and a full-screen mode that keeps
   the screen awake (reuse the cooking mode's wake lock). It goes into `/design` and the
   building-block table with 14b.
4. **Code architecture.** Fits as it is (ADR 0033):
   - `DAOlicious.Domain`: `AllergyCard.Compose`, `DishEstimate` (pure, unit tests);
   - `DAOlicious.Knowledge/data/hidden-ingredients.json` (14c), read by the ingest only;
   - `DAOlicious.Web/EatingOut/`: page parts, `AllergyCardTemplates` (loads
     `allergy-card.json`), `MenuStore` (`menus.json` via `HouseholdFolder`, in
     `DataFiles`), `PythonMenuReader` job (14c), `MapEatingOutEndpoints`;
   - `ingest/daolicious_ingest/menu_photo.py` (vision call, like the photo import) and a
     `rate-dishes` command in `DAOlicious.Ingest.Cli`;
   - `docs/architecture.md` gets the new store and job when 14b/14c ship (this PR only
     links the ADR).
   Nothing is squeezed into `Program.cs` beyond one `MapEatingOutEndpoints()` line.

Nothing existing moves; no restructuring is needed beyond one new row in the "Today for"
sheet.

## Design

### Page `/auswaerts`

```
‹ Rezepte
Auswärts essen                       (h1, Fraunces)
Für: [Haushalt] [Weitere ▾]          (AudiencePicker, same as on the list)
[ Küchenkarte | Speisekarte ]        (segmented control)
```

**Küchenkarte** (14b)
- Language: native `<select>` "Sprache der Karte" (Deutsch, English, Español, Français,
  Italiano, Português), remembered per device in the preference cookie; default the UI
  language if offered, else English.
- The card (`.allergy-card`), in the chosen language:
  - title "Please note" / "Bitte beachten";
  - one line who it is for ("For 2 people at this table" when the party has several);
  - **Please leave out:** one line per topic (e.g. "milk and dairy products (lactose)",
    "aged cheese, cured meat, smoked fish, wine, vinegar, fermented foods");
  - **Could you tell me:** the questions (e.g. "Is the sauce made with cream or butter?",
    "Is the fish fresh today or thawed?", "Is there stock in it?");
  - closing line "Thank you!" and, small, "This is an intolerance, not a preference."
- Buttons: **Vollbild zeigen** (primary), Teilen, Drucken (quiet).
- Below the card, small: "Übersetzung noch nicht geprüft" when `reviewed: false`, and the
  standing hint that the card is a starting point for the conversation.

**Speisekarte** (14c)
- Empty: `EmptyState` "Noch keine Speisekarte" with **Speisekarte fotografieren**
  (primary, camera/file input like the photo import). Without the API key: a calm notice
  that this needs the reading service and the card still works.
- After upload: the import job progress ("Speisekarte wird gelesen …"), then the draft
  review (dish names and ingredient lines editable, dishes removable, menu language).
- Result: a list of dishes, each row: name, estimate badge ("Eher nicht" red /
  "Nachfragen" yellow) and one line why ("wahrscheinlich Rahm in der Sauce"). Tapping a
  row opens a sheet with the "why" per person and, from 14d, the questions in the menu's
  language to show the staff.
- Older menus: list "Letzte Speisekarten" (name or date), delete with undo.

### Domain sketch

```csharp
// pure, no I/O
public sealed record CardItem(CardItemKind Kind, string Key);      // Avoid | Ask, template key
public static class AllergyCard
{
    public static IReadOnlyList<CardItem> Compose(IEnumerable<IntoleranceSettings> party);
}
public enum DishAnswer { ProbablyNot, Ask }
public static class DishEstimate
{
    public static DishAnswer For(Verdict verdict, IReadOnlyList<FlaggedIngredient> flags);
}
```

Keys: `avoid.lactose`, `avoid.histamine`, `avoid.<trait>` per trait (gluten, eggs, nuts,
…), `ask.cream-butter`, `ask.fish-fresh`, `ask.stock`, `ask.cheese-aged`,
`ask.wine-vinegar`, `ask.<trait>-hidden`. Card intro and closing keys are fixed. The
mapping trait → keys is data in the domain (a static table), tested so every trait that
`IntoleranceSettings` can switch on yields at least one `avoid` key.

### Data

`allergy-card.json`:
```json
{ "it": { "reviewed": false, "title": "Per favore", "avoid.lactose": "latte e latticini (lattosio)", … } }
```
`menus.json` (household): `{ id, name?, created, language, dishes: [{ name, lines:
[{ text, likely }], flagsJson, flagsVersion }] }`. No photo, no location.

## Test strategy (for the build stages)

- Domain unit tests: `Compose` per trait, party merge and de-duplication, dislikes never
  on the card; `DishEstimate` never returns anything Green-like, described vs. likely.
- Template completeness test: every key `Compose` can return exists in every language.
- Ingest tests (14c): menu draft parsing from a fixed vision response, hidden-ingredient
  table lookup per dish type, dish rating via the CLI on golden dishes.
- E2E phone: open the card from the "Today for" sheet, switch language, full screen and
  back; menu flow with a stubbed job result; `a11y.spec.ts` and `sheets.spec.ts` get the
  new page.

## Stages

| Stage | Content | Needs |
|---|---|---|
| 14b `allergy-card` | domain `Compose`, `allergy-card.json` (de and en checked in the PR review; es, fr, it, pt marked unchecked), page with the Küchenkarte only, entry points, offline, share image, tour | this ADR |
| 14c `menu-photo` | vision job, menu draft kind, review, hidden-ingredients table, dish rating, `menus.json`, Speisekarte tab | 14b |
| 14d `menu-questions` | questions per dish in the menu's language from its open points | 14c |

## Risks

- **Translation quality** for a health-relevant card: only fixed, reviewed sentences; the
  unchecked note until a speaker confirms; EU Annex II terms for allergens.
- **False reassurance** from a menu: no Green, "ask about X" always, text says it is an
  estimate.
- **Template drift** when traits are added (FODMAP groups, nightshades, legumes…, #194,
  #201, #202): the completeness test fails until every new trait has card keys in every
  language.
- **ADR number** 0033 may collide with another open design PR (#217 scanner); whoever
  merges second renumbers.

## Acceptance criteria (this stage)

- ADR 0033 and this plan merged; the stages 14b–14d can be built without further design
  decisions; mock-ups light and dark exist for the card and the menu result.

## Out of scope

- Restaurant search, reviews or maps; booking; storing where someone ate (privacy).
- Menus from restaurant websites (no scraping; a pasted menu text may come later, see
  ideas in the PR).
- Travel packs (wish 25) reuse the card languages later.
