# 0090. What a food overview may show of the histamine list

- Status: accepted
- Date: 2026-12-24

## Context
"What can I eat?" lists foods per person, sorted into fine, depends and better not. The
histamine part comes from the SIGHI list, which is not in the public domain (ADR 0016): its
authors allow passing on unaltered copies and showing the information to one's closest family,
commercial use needs their written permission. Until now the app only said something about the
ingredients of one recipe or about one name someone typed. A page that lists many foods with a
rating comes closer to a changed copy of the list.

## Decision
- The overview only holds **foods of the household's own recipes**, from the index of the
  ingredient check. A food that only a rating list knows never appears, also not as a filler for
  a household with few recipes.
- It shows the **conclusion for one person** (their settings and own experience applied) and one
  word per reason ("Histamin"), or what to do about it ("test carefully"). It never shows the list's level, its notes or how a food acts
  (high in histamine, releases it, blocks DAO); names are the recipes' own wording, not the
  list's entries.
- It is a page **behind sign-in**. No export, print view, share link or API route gives the
  overview out.
- **Before strangers can use the app**, the histamine part needs the written permission of the
  list's authors or has to go ([public-readiness.md](../plans/public-readiness.md)).

## Consequences
- The overview grows with the recipes; a new household sees little at first.
- A starter list of everyday foods needs that permission or histamine values of our own source.

## Rejected alternatives
- **The whole list, per person:** the most useful on day one, but a changed copy of it.
- **A curated starter list rated by the list:** the same, only smaller.
- **Without histamine:** nothing to settle, but it would leave out what the app knows best.
