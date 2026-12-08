# Plan: product scanner, design and architecture (wish 13a)

Status: proposed · Date: 2026-12-08 · Origin: automatic (developer agent), wish 13a in
`docs/automation/ideas.md`, background in [`big-directions.md`](big-directions.md#13-product-scanner-in-the-shop)

Docs only. Decision record: [ADR 0032](../adr/0032-products-as-one-line-per-ingredient-recipes.md).
Stages 13b–13e build on it.

## Problem and benefit

In the shop the question is rarely "which recipe" but "can we take this jar, this bouillon,
this yoghurt". Today the household reads labels against the list in their heads. Scanning
the barcode and getting the same answer the app gives for recipes (per person of "Today for",
with the "why") makes the detection useful at the shelf, where mistakes are made. It is the
piece the market trip (ADR 0024) is missing.

## Alternatives considered

- **Type the product name and match it against the knowledge base:** answers "milk", not
  "this brand of milk with stabilisers"; the label is the information.
- **Photo of the ingredient list, read by Claude:** works for every product, but costs a call
  per product and needs a review step at the shelf. Kept as an idea for unknown barcodes
  (reuses the photo draft of ADR 0011), not as the main path.
- **Shop websites or apps as source:** ruled out by the chains' terms (rejected.md 2026-12-07,
  re-checked per chain in wish 11d).
- **Open Food Facts (chosen):** open data (ODbL), ingredient text in German for most Swiss and
  German products, barcode lookup without a key.

## Fit

1. **Flow and navigation.** Scanning happens while shopping, so it lives on the Shopping tab
   (`/einkauf`), directly below the add field: a quiet button "Produkt prüfen" with a barcode
   icon opens a bottom sheet. It is not in the add form itself, because checking a product is
   not adding a line; the result sheet then offers "Auf die Liste" (and, from 13e, ticks the
   matching line off). The app-icon shortcuts (`Pwa/AppManifest.Shortcuts`) get
   "Produkt prüfen" → `/einkauf?scan=1`, which opens the sheet right away; with five
   shortcuts that is the limit Android shows. No new tab (the tab bar is full), no header
   button (print and share are the page's tools for the list, not for products).
2. **Concepts.** A product is rated like a recipe: same knowledge base, same `VerdictRule`,
   same "why" rows (`FlagText`), every line load-bearing (ADR 0032). The answer follows
   "Today for" (`AudienceResolver`) like everything else. Fetching runs as an import job in the
   existing queue (`ImportJobKind.Product`) and its progress uses the same status polling as
   the link import. "Mein Produkt" (13e) shares the store of wish 11c instead of a second
   product memory. Nothing parallel is introduced; the only new data is the `products` table,
   which is ingest output like `recipes`.
3. **Design system.** Existing parts carry it: bottom sheet (`.sheet`), verdict panel and why
   rows (`.verdict-panel`, `.why`), `<Notice Kind="warn">` for "not sure", `progress.progress`
   for the lookup, `.btn--quiet` for the entry. New: the camera viewport (`.scan-view` with
   frame, hint and torch button). It goes into `css/scanner.css` and into the design catalogue
   (`/design`, `docs/design/README.md` building-block table) in stage 13c, so later camera
   uses (pantry scan, 20c) reuse it. Glossary: "Produkt prüfen", "Strichcode" (not "Barcode",
   "EAN"), "Etikett".
4. **Code architecture.** Python ingest fetches and flags (ADR 0001, 0002); the C# scorer flags
   lines as for recipes; `DAOlicious.Data` gets `IProductQuery` over the new table;
   `DAOlicious.Domain` gets the pure `ProductAnswer` rule that wraps `VerdictRule`; the web
   project gets one endpoint group (`Shopping/ProductEndpoints.cs`, look up / enqueue / status)
   and one component (`Components/UI/ProductScanSheet.razor`). `ShoppingListPage` gets two
   lines (button and sheet). Nothing squeezed into `Program.cs` beyond one `Map…` call.

Nothing existing moves or is removed.

## Design

Mock-ups on the real `/einkauf` page with demo data and real tokens, phone 390 px @2x,
light and dark (`scanner-design/` in the project files, not in the repo):
1. list with the "Produkt prüfen" entry below the add field;
2. camera sheet: viewport with frame, hint "Strichcode in den Rahmen halten", torch button
   only when the camera offers it, and "Oder Nummer eintippen" + "Prüfen" below;
3. lookup running: barcode, "Wird bei Open Food Facts gesucht …", progress;
4. result Red: name, brand, quantity, "Für <people>", verdict panel with why rows;
5. result Green: verdict panel, traces line, "Auf die Liste";
6. result unknown: warn notice "Nicht sicher bewertbar" naming what was not recognised.

Every result ends with "Daten: Open Food Facts, Stand <date>. Etikett prüfen, Rezepturen
ändern sich." and the primary button "Nächstes Produkt", which returns to the camera.
Self-critique applied: a barcode icon button next to "+" read as a second add button and
wrapped onto the department line; replaced by a labelled quiet button below the form. Open
for 13c: the traces sentence sits inside the green panel in the mock-up; it becomes its own
line above the panel, shown only when a trace names something a person avoids.

States:
- **No camera / denied / insecure context:** the sheet shows only the number field with a
  one-line hint ("Kamera nicht verfügbar. Tippe die Nummer unter dem Strichcode ein.").
- **Offline:** "Ohne Verbindung kann ich keine neuen Produkte nachschlagen." Known products
  still answer if the page is online again; nothing is queued.
- **Not found at Open Food Facts:** "Produkt nicht gefunden" + link "Bei Open Food Facts
  eintragen" (opens their site; we send nothing).
- **Invalid number:** check digit validated in the browser and on the server; "Diese Nummer
  stimmt nicht. Prüfe die Ziffern."
- **Several people in "Today for":** one panel with the strictest answer and per-person causes
  (`person-causes`, as on the recipe page).

## Architecture

- **Ingest (Python, `ingest/products.py`, 13b):** fetch one product (`/api/v2/product/<code>`
  with a `fields=` list), User-Agent `DAOlicious/<version> (+repository URL)`, 10 s timeout,
  retry once on 5xx, no retry on 404. Split `ingredients_text_de` along the label structure;
  prefer Open Food Facts' parsed `ingredients` tree for the structure and the declared
  `percent` values, ignore `percent_estimate`. Canonicalise with the existing name rules and
  hand lines to the C# scorer with role `Defining`, no substitute, servings 1. Write the row
  into `products` (contract change with `change-schema`, `schemaVersion` + 1).
- **Knowledge base (13b):** additives the SIGHI list rates (benzoates, sulphites, glutamate,
  colourings, …) by E number and German name, with sources; skill `maintain-knowledge-base`.
- **Runtime:** `IProductQuery.Find(barcode)` returns the stored product; `ProductAnswer.For`
  (pure) returns `Unknown(reason, missing)` or the `Evaluation` from `VerdictRule` per person;
  no network. A missing row → the endpoint enqueues the job and returns its id; the sheet
  polls the existing job status.
- **Client (`js/scanner.js`, 13c):** loaded with the page like every script, but it imports
  the decoder (`wwwroot/lib/barcode/`, native `BarcodeDetector` first) only on opening the
  sheet; `getUserMedia({ video: { facingMode: "environment" } })`, scans a frame every
  ~150 ms, stops the stream when the sheet closes or the page hides. The WebAssembly file
  is self-hosted (`locateFile` points at `/lib/barcode/`).
- **Security and limits:** endpoints behind the site login and antiforgery; the barcode is
  digits only (8, 12, 13 or 14) with a valid check digit; at most one job per barcode in the
  queue; a per-household rate limit of 30 lookups per minute protects Open Food Facts.

## Test strategy

- Domain: `ProductAnswer` (Green, Red, Unknown for each state, Red beats unknown lines,
  traces never change the light, groups take the strictest).
- Ingest: parsing of real-shaped Open Food Facts JSON fixtures (written by hand, no third-party
  texts), nested sub-ingredients, missing German text, declared percentages; HTTP mocked.
- Lactose-free claim (13b, ADR 0032 item 9): fixtures for a lactose-free milk recognised by
  the label, by the product name and by lactase in the list, each with lactose load `None`
  on the dairy line but `Milk` and the histamine flags unchanged (a lactose-free yoghurt stays
  Red for histamine-sensitive people); a regular milk keeps its lactose load.
- Contract: `test_db_contract.py` and `RecipeDbContractTests` cover the new table.
- E2E (phone): the sheet opens from the button and from `?scan=1`, typing a known demo barcode
  shows the answer, "Nächstes Produkt" returns to the input, camera denied falls back to
  the number field (Playwright without camera permission); demo DB seeds two products.
- a11y: the sheet in `sheets.spec.ts`; camera viewport has a label, torch button `aria-pressed`.

## Risks

- Data quality at Open Food Facts varies; Swiss own-brand products may be missing. The
  "unknown" state and the data date keep it honest; the label photo idea covers the gap later.
- iOS Safari has no `BarcodeDetector`; the WebAssembly reader is the fallback (about 1 MB once).
- Additive coverage decides how often answers are "unknown"; measured on the demo set in 13b
  (acceptance criterion below).

## Acceptance criteria (for the stages)

- A scan of a product with a complete German list answers within the time of one Open Food
  Facts call the first time and instantly afterwards.
- The answer is never Green when the list is missing, not German or has an unrecognised line.
- Additive coverage (13b): at least 90 % of the additive lines in the demo product set are
  recognised by the knowledge base, so most answers are a traffic light, not "unknown";
  the 13b PR reports the measured number.
- A lactose-free milk or yoghurt is not Red for lactose alone (claim recognised, ADR 0032 item 9).
- The camera image never leaves the phone; no third-party script or CDN is loaded.
- Works with the thumb on a phone, light and dark, every text in all UI languages.

## Out of scope

- Prices or availability per shop (wish 11), product photos, nutrition from products (wish 12
  uses recipes), scanning in the recipe list, a scan history.
