---
kind: technical
---

## en
Groundwork for "Our version" of a recipe (wish 43b, stage 1): schema 11 adds title, servings and nutrition values to `recipe_variants`; the ingest can store a household's own version next to the untouched original (`own_version.py`, rated like a recipe, changes from a line and step diff), keeps it when the original is re-imported and re-rates it with new rules; the app reads only the request household's own version and never takes it for an adapted view. No visible change yet.
