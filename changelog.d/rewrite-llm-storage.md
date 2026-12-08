---
kind: technical
---

## en
Adapted recipes (wish 15c, stage 1): the recipe DB gets the table `recipe_variants` (schema version 4) for variants written once at ingest where a substitute cooks differently, an ingest job that writes, checks and rates one on request (`write_variant.py`, only with an API key), re-rating keeps them current, and the app can read them. Nothing shows in the app yet; the request button and the one-time review follow in the next stage.
