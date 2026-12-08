---
kind: technical
---

## en
Product scanner, stage 13b: the ingest fetches one barcode from Open Food Facts (`daolicious_ingest.product_import`), splits the German ingredient list into load-bearing lines, rates them with the recipe scorer (no substitutes, unknown lines named, lactose-free claims recognised) and stores the row in the new `products` table (schema version 3). Nothing in the app reads it yet; the scan sheet follows in 13c.
