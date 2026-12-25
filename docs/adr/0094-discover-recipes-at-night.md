# 0094: New recipes are found at night, from portals that do not forbid it

- Status: accepted
- Date: 2026-12-24
- Feature: [features/discover.md](../features/discover.md)

## Context

The app only knows recipes somebody brought in. It should also find some by itself and show in
the morning what suits everybody. That is the first time the app visits a portal without a
person having pasted a link, so the bar is higher than for an import: what the portal's terms
say counts, not only its robots.txt.

## Which portals (terms read on 2026-12-24)

| Portal | Terms | Used |
|---|---|---|
| Fooby | Content may not be copied or used without permission, saving for private, non-commercial use is allowed; nothing on automated reading. robots.txt allows recipe pages and the sitemap, crawl delay 10 s | yes |
| Betty Bossi | Private use only; copying and linking need prior written consent | no, only with that consent |
| Chefkoch | Forbids automated reading and building own search services from it (clause 5.1) | no |
| GuteKueche (.at, .ch) | Collections and links need written consent | no |
| Migusto, Swissmilk | Terms could not be read or do not settle it | no |

A portal joins `PORTALS` in `discover.py` only after its terms were read and this table has its row.

## Decision

1. **A few pages a night.** At most six recipe pages, the portal's crawl delay (at least 10 s)
   between requests, no page twice. Newly published ones first, then a random draw.
   A page the portal refuses (401, 403) counts towards the six and is not asked for again
   either; two refusals in a row end the try.
2. **Nothing of the recipe is kept but what a link needs.** The table `discoveries` holds title,
   address, time and the rating; of the lines only canonical name and role. No line as written, no
   steps, no picture. Rows leave after seven days.
3. **A table of its own**, not recipes with a mark: every reader of `recipes` would otherwise have
   to know about recipes nobody has.
4. **Rated at ingest, compared at runtime** like every recipe (ADR 0001). A tap runs the normal
   import, which rates again with the rules of that day. The search rates with the heuristic only:
   the tie-breaker for borderline roles would send the portal's whole text to Claude and cost money
   every night, for recipes nobody asked for.
5. **In the import queue**, one job at a time (ADR 0003): the search never runs next to an import.
   It takes two minutes at best, several with a slow portal, so it gives way: a job somebody waits
   for stops it at once. Each page is stored when it is rated, and the next try goes on from there.
6. **The machine is not kept awake for it.** It sleeps without requests; a night it slept through
   is made up for when it next wakes.
7. **Off by default** (`Daolicious:Ingest:DiscoverRecipes`), on in `fly.toml`: whoever runs their
   own copy decides for themselves whether it visits a portal.

8. **The sitemap also answers a search by name** (added 2026-12-25). Whoever types "Lasagne" wants
   real recipes to pick from. Asking a portal's search while somebody types would be a request per
   letter, and search services cost money, need a key, or lead to portals whose terms forbid it. The
   sitemap is read every night anyway, so the names of all its recipes are kept in `web_recipes`
   (name, address, nothing else) and searched locally: no further request, no model, no cost. The names
   come from the addresses; the import after a tap reads the real title and rates the recipe. Until
   then nothing is said about who can eat it.
   The cards show the portal's own small picture, loaded by the browser from the portal's server
   with the portal named, never stored here. Fooby's terms (clause 5, read 2026-12-25) allow personal,
   non-commercial use only and ask for consent to any public display: right for a private household
   app behind a sign-in, **to be switched off or agreed with Coop before the app goes public**.
   The switch is the one of item 7: with it off, stored names are not shown and no picture is asked for.
   A portal taken out of `PORTALS` loses its names with the next search.

## Consequences

- One portal in German for now; titles stay German in every language.
- The terms can change: whoever adds a portal or hears of a change reads them again.
