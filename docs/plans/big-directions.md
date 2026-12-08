# Plan: six direction-setting features

Status: planned · Date: 2026-12-08 · Origin: Marvin approved all six ideas ("Alle bitte")

The backlog rows are wishes 13a–18e in [`docs/automation/ideas.md`](../automation/ideas.md).
This file holds what the rows share: why each feature matters, how it fits the
architecture (ADR 0001: ingest expensive and offline, runtime cheap and read-only), the
limits every stage keeps, and the order. Each stage still writes its own
`docs/plans/auto-…` plan before building.

## Rules for all six

- **Fit, not bolt-on** (principles item 3). Every feature starts with a design and
  architecture stage (the `a` row): ADR, place in the information architecture and
  navigation, phone mockups light and dark with the `ui-design` skill. No code before it
  is merged. When a later stage no longer fits, update plan and ADR first.
- **Runtime stays read-only.** Network lookups (Open Food Facts), vision calls (menu photos)
  and LLM rewrites are ingest jobs in the Python strand, started by a person like the
  photo import (ADR 0011), with a reviewed draft where errors could go unseen. The runtime
  only compares stored flags with the profile (`VerdictRule`).
- **No medical promise.** Green still means "tolerable according to the list". Nothing
  here diagnoses, and nothing changes a person's settings without the person deciding
  (rejected.md, 2026-12-07 rows).
- **Same rating everywhere.** Products, menu dishes and rewritten recipes are rated by the
  same knowledge base and `VerdictRule` as recipes, with the same "why" (`FlaggedIngredient`).
  No second rating path.
- **Parallel first.** All six `a` stages are docs only and independent, so they can run at
  the same time (boost until 2026-12-10). Code stages wait for their `a` stage.

## 13 Product scanner in the shop

Scan a barcode, see per person whether the product fits. Makes the detection useful beyond
recipes and is the feature the market trip (ADR 0024) is missing.

- **Source:** Open Food Facts (ODbL, share-alike on the database, attribution required; a
  custom User-Agent naming the app is required, read limits apply; see
  [API docs](https://openfoodfacts.github.io/openfoodfacts-server/api/)). Ingredient text,
  allergens and "may contain" tags come from there. No shop scraping (rejected.md
  2026-12-07 stays).
- **Architecture:** a product is a small "recipe" with one line per ingredient of its
  ingredient list. An unknown barcode starts an ingest job (fetch, parse the ingredient
  text, flag with the knowledge base, store in a `products` table with `flags_json` and
  `flags_version`), exactly like a link import. Known barcodes are answered from the DB.
  The roles axis does not apply (every ingredient of a product is load-bearing: you cannot
  take it out), so a product is Green or Red, Yellow only when "small amounts are fine"
  (wish 7b) and the label order puts the ingredient late. The ADR decides how the label
  order maps to the amount class.
- **Scanning:** Safari still has no `BarcodeDetector`
  ([caniuse](https://caniuse.com/mdn-api_barcodedetector)); the PWA uses a WebAssembly
  reader (ZXing-based, MIT/Apache) as fallback and the native detector where present. The
  native app (18) scans with the OS camera later.
- **Where it lives:** in the trip and the shopping list ("Scan"), and as an app-icon
  shortcut; not a new tab. A scanned product can be ticked off a list line and remembered
  as "my product" (wish 11c shares that store).
- **Limits:** product data is crowd-sourced and can be stale. The answer always shows the
  data date, "check the label", and "unknown" when the ingredient list is missing; never
  Green on missing data.

## 14 Eating out

Photograph a menu; the app estimates each dish per person and prints an allergy card with
questions for the staff in the local language.

- **Allergy card first** (14b): needs no AI. Per person (or "Today for"), the card lists
  what must be avoided and the questions to ask ("Is there cream in the sauce?", "Is the
  fish fresh or thawed?"). Sentences are fixed, reviewed templates per language in a data
  file (not UI locale keys, ADR 0008 covers the UI only), filled from the profile at
  runtime. Languages start with the travel ones (de, en, es, fr, it, pt), each translation
  reviewed once; no machine translation at runtime. Show full screen, shareable as image.
- **Menu photo** (14c): ingest job with one vision call (like photo import, off without
  `ANTHROPIC_API_KEY`): dish names, described ingredients and the menu's language into a
  draft the person checks. Each dish is rated from its *likely* ingredients and is never
  better than "ask": the app marks dishes as "probably fine, ask about X" or "probably
  not", never Green. Typical hidden ingredients per dish type (stock, cream, aged cheese,
  wine in sauces) come from a small curated table in the knowledge base.
- **Where it lives:** one entry "Eating out" in the main navigation's overflow or the
  plan tab, decided in 14a; the card also from a person's settings.
- **Limits:** kitchens vary; the text says the estimate is a starting point for the
  conversation, not a promise.

## 15 Rewrite whole recipes

Instead of a substitute per line, a full compatible version with adjusted amounts, steps and
cooking times.

- **Deterministic first** (15b): substitutes already carry a ratio; amounts follow, and the
  steps text gets the substitute name where the original is named (string match on the
  ingredient line's name, safe cases only). Runs at runtime as plain text replacement over
  stored data, no LLM.
- **LLM rewrite at ingest** (15c): for a party's trait set, one call rewrites steps and
  cooking times where a substitute cooks differently (oat cream does not reduce like
  cream; lactose-free cheese melts differently). Stored as a variant of the recipe
  (`recipe_variants`, keyed by recipe and trait set), rated again by the same pipeline,
  shown only after the household reviews it once. Never at runtime.
- **Where it lives:** on the recipe page as a switch "Original · Adapted for …", which the
  cooking mode, print, share and shopping list follow. No second recipe in the list.
- **Limits:** the original stays one tap away; the variant names every change it made.

## 16 Learn personal thresholds

From the diary and "Tolerated it?", the app notices what a person tolerates in small
amounts, without a diagnosis.

- **Counting, not inference** (rejected.md: no diagnosis, no LLM over the diary). The rule:
  when a person marked meals with a flagged ingredient (or trait) of amount class `small`
  as tolerated at least N times and never as not tolerated within the same window, the
  person sees a suggestion: "You tolerated small amounts of parmesan 5 times. Count small
  amounts as fine?" Nothing changes until the person says yes; undo anytime.
- **Builds on** wish 7b (`trait-dose`: amount class per flag and the "small amounts are
  fine" switch) and the existing learning from "not tolerated" (#79) and own tolerance
  (#70). It widens the switch from traits to single ingredients.
- **Where it lives:** the suggestion appears in the diary's hints (ADR 0025), the setting
  in the person's tolerance section. No new place.
- **Limits:** text says "your notes suggest", with the doctor note from the diary.

## 17 Several households and sharing

Family and friends get their own households and share vetted recipes. The step towards a
public app.

- **ADR first** (17a): household as the tenant boundary. ADR 0027 already planned
  `households/<id>/` with the same file names; the recipe DB stays shared (recipes are
  global, verdicts are per person), everything personal stays in the household folder.
  Accounts (ADR 0015) belong to exactly one household; invitations by link plus passkey.
  Isolation is tested: no request reads another household's folder (architecture test).
  The architecture review's open household-store risk is closed here.
- **Sharing vetted recipes** (17e): a household sends a recipe with its own notes, photos
  and "tolerated" marks to another household by account, not by a public link
  (`share-recipe-link` stays rejected: no unauthenticated page, no republishing). The
  receiver gets a copy in their household.
- **Public readiness** (17f): disclaimer mandatory, privacy text for third parties,
  sign-up limits and abuse handling, data deletion per household, cost check on the one
  Fly machine (cost brake stays; more machines only with Marvin).
- **Limits:** no social feed, no public profiles.

## 18 Native app

Widgets, barcode camera, Apple Health directly and an Apple Watch for the cooking mode.

- ADR 0018's criteria are met by now: scanner (13), widgets, Apple Health (wish 12h),
  timers on the lock screen.
- **ADR first** (18a, docs only): Capacitor wrapper around the existing web app vs. .NET
  MAUI Blazor Hybrid (ADR 0004), what each needs (API, offline, passkeys in a web view),
  the Watch question (no cross-platform watchOS path: a small Swift companion just for
  cooking steps and timers would be a narrow exception to the rejected "separate Swift
  apps" line, decided in the ADR), and the release path next to Fly.
- **Needs Marvin:** Apple developer account (99 USD per year) and, for Android, Google Play
  (25 USD once). Only 18a runs before that decision.
- **Stages after the decision:** API for the app's data, iOS shell with native scanner,
  widgets (shopping list, today's dish), HealthKit write for the diary's nutrition, Watch
  companion for the cooking mode.

## Order and dependencies

| Stage | Depends on | Parallel with |
|---|---|---|
| 13a, 14a, 15a, 16a, 17a, 18a | – | each other |
| 13b–13e | 13a; 13d also wish 7b | 14, 15, 17 |
| 14b | 14a | 13, 15 |
| 14c, 14d | 14b | |
| 15b | 15a | |
| 15c, 15d | 15b | |
| 16b, 16c | 16a, wish 7b | |
| 17b–17f | 17a, in order | |
| 18b–18e | 18a and Marvin's account decision | |
