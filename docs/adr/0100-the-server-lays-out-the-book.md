# 0100. The server lays out the book for a printer (WeasyPrint)

- Status: accepted
- Date: 2026-12-25

## Context
A household wants its cookbook as a bound book. Book printers take a PDF with bleed, embedded fonts and a
fixed page count. The print dialog of a phone gives none of that: iOS sets its own margins, has no bleed,
and a browser cannot write page numbers into the contents. Everything else on paper stays with the print
dialog ([features/menu-booklet.md](../features/menu-booklet.md)).

## Decision
- The ingest lays the book out with WeasyPrint (BSD) in a background job, at low priority like other imports.
  The web app hands over the sheets of `/cookbook` as markup, and a list of the files they show.
- The layout reads only the files on that list and nothing from the network, so markup from an
  imported recipe cannot fetch anything.
- The app knows printers only as a list with links and dated prices. No account, no order through an API.

## Consequences
- The image gains Pango, HarfBuzz and two fonts for signs the app's own lack (10 MB of emoji). Chinese,
  Japanese and Korean print as empty boxes: neither font has them, and no recipe has needed them.
- A photo that takes more than 80 MB to decode (`MAX_DECODED_BYTES`: a PNG from 20 megapixels, a WebP
  from 5, a progressive JPEG from about 10) leaves its place empty, and the order page says how many are missing. A book with a photo just below that took 200 MB at its peak. Photos the household takes arrive with at most 1,600 pixels a side.
- A book of 56 recipes with four photos each took 160 MB and half a
  minute at its peak, which fits the 512 MB machine only because jobs run one at a time.
- Two style sheets draw the same sheets: `css/menu.css` for the browser, `book.css` for the book.
- Prices and conditions age. They live in one place, `BookPrinters`, with the day they were read.

## Rejected alternatives
- **A headless browser on the server:** over 300 MB of memory for one book.
- **The print dialog:** no bleed, no page numbers, different on every device.
- **A partner interface of a print service:** needs a contract and handles payment and addresses.
