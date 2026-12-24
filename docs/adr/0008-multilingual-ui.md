# 0008. Multilingual UI: text catalog per language, dialects as a variant

- Status: accepted
- Date: 2026-12-07

## Context
The maintainer wants the app multilingual throughout: at least German, English and
Spanish, German additionally as Swiss Standard German and in the dialects
Züritüütsch and Bärndüütsch (option "Advanced"). So far all texts were in German
directly in Razor pages and C# code. Dialects have no .NET culture of their own, and
Swiss Standard German differs almost only in the ß. In addition, several
agents work on pages in parallel; every new line of text must be translatable without coordination.

## Decision
- **One text catalog per language** in `src/DAOlicious.Web/Locales/<code>.json`: flat
  objects `"Area.Key": "Text"`, placeholders `{0}`, `{1}` …, plurals as
  `Key.one` / `Key.other`. The files are embedded resources
  and are loaded once at startup into frozen dictionaries
  (`TextCatalog`). Runtime = reading a dictionary, no network, no AI: the runtime stays
  cheap and deterministic (ADR 0001).
- **Languages** (`UiLanguage`): `de` (Standard German, source, formats de-DE), `en`
  (en-GB), `es` (es-ES), `de-CH` (Swiss Standard German), `gsw-zh` (Züritüütsch),
  `gsw-be` (Bärndüütsch). Dialects use `<html lang="gsw-CH">` and Swiss formats.
- **Fallback chain:** `gsw-*` → `de-CH` → `de`; `en`, `es` → `de`. `de-CH` inherits `de`
  with ß → ss and overrides only genuinely Swiss terms in `de-CH.json`.
  `de`, `en`, `es`, `gsw-zh`, `gsw-be` must be complete.
- **Usage:** `@inject Texts T` (global in `_Imports.razor`), `@T["Key"]`,
  `@T["Key", arg]`, `@T.Plural("Key", n)`. Code outside the UI (import result,
  "Today for" label) returns `TextRef` (key + arguments), the UI renders
  it with `T.Text(...)`. Client-side JS reads its texts from the `data-text-*` attributes
  of the hidden element `#dao-texts` in the layout (`MainLayout.razor`).
- **Language choice:** cookie `dao-lang` via `/language?code=…` (Settings → Language,
  dialects under "Advanced"). Without a choice, `Accept-Language` decides; a Swiss
  browser gets Swiss Standard German, never a dialect automatically. Unknown → `de`.
  The middleware sets `CurrentCulture`, so numbers and dates follow the language.
- **CI gate** (`tests/DAOlicious.Web.Tests/LocalizationTests.cs`): same keys in
  all complete languages, same placeholders, every key used exists,
  every key is used, no visible text directly in Razor markup, no
  German string literals in C#. Exception: the internal page `/design`.

## Scope and order
1. All UI texts, traffic light and "Why?" texts, error messages, times (this step).
2. Knowledge base display names (ingredients, substitutes, notes), done 2026-12-07:
   `src/DAOlicious.Knowledge/data/names.json` (German display text → en, es, optionally
   de-CH with a Swiss term such as Rahm, Pouletschenkel). The ingest writes them per flag
   as `display_names`, `to_display_names`, `note_names` into `flags_json`; the app only
   selects. A test checks that every name from the knowledge base and SIGHI list has en and es.
   A note's plain-language versions sit in the same map under `de.Plain`, `en.Plain`, `es.Plain`.
3. In-app "What's new": entries with key and translation, as soon as the page
   exists. `CHANGELOG.md` in the repo stays German (convention in `CLAUDE.md`).
   (Superseded since the repo moved to English: `CHANGELOG.md` is English and the German
   text lives in `Locales/changelog/de.md`.)
4. Recipe contents (title, ingredient lines, steps), done 2026-12-07 at the maintainer's
   request: the Python ingest translates every recipe after saving it via Claude
   (`ingest/daolicious_ingest/translate_recipes.py`) into en and es and stores the result
   in the table `recipe_translations` (per line also `item` = what you buy, for the
   shopping list). Cost stays small: one request per recipe and language, answers in the
   cache `llm-translation-cache.sqlite`, unchanged recipes (same `source_hash`)
   are never sent again, time budget per run. Without `ANTHROPIC_API_KEY` or with
   `DAOLICIOUS_TRANSLATE=off` the text stays German. "Re-rate all" also translates
   all recipes that still lack something. The recipe page shows "Translated" and
   "Show original" (`?original=1`). Since 2026-12-07 (the maintainer's request) the dialects
   gsw-zh and gsw-be get their own recipe text too (written dialect, Swiss shopping
   terms such as Rahm or Rüebli, German units kept); the one-time backfill runs on
   every start until it is done, because a run that spends its time budget does not
   count as finished. Swiss Standard German (de-CH) shows the German original with ss
   instead of ß. Knowledge-base names in the dialects fall back to the de-CH names. The traffic light never depends on a translation: flags and roles stay
   German, the translation is display only.
- The browser extension runs on chefkoch.de and stays German for now.

## Consequences
- Every new visible line needs a key and texts in five files; the
  CI check says exactly which are missing. Agents translate themselves.
- Dialect texts are written by an AI. They follow the common spellings
  (Zurich: "nöd", "händ"; Bern: "nid", "hei", L-vocalization "aui", "viu"), but are
  without a native speaker review. At the maintainer's request the app shows no notice about this
  (2026-12-07); corrections come as a normal text change.
- Identifiers, routes and cookie values stay unchanged (e.g. `/profile`, `dao-fuer`).

## Rejected alternatives
- **resx + `IStringLocalizer`:** dialects and the ß derivation would need cultures of
  their own; resx is hard to read in a diff for agents.
- **Translate dialects at runtime via AI:** violates ADR 0001 (no AI at runtime).
- **Dialect automatically for Swiss browsers:** dialect is a matter of taste and harder
  to read; it stays a deliberate choice.
