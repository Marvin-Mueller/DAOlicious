# New finds: recipes the app found at night

The recipe list shows up to three recipes under "New finds" that nobody has brought in yet and
that suit the people of "Today for"; the idea of the day on the start page can be one too. Which portals are read, and why only those:
[ADR 0094](../adr/0094-discover-recipes-at-night.md).

1. **At night** (`DiscoverNightly`): from 03:00 local time, once a day, the job
   `ImportJobKind.Discover` runs `daolicious_ingest.discover`. If the machine slept, it runs when
   the machine next wakes, so new finds can appear a few minutes after the first visit of the day.
   A failed try is repeated after an hour, three tries a day. A night in which the portal gave
   nothing to read (forbidden, empty, no page could be read) counts as failed. The search gives way: an import, any
   other job somebody waits for and the re-rating after a homemade ingredient changed stop it at once, which counts
   as a failed try.
   One portal out of reach does not keep the others from being read; the next try asks only the
   ones that failed.
2. **What is read**: per portal robots.txt, the sitemap and at most six recipe pages, with the crawl
   delay between them. Migusto and Swissmilk only when the installation names them (`PrivatePortals`).
   `ingest_meta` remembers read pages (`discover_seen:`), the portal's highest number
   (`discover_newest:`) and the day it was done (`discover_day:`). Each page is rated and stored
   before the next one is asked for, so a stopped run keeps its finds, and the next try reads only
   what is left of the six. A refused page (401, 403) counts as one of the six and is never asked
   for again; after two refusals in a row the try ends.
3. **What is stored**: a row in `discoveries` ([data contract](../data-contract.md), version 20) for
   seven days, without the recipe's text.
4. **What is shown** (`NewFinds`): Green first, then "With changes"; within each what the party
   probably likes first ([learned taste](../plans/learned-taste.md)), then the newest. Left out: Red,
   unchecked, anything somebody dislikes, and recipes the household has (also in the trash). Finds
   rated in an older flags format are hidden, and those of a portal for private use the installation
   does not name (`PrivatePortals`). Not considered: who likes it mild, because the stored lines do not say whether one is hot. The roles come from the heuristic alone; the import after a
   tap may ask Claude and can end with another verdict. Nothing fits: no card.
5. **A tap** posts the find's id; the server takes the address from its own row, starts the normal
   import and opens the recipe.

Whether the search reached the portal: `discover` in [`/ops/status`](../automation/operations.md#reading-the-status-agents).
The demo household never shows finds: it has a database of its own, which the search does not write.

## From the web: a recipe by its name

Searching a dish on the recipe list, or typing its name on the add page (which leads there), shows up
to five recipes "From the web" (`WebRecipeSearch`, `WebRecipeHits`): below the household's own hits, or
first when there are none.

- **Source**: the names in Fooby's sitemap, stored each night (`web_recipes.py`, about 8,500).
  Migusto and Swissmilk give none: they are for private use only, and Migusto's addresses end in a
  number instead of the name (`Portal.names` in `discover.py`).
  Searching asks nobody anything. The first names arrive with the first nightly search.
  With `Daolicious:Ingest:DiscoverRecipes` off nothing is shown, also not names stored earlier; the names of
  a portal that no longer gives any are deleted by the next search.
- **Match**: like the household's own recipes (`RecipeSearch`: spellings, typos), plus words written
  apart ("Kürbislasagne"). The plain dish comes before its variations.
  Left out is what the household has; a recipe in its trash is offered, and the import brings it back.
- **Name**: read back from the address, so umlauts and lost accents are restored by rule and list; an
  address with letters nobody can guess is left out. The import takes the real title.
- **No traffic light**: nobody has read these recipes. A tap imports and rates one, like a find.
- **Picture**: a shelf of photo cards. The browser loads the small picture from the portal's own server
  (`WebRecipePicture`: the address follows from the recipe's number, so no page is read) and sends no
  referrer; the portal is named above the cards. Nothing is copied. Without a picture the card keeps
  the dish's first letter.
- Hidden with a filter (time, diet, ...), because a name says nothing about it.

Not done on purpose: no time and no traffic light before the import (each would need the recipe page,
and Fooby asks for 10 seconds between two), no "not interested" button (a find
leaves by itself after a week), no push.
