# Changelog fragments

Every PR that changes something for users (or something technical worth noting) adds
**one new file** here instead of editing `CHANGELOG.md` and
`src/DAOlicious.Web/Locales/changelog/{de,es}.md`. Parallel PRs then never conflict on
the changelog (ADR 0023). Name the file after the change, e.g. `print-recipe.md`; a PR
with several user-visible changes adds several files.

```markdown
---
kind: new
tour: heute-fuer
---

## en
**Print a recipe**: On the recipe page, "Print or save as PDF" gives a clean page.

## de
**Rezept drucken**: Auf der Rezeptseite gibt „Drucken oder als PDF“ eine ruhige Seite.

## es
**Imprimir una receta**: En la página de la receta, «Imprimir o guardar como PDF» …
```

- `kind`: `new`, `improved`, `fixed` or `technical`. **New** items start with a short
  bold title (the "News" hint lists it). `technical` needs only `## en` and never shows
  in the app.
- `tour` (optional): the tour this item opens (see `docs/design/README.md`).
- `spot` (optional, e.g. `spot: /woche plan-fill`): a page and `data-tour` target that
  "Show me" highlights with the item's own text. Every `new` and `improved` item needs a
  `tour` or a `spot` (CI `EveryNewOrImprovedFragment_HasATourOrASpot`), so "Show me" always
  has something to walk through.
- The text may span several lines; it is joined into one item. The same rules as for
  `CHANGELOG.md` apply (one sentence or two, the app's own wording, the place in the app).

The app merges these files into the three changelogs when it starts, under the version
of the day the fragment reached `master` (the deploy writes `released.txt` from git;
before that, unmerged fragments count as today). Fragments stay here; older ones may be
folded into the changelog files in a separate PR now and then. CI checks the format
(`NewsTests`).
