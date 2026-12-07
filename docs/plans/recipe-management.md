# Plan: recipe management

Status: in progress · Date: 2026-12-07 · Origin: Marvin's wish ("search, categories
etc. … editing function") and his wishes 1–5 in the backlog · Decision:
[ADR 0012](../adr/0012-own-details-and-search.md)

## Goal

Maintain your own collection as conveniently as in a good recipe app: find quickly,
organize, add your own notes, correct and clean up. Without overloading the list:
search at the top, rare things in the filter sheet, editing and deleting on the recipe page.

## Stages

| Stage | Content | Status |
|---|---|---|
| 1 | **Search** (title, ingredients, typos, umlauts), **filters** time and favorites, **sorting**, **favorites** (heart), own storage `recipe-extras.json` | in progress |
| 2 | **Categories/tags**: suggestion at import (schema.org `recipeCategory`/`keywords`, title words, fixed list of translatable categories), editable on the recipe page, own tags; filters category and diet (from the traits of ADR 0007); sorting "Newest" (first import date is kept on re-assess) | implemented; the diet filter (URL `ernaehrung=`, three values) checks the recipe's traits as written, without substitutes |
| 3 | **Notes** (own notes), **own photos** (downscaled in the browser, limit per image and recipe, folder next to the DB), **videos** as links (YouTube/Vimeo embedded without cookies, otherwise a link) | implemented (note #59, photos and videos) |
| 4 | **Delete with undo**: hidden immediately with „Rückgängig“ ("Undo"), final after a few days (row, image, own photos, shopping list) | implemented (ADR 0013, 7 days) |
| 5 | **Edit** (title, ingredients, steps, times) with the import's draft form ([ADR 0011](../adr/0011-import-sources-draft.md)); afterwards the ingest re-assesses, origin `edited`, „Alle neu bewerten“ ("Re-assess all") does not bring back the original | implemented (page `/recipe/<id>/bearbeiten`, „Neu bewerten“ from the source hidden for edited recipes) |

## Guidelines

- The architecture cut stays: assessment only in the ingest. Search and filters are comparisons.
- What the household adds survives every re-assessment (ADR 0012).
- Every feature has its place in the flow: finding on the list, everything about the recipe on
  the recipe page. No new menu item.
