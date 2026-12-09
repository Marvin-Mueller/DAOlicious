# Accuracy audits

How well the ingest detects what a recipe contains, measured on real recipes and repeated so
the numbers can be compared. Run by the idea agent as core source C1
([idea-finder.md](../automation/idea-finder.md)) and by the backlog row `accuracy-audit`.

## Method

1. Pick about 100 recipes from the supported portals, spread over courses and cuisines.
   Respect robots.txt and the portals' terms, rate-limit, and keep nothing third-party in the
   repository: no recipe texts, no images, only canonical names and counts.
2. Run them through the real ingest (parsing, canonical names, structural roles, histamine,
   lactose and trait matching) without writing to any production database.
3. Count per run:
   - lines without a canonical name (parser gaps);
   - canonical names the knowledge base does not know (no histamine, lactose or trait entry);
   - wrong canonical names (checked by hand on a sample of 50 lines);
   - flags that look wrong against the sources in `sources.md` (missed or false);
   - missed hidden ingredients (stock, pesto, spice mixes, ready-made products);
   - structural roles that look wrong (a defining line marked as garnish and the reverse).
4. Fix small knowledge-base gaps with a source in the same PR; enter the rest as core rows
   in [ideas.md](../automation/ideas.md).

## Results

| Date | Recipes | Lines | No canonical name | Unknown to the KB | Wrong name (sample) | Doubtful flags | Missed hidden | Notes |
|---|---|---|---|---|---|---|---|---|
| | | | | | | | | No audit yet |
