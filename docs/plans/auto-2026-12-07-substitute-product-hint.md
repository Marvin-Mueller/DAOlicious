# Product hints for substitutes

Status: built · Date: 2026-12-07 · Origin: automatic (backlog `substitute-product-hint`, idea from #76)

## Problem and benefit

The app says *what* to buy instead ("Kokosmilch (vollfett)", "Pflanzliche Margarine"), but
not what to look for on the shelf. That is where people go wrong: the coconut drink instead
of canned coconut milk, a margarine with whey in it, grape juice with sulphites. A short
hint per substitute closes that gap on the shopping list and on the recipe page.

## Alternatives considered

- **Brand names per substitute** ("Migros aha! Halbrahm"): ages fast and is chain-specific.
  Chain own-brand lines already exist per market (#76, `MarketHint`). Rejected for this step.
- **Hints in the Locales**: they belong to a substitute of the knowledge base, not to the UI,
  and would need a lookup at runtime. Rejected.
- **Free text in `note`**: `note` explains the swap (taste, what it solves); mixing in shopping
  advice would blur the "why?" view. A field of its own keeps both clear.

## Design

- `substitutions.json`: optional `"product"` (German, domain data) per entry. Every entry whose
  substitute is the same product in lactose-free form gets the shared chilled-dairy text (cream,
  crème fraîche, quark, cream cheese, schmand, sour cream, ricotta, cottage cheese, buttermilch,
  kefir, cheese) or the milk text (all milks); plus coconut milk, oil for searing, margarine and
  grape juice. Left out on purpose: lactose-free whey (rarely stocked, a shelf hint would
  mislead) and condensed milk (shelf product, not chilled). English and Spanish in `names.json`
  (test enforces coverage). The shared text is gender-neutral ("neben dem normalen Produkt").
- Label checks are no swap: neither the recipe page (`FlagText.HasSwap`) nor the shopping list
  (`ShoppingList.Apply`) shows a hint for them.
- Knowledge: `SubstitutionEntry.Product` → `Substitution.Product` (domain, init-only, display only,
  never part of the rating).
- Ingest CLI: `product` and `product_names` in each substitution of `flags_json`
  (`SubstitutionOutputDto`), left out when empty (`WhenWritingNull`), so substitutions without a
  hint are written exactly as before. Optional, so `flags_version` stays 4.
- Data: `SubstitutionDto.Product`/`ProductNames`, localized like `note`
  (`RecipeTranslations.Localize`). `ShoppingEntry.Hint` (stored with the entry, set only when
  the line was swapped), `ShoppingLine.Hints` (merged, no duplicates).
- Web: recipe page shows the hint under the substitute's note in the "why?" list; the shopping
  list shows it under the swap note of open lines. Icon `tag`, secondary text colour, own CSS
  file `wwwroot/css/product-hint.css`. Screen readers hear "When buying: …" (`Shopping.ProductHint`).

## Architecture

Ingest computes, runtime only reads (CLAUDE.md): the hint is copied from the knowledge base
into `flags_json` at scoring time; the app never looks it up. No new project, no new
dependency, no change of the verdict API (the extension ignores unknown fields).

## Existing data

Changing `substitutions.json` changes the rules fingerprint, so existing rows are re-rated
automatically on the first start after the deploy (ADR 0019) and pick the hints up. Lines
already on the shopping list keep no hint until the recipe is added again (stored entries).
Old rows and old shopping entries read the missing field as null.

## Tests

- Knowledge: `product` parsed, trimmed, blank = none; every hint has en and es.
- Ingest CLI: real knowledge base writes `product` + translations; no hint → nothing written.
- Data: read from `flags_json`, missing field → null, localized, carried onto the swapped
  shopping entry only, merged once.
- UI: phone screenshots light and dark of recipe page and shopping list.

## Acceptance criteria

- Coconut milk as a substitute shows "In der Dose mit mindestens 15 % Fett …" on the recipe page
  and under the swapped line on the shopping list; in English/Spanish translated.
- Substitutes without a hint look as before.

## Out of scope

- Hints for trait alternatives from `traits.json` (oat drink etc.); same field can follow there.
- Hints on the Bring! hand-over and in the share text.
