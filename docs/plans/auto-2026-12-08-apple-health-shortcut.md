# Plan: Add a diary meal to Apple Health (wish 12h)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), Marvin's wish 12h,
[nutrition.md](nutrition.md), [ADR 0031](../adr/0031-nutrition-as-its-own-axis.md)

## Problem and benefit

Tracking people keep their nutrition in Apple Health. The diary already snapshots the
eaten serving's values (12f); typing them into Health again by hand is the gap.

## Alternatives considered

- **HealthKit directly**: impossible from a web app; needs the native app (ADR 0018, wish 18e
  replaces this Shortcut later).
- **A hosted iCloud Shortcut link**: easiest set-up, but it needs someone to build and share
  the Shortcut from an Apple account; listed under "Ideas for later" (optional config link).
- **A server endpoint the Shortcut fetches**: needs a token per device and a public endpoint;
  the URL hand-over needs neither and nothing leaves the phone through our server.
- **Show the button everywhere**: Android and desktop have no Apple Health; the button would
  only fail there. It is revealed on iPhone and iPad only.

## Fit

1. **Flow**: the send button sits on the meal row of the diary, next to the energy it hands over
   (the place 12f gave nutrition); no new page, tab or header button. The set-up lives in the
   existing help "Common questions" as one more answer; the diary links to it once, under
   the timeline, only on Apple devices.
2. **Concepts**: reuses the 12f snapshot (`DiaryEntry.Nutrition`), no second log and no
   new store or setting.
3. **Design system**: quiet small icon button (`btn--quiet btn--sm`, like the row's delete
   button), the existing `share` icon (arrow out of a box; the heart already means "favourite"), `hint` text and FAQ items; only a step list inside an
   FAQ answer is new (`faq__steps`, own CSS file).
4. **Architecture**: one small static class in the diary feature folder
   (`Web/Diary/AppleHealth.cs`) builds JSON and link from the stored snapshot at render time;
   runtime stays read-only, no network, no LLM. Domain untouched.

## Design

- `AppleHealth.Json(entry)`: date (local time with offset), name, energy kcal (whole),
  fat, saturates, carbohydrate, sugars, fibre, protein in g (one decimal), sodium in mg
  (salt × 400, EU 1169/2011 Annex I). Fixed English keys (`AppleHealth.Keys`), the Shortcut
  reads them by name in every language.
- `AppleHealth.ShortcutLink(entry)`: `shortcuts://run-shortcut?name=DAOlicious%20Health&input=text&text=<json>`.
- `DiaryPage`: send link per meal (own diary only) with values, `hidden data-apple-health`; hint paragraph
  with the set-up link (`/hilfe#health`).
- `js/apple-health.js`: reveals `[data-apple-health]` on iPhone/iPad (iPadOS = Mac UA with
  touch) and opens the help answer when reached via `#health`.
- `HelpAppleHealth.razor`: FAQ answer with four steps and the key list.

## Test strategy

Unit tests for JSON (rounding, sodium, keys, date) and link encoding; page test that the
diary renders the link; E2E on the phone with an iPhone user agent (button visible, link
decodes to the meal, hint opens the help answer) and without (nothing visible).

## Risks

- Shortcut action names differ slightly per iOS version and language; the help names them
  as iOS shows them in German/English/Spanish today.
- The Shortcut must be named exactly "DAOlicious Health"; a wrong name gives an iOS error
  ("shortcut not found"), the help says so in step 1.

## Acceptance criteria

On an iPhone, a logged recipe meal with values shows a send button; tapping it runs the Shortcut
with the meal's values; the help explains the one-time set-up in all five languages; nothing
shows on other devices.

## Out of scope

Native HealthKit and Health Connect (18e), a shared iCloud Shortcut link, free-text meals
(they carry no values).
