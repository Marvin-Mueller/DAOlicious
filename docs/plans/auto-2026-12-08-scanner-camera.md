# Plan: scan in the shop (wish 13c)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), wish 13c in
`docs/automation/ideas.md`. Design: [scanner design plan](auto-2026-12-08-scanner-design.md),
[ADR 0032](../adr/0032-products-as-one-line-per-ingredient-recipes.md) (addendum for this
stage). Stacked on 13b (`auto/scanner-ingest`), which fetches, rates and stores products.

## Problem and benefit

13b can store a rated product, but nobody can ask for one yet. In the shop the question is
"can we take this jar": this stage gives the answer at the shelf, for the people of
"Today for", with the same "why" rows as a recipe, and never a green light on data the app
does not understand.

## Alternatives considered

- **A page of its own (`/produkt/<code>`)**: a second place for the same answer and a page
  change at the shelf; the design plan puts the check in a sheet on the shopping list.
- **A JSON endpoint and a client-rendered card**: a second rendering path next to Blazor SSR;
  the sheet re-renders in place like every other sheet (enhanced form post, `data-open`,
  `data-autorefresh` for the running job).
- **The `barcode-detector` polyfill (ADR 0032 item 8)**: an extra layer over the same
  ZXing reader; the reader's own small IIFE build is used directly (ADR addendum).

## Fit

1. **Flow and navigation.** On `/einkauf`, a quiet "Produkt prüfen" button right below the add
   form opens a bottom sheet; the fifth app-icon shortcut opens `/einkauf?scan=1`. No tab,
   no header button, no page (design plan, section "Fit").
2. **Concepts.** The answer reuses `VerdictRule` (every product line is load-bearing), the
   "why" rows (`.why`, `FlagText.Reason`), per-person badges (`.people`) and "Today for"
   (`AudienceResolver`). Unknown barcodes run as a job in the existing import queue
   (`ImportJobKind.Product`); "Auf die Liste" posts to the existing own-entry endpoint.
3. **Design system.** Sheet, verdict panel, notices and progress are existing parts. New: the
   camera viewport `.scan-view` (`css/scanner.css`), added to the design catalogue (`/design`)
   and `docs/design/README.md`, with two tokens for content on a camera image
   (`--color-media`, `--color-on-media`, the same in both modes).
4. **Code architecture.** Domain: pure `ProductAnswer` and `Gtin`. Data: `IProductQuery`
   (`SqliteProductQuery`) and `ProductEvaluation`. Web: `Shopping/ProductEndpoints.cs` (one
   form post), `Components/UI/ProductScanSheet.razor` + `ProductScanAnswer.razor`,
   `js/scanner.js`; `ShoppingListPage` gets the button, the sheet and its query parameters;
   `Program.cs` one registration and one `Map…` call. The runtime reads only the stored row;
   the network call stays in the Python job.

Nothing existing moves or is removed.

## Design

- **Steps from the address** (`?scan=`): `1` = camera and number field; digits = that
  product. `job=<id>` follows a running lookup, `falsch=` shows a wrong number back,
  `warte=1` asks to wait (limit). Closing the sheet removes these from the address.
- **Answer** (`ProductAnswer.For`): state not `ok` or no lines → "not sure"; a problem for
  someone → its light (Red, Yellow only later through small amounts, 13d), even with
  unknown lines; otherwise any unknown line → "not sure" with the lines named; else Green.
  A compound line whose bracketed lines are all known is not missing. Traces of an avoided
  trait show as their own line and never change the light.
- **Endpoint**: valid GS1 check digit (8, 12, 13, 14 digits, normalised like the ingest);
  stored and fresh → answer; unknown → enqueue one job per barcode; older than 30 days →
  answer at once and refresh in the background; at most 30 product jobs per minute.
- **Client**: native `BarcodeDetector` (EAN-13, EAN-8, UPC-A, UPC-E) else the self-hosted
  ZXing reader, loaded on first open; a frame every 150 ms; UPC-E expanded to UPC-A; torch
  button only when the camera offers it; the stream stops on close, on a hit and when the
  page hides. No camera → only the number field with a hint; offline → a hint.
- **Security**: form post with antiforgery; `Permissions-Policy: camera=(self)`; report-only
  CSP gains `'wasm-unsafe-eval'` (WebAssembly only, no eval).

## Test strategy

- Domain: `ProductAnswerTests` (green, red, red beats unknown, compound contents, every
  non-ok state, traces, groups), `GtinTests` (same cases as the ingest).
- Data: the contract test reads a product row and evaluates it.
- Web: `ProductEndpointsTests` (stored, unknown → one job, refresh, wrong number, limit),
  manifest and security header tests updated.
- E2E (phone): number field → red answer with reason and source → next product → green →
  not sure → wrong number → close clears the address; shortcut opens the sheet; unknown
  barcode ends in "not found" or "lookup failed", never blank; the vendored reader loads and
  runs without CSP violations.
- Demo DB: three hand-written products with in-store barcodes (`ingest/sample_products`).

## Risks

- The knowledge base still lacks neutral basics and additives (13b, idea `product-basics-kb`),
  so many real products answer "not sure" until that stage lands. That is the honest answer.
- Decoding quality in poor light differs by phone; typing the number always works.
- A stored product keeps its rating after a rules update until its 30-day refresh (ADR
  addendum); re-rating stored products is an idea for later.

## Acceptance criteria

- The sheet opens from the button and from the shortcut; typing a demo barcode shows the
  answer for "Today for" in the same sheet, with the reason and the data date.
- Never Green when a line is unknown or the list is missing; Red wins over unknown lines.
- An unknown barcode shows a calm progress state and ends in an answer or a failure note.
- The camera image never leaves the phone; no CDN is loaded; works light and dark, every
  text in all five UI languages.

## Out of scope

Small amounts (13d), ticking off a list line and "Mein Produkt" (13e), re-rating stored
products after a rules update, a scan history, product photos.
