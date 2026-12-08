# Rejected ideas

What was deliberately **dropped entirely** (not just postponed), with reason and date.
Keep it short: one line per idea. Whoever rejects an idea adds it here and reports it to
Marvin. Marvin can reopen any line; then delete the line and add the idea to
`docs/automation/ideas.md` (the idea agent scores it). Postponed ideas live there, not here.

| Date | Idea | Why rejected |
|---|---|---|
| 2026-06-11 | Fetch the preparation steps live from the source | a network call at runtime breaks the architecture split; now stored at import |
| 2026-06-11 | Rate at runtime instead of at import | slow, costly, not deterministic with an LLM (ADR 0001) |
| 2026-06-11 | Everything in one language (only C# or only Python) | no equivalent recipe scraper in C#; a Python domain is less strictly typed (ADR 0002) |
| 2026-06-29 | Disclaimer bar on every page | unnecessary while private; becomes mandatory once the app is public |
| 2026-06-29 | Toolbar button for the extension | the traffic light shows directly on chefkoch.de, settings sync automatically |
| 2026-12-06 | Hosting on GitHub Pages | cannot run a .NET server with a database |
| 2026-12-06 | Hosting on Render Free | sleeps after 15 minutes and loses imported recipes on every restart |
| 2026-12-06 | Deploy via the Fly GitHub integration | deploy runs through GitHub Actions with an app token: secrets, cost cap and smoke test are versioned in the repo |
| 2026-12-06 | Org-wide Fly token | an app token is enough and can only change this app |
| 2026-12-06 | Several machines, autoscaling, managed DB | cost without benefit for two users (ADR 0003) |
| 2026-12-07 | Move the UI into a Razor Class Library now | gives no reuse on its own, because the pages render on the server and read SQLite directly; only when native apps actually need it (ADR 0004) |
| 2026-12-07 | Live prices and availability per store (Migros, Coop, Denner, Aldi, Lidl, Edeka, REWE) | no public API; scraping the shops breaks their terms and can break at any time |
| 2026-12-07 | Send the shopping list straight into the Migros, Coop, Edeka or REWE app or basket | no external import API; hand-over to Bring! and sharing as text instead. Re-checked 2026-12-07 for the Migros app: products are added one by one via search or favourites, no deeplink, no import, no pasting of several lines; Migros lists can only be shared with other Migros app users |
| 2026-12-07 | "Re-rate all" button (list hint and settings) | ratings follow every update on their own after the app starts (`ReevaluateOnStartup`); fetching every page again only costs time and requests. A single recipe can still be fetched again with the quiet "Re-rate" next to "Original" (also when its automatic update failed). Admins can still run `import_recipes --refresh-all` from the command line |
| 2026-12-07 | "Re-rate" as a prominent button on every recipe page | nothing to do there when the rating is current; it is prominent only in the "old rating" notice and otherwise sits quietly next to "Original" |
| 2026-12-08 | "Re-rate" on the recipe page (quiet next to "Original" and in the "old rating" notice) | the automatic re-rating after every update covers every recipe, also old ones without full flags; a row it cannot re-rate is reported to ops and retried after the next rule change. Fetching a single page again changes nothing about the rules and only cost a tap and a request. Importing the same address again still refreshes a recipe; admins keep `import_recipes --refresh-all` |
| 2026-12-07 | Passwords per person, one-time codes by app (TOTP) or SMS as sign-in | a passkey already is two factors (device plus Face ID, fingerprint or PIN) and cannot be phished; passwords and codes would only add attack surface and support (ADR 0015) |
| 2026-12-07 | Sign-in by e-mail link | needs a mail service (account, cost) and is weaker than a passkey; recovery runs via a second passkey, a new link from the household or the machine command (ADR 0015) |
| 2026-12-07 | Whole selectable designs (themes beyond light/dark) | every new feature would have to look right and be checked in every design; a few selectable accent colors give the personal touch for a fraction of the cost (`docs/design/README.md`, "Accent colors") |
| 2026-12-07 | Paprika red as an accent color | next to the traffic light's „Passt nicht“ it reads as a warning; the traffic-light colors carry meaning and stay unique |
| 2026-12-07 | Product hint per substitute (`substitute-product-hint`) | the per-chain shelf hints ("aha!", "Free From") and the substitute's own name already say what to buy; concrete products would go stale and need a flags schema change plus re-rating for little gain. Reversed: built after all in #98 |
| 2026-12-07 | Diagnosing an intolerance or showing a "likelihood of histamine intolerance" | a medical promise the app cannot keep: even doctors have no reliable single test; the food diary gives hints and a report for the doctor instead (ADR 0025) |
| 2026-12-07 | LLM summary of the food diary | cost at runtime, breaks the runtime rule (ADR 0001) and reads like a diagnosis; plain counting is enough and explainable (ADR 0025) |
| 2026-12-07 | Public read-only link to a recipe (`share-recipe-link`) | "Share recipe" already sends the adapted recipe as text (traffic light for the party, substitutes, steps, source) to any app, so receivers without an account have it; a link would add an unauthenticated page, a tenth household store, and would republish third-party recipe texts on the open web |
| 2026-12-08 | Look up scanned products live at runtime (Open Food Facts call per scan in the page) | breaks the runtime rule (ADR 0001) and fails offline in the shop; an unknown barcode starts an ingest job instead, known ones come from the DB (`docs/plans/big-directions.md`) |
| 2026-12-08 | Raise a person's thresholds automatically from the diary | reads like a diagnosis and changes ratings behind the person's back; the app only suggests, the person decides (`docs/plans/big-directions.md`, wish 16) |
| 2026-12-08 | Green for restaurant dishes from a menu photo | a menu does not list everything a kitchen uses; dishes are at best "probably fine, ask about X" (`docs/plans/big-directions.md`, wish 14) |
| 2026-12-08 | Direct sync with MyFitnessPal, Yazio, FDDB, Cronometer or Lose It! | none of them offers a public API to write data; unofficial APIs or scraping break their terms and can stop any day. A CSV export of the diary nutrients and Apple Health via a Shortcut instead (`docs/knowledge-base/nutrition.md`) |
| 2026-12-08 | Sync with Fitbit | the Fitbit Web API was switched off on 2026-11-02; its successor, the Google Health API, needs a restricted-scope security review and does not list nutrition writes yet |
| 2026-12-08 | Health Star Rating and NOVA as selectable scores | Health Star Rating is the same nutrient idea as Nutri-Score but unknown in Switzerland and Germany, so it would only add a second, differing grade; NOVA rates processing and puts almost every dish cooked from basic foods in the same group. Nutri-Score and the "optimal plate" instead |
| 2026-12-08 | The official Nutri-Score logo on recipes | the logo is registered per brand for packaged products; recipes show an own letter badge "calculated with the Nutri-Score method" |
| 2026-12-08 | Product data from Aldi Suisse's website | its terms forbid reproducing the services and allow private use only; no interface (`docs/product/shop-sites-research.md`) |
| 2026-12-08 | Product data from Lidl Switzerland's website | the site holds only weekly offers, no full grocery catalogue, and there is no interface (`docs/product/shop-sites-research.md`) |
| 2026-12-08 | Product data from Edeka's website | its terms forbid automated access to product, price and offer data without consent and reserve text and data mining in machine-readable form (`docs/product/shop-sites-research.md`) |
| 2026-12-08 | Product data from the chains' websites (wish 11e, `shop-sites-import`) | the check of 2026-12-08 clears no chain: none offers an interface, five would need a written permission, three are ruled out; prices stay household data from receipts and by hand. Reopen when a chain grants access (`docs/product/shop-sites-research.md`) |
| 2026-12-08 | Read-only link to the diary report for a doctor (expiring, revocable, view log; first version of wish 29b) | it would be the first page without sign-in that shows health data; links travel further than documents (forwarding, practice systems, mail scanners that open every link and would fill the view log), revoking cannot undo a saved copy, and a dated PDF fits a medical record better. The person hands over the report as a document and chooses what goes in instead ([features/doctor-report.md](../features/doctor-report.md)) |
