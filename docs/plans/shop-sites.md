# Chains' websites as a source of product data (research)

Status: research done, no code · Date: 2026-12-08 · Origin: Marvin's wish 11d
(`shop-sites-research`) · Builds on: [shopping-list.md](shopping-list.md) (research of 2026-12-07); feeds the
receipts and prices wishes 11a to 11c

## Question

Can DAOlicious fetch product names and current prices for the items on the shopping list
from the chains' own websites, within their terms and our rule "respect ToS and
robots.txt, rate-limit, keep a tool character" (`CLAUDE.md`)? Wish 11e (an ingest job that
fetches this data on a button press) is only built for chains marked **allowed and
stable** here.

This is a re-check per chain of the rejection of 2026-12-07 (live prices and availability,
`docs/product/rejected.md`). It does not reopen scraping against the terms.

## Method

- Official developer offers and public statements by the chains (forums, docs).
- The terms of use of the website and of the app, where they could be read.
- Open sources that could stand in: Open Food Facts and Open Prices.
- robots.txt could not be fetched from the research container (outbound requests to the
  shops were blocked, and the fetch tool refused pages whose robots.txt it could not
  read). It is not needed for the verdicts below: no chain offers an interface, so the
  terms decide. If a chain is ever cleared, its robots.txt is checked again before any
  code.
- Unofficial routes were looked at only to judge stability: community projects
  (for example the MCP server `swissgroceries-mcp`) read Migros, Coop, Aldi and Denner
  through **undocumented endpoints of the mobile apps**, found by intercepting app
  traffic, with guest tokens. That is not an offer by the chains, can break with any app
  update, and is exactly what our rule excludes. Paid scraper services (Apify, parse.bot)
  are the same thing with a bill attached.

## Verdict per chain

Three verdicts: **allowed and stable** (official interface or open data, terms allow our
use), **only with permission** (no interface, terms silent or ask for consent; would
need a written OK from the chain), **ruled out** (terms forbid it outright, or the site
does not hold the data we need).

| Chain | Official API or open data | Terms of the website/app | Product pages | Per-store availability | Verdict |
|---|---|---|---|---|---|
| Migros (CH) | None public. The product API exists (it feeds migros.ch, Migros Online and the app) but is internal; Migros staff answered in the Migipedia forum: "we are currently unable to grant access to our product data API", "this may change in the future". | Legal page could not be read from here. | Full assortment with prices online, rendered by a client app. | Only in the Migros app, no interface. | **Only with permission** (Migros says the door may open; ask once the app is public) |
| Coop (CH) | None. | Terms of the online supermarket: "Coop has the exclusive right to use all product descriptions, images, photographs, texts"; nothing on automated access. | Full assortment with prices online. | Stock per store only in the Coop app. | **Only with permission** |
| Denner (CH) | None. | Reproducing, transmitting or using the site's content for public or commercial purposes needs prior written consent; prices online are non-binding, the shop price applies. | Assortment and weekly offers online. | None. | **Only with permission** |
| Aldi Suisse (CH) | None. | Terms of use: the services may not be reproduced, may be used only for private purposes, and scripts that impair operation are forbidden; price and product data online are non-binding. | Assortment online. | None. | **Ruled out** (reproduction forbidden, private use only; the app is going public) |
| Lidl Switzerland | None. | Lidl Plus terms: private use only; nothing on the website's content. | Only current and upcoming weekly offers online (about 600 food and non-food items), no full grocery catalogue. | None. | **Ruled out** (the data for a normal shopping list is not online) |
| Volg (CH) | None. | No terms of use for the website found, only privacy and gift-card terms. | Weekly offers; no online shop with the full assortment found. | None. | **Only with permission** (and probably no usable data) |
| Spar (CH) | None. | No terms of use for the website found. | Offers; no online shop with the full assortment found. | None. | **Only with permission** (and probably no usable data) |
| Farmy (CH) | None. | No terms found that could be read from here. | Online shop with prices (organic and regional, delivery). | Not relevant (delivery only). | **Only with permission** |
| Edeka (DE) | None named; the terms mention "an interface provided by EDEKA for this" without naming one. | Content terms of edeka.de: automated access and web scraping, also of product, price and offer information, are "not permitted without EDEKA's prior express consent"; all rights for text and data mining are reserved, declared in machine-readable form. | Prices are regional per store. | None. | **Ruled out** (explicit ban, machine-readable TDM opt-out) |
| REWE (DE) | None public (only an affiliate programme; earlier research of 2026-12-07). | Terms of the website could not be read from here. | Full assortment with prices in the online shop, per delivery area. | Only per delivery area in the shop. | **Only with permission** |

**No chain is allowed and stable.** Five chains would need a written permission, three
are ruled out entirely (see `docs/product/rejected.md`).

## Open sources

| Source | What it gives | Terms | Fit |
|---|---|---|---|
| Open Food Facts | Product names, brands, barcodes, ingredients, allergens, nutrition; many Swiss products (Migros and Coop own brands included), contributed by volunteers. No shop prices. | Database ODbL, contents DbCL, images CC BY-SA. Read API without an account; custom User-Agent `AppName/Version (contact)` required; 15 product reads and 10 searches per minute per IP; bulk users use the CSV/JSONL dumps. | **Allowed and stable**, but it is a product catalogue, not a price source. Fits wish 11c (my product per ingredient: name and barcode), not 11e. |
| Open Prices (Open Food Facts) | Prices people photographed in shops, per product and location. | ODbL; reading needs no account for most endpoints, writing needs an Open Food Facts account and token. | **Allowed**, but sparse in Switzerland (2026-12-07 research); could at most add a "seen elsewhere" hint. Contributing our own paid prices back would be share-alike and a privacy question, so not by default. |

ODbL share-alike: a household that stores Open Food Facts names next to its own data
keeps that private; if DAOlicious ever **publishes** a database that mixes the two, that
database must be ODbL too. Keep Open Food Facts data in its own store with its source and
attribution.

## Consequences

- **Wish 11e (product data from cleared chains):** no chain is cleared, so 11e is dropped
  as the wish text says (row in `docs/product/rejected.md`). It comes back when a chain
  grants access or opens an interface; Migros said that may happen.
- **Prices stay household data:** paid prices by hand and from receipts (11a to 11c) are
  the price source. Receipts are the household's own data, so no chain terms apply to
  them.
- **Asking for permission** (Migros, Coop, Denner, Farmy, REWE) would mean contacting the
  chains under Marvin's name. It only makes sense once the app is public; it is listed as
  an idea for later, not done by the automation.
- **Open Food Facts** is the one clean source of product names and barcodes. A later wish
  could use it for 11c (look up a product by barcode or name when the household sets
  "my product"), as an ingest-side lookup with the User-Agent and rate limits above,
  never at runtime.

## Sources

- Migipedia forum, "Is there an API for Migros product data?":
  https://migipedia.migros.ch/en/forum/migipedia/is-there-an-api-for-migros-product-data
- Liip, "All Migros products on one interface" (internal product API):
  https://liip.ch/en/blog/all-migros-products-on-one-interface
- Coop online supermarket terms: https://www.coop.ch/en/terms-condition.html
- Denner legal notes: https://www.denner.ch/de/rechtliche-hinweise
- Aldi Suisse terms of use: https://aldi-suisse.ch/de/informationen/nutzungsbedingungen.html
- Lidl Plus terms (CH): https://www.lidl.ch/c/de-CH/nutzungsbedingungen-lidl-plus/s10088279
- Edeka content terms: https://verbund.edeka/impressum/nutzungsbedingungen-fuer-inhalte-der-verbundedeka/
  and https://edeka.de/services/edeka-app/fragen-und-antworten/nutzungsbedingungen.jsp
- Community project using undocumented app endpoints (stability only):
  https://github.com/mipater/swissgroceries-mcp
- Open Food Facts API: https://openfoodfacts.github.io/documentation/docs/Product-Opener/api/
  and conditions: https://forum.openfoodfacts.org/t/conditions-to-use-the-open-food-facts-api/443
- Open Prices API: https://openfoodfacts.github.io/open-prices/guides/API/
