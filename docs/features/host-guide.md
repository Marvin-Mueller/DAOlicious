# Cooking for us: a link for whoever invites the household

> How the feature works and why. What the page may show without sign-in is decided in
> [ADR 0092](../adr/0092-host-page-shows-health-data-by-link.md).

The reverse of [guests.md](guests.md): there guests tell the household what they cannot eat,
here the household tells a host.

## Making the link
"For your host" sits below the allergy card on `/eating-out`, because the card already says who
it is for. The sheet asks for the day of the meal, shows the link once as a QR code and lists the links that
still work, with the day and the people, each with "End link". `host-guides.json` (`HostGuideStore`) keeps the token's hash,
the day and the person ids; at most ten links are open. It is in the backup, not in the
household's own export. Past links are deleted at the next change or start, links with a deleted
person when the next one is made. Open links can be ended from an empty card too.

Guests of a meal are never on a link: the guest form promises that only the inviting household sees
their answers. The sheet says so when a guest is on the card. A guest who asked to be kept and whom the
household confirmed is a person of the household from then on, so a link can be for them too.

## The page (`/host/{token}`)
Most hosts already have a plan, so the page is one field, "Does this suit?", and little to read.
Everything else is folded below it.

**The field** takes a food, a dish, an ingredient list, a whole recipe or a link. "Scan" next to it opens the
ways in of the app's own scan page (below). The answer is "Suits", "With changes"
with the change next to each line, or "Doesn't suit". It also says what must be very fresh and what
nobody checked. When someone may not even have traces of a food, that stands with every answer, so a
host who only uses the field does not miss it.

| Typed | Where the answer comes from (`HostCheck`) |
|---|---|
| a food the recipes know | the ingredient catalog, at once |
| part of a dish's title | up to three of the household's dishes with a web source |
| another single word | rated like a list; if a list only knows part of it, "we don't know that one" |
| other words ("Spaghetti Carbonara") | "we don't know that one, paste its ingredients": rating the name would only see the spaghetti |
| a link, also with a greeting beside it (beside two amounts or three foods the words count, not the page) | the page is read like at import, a social post like in a draft, then rated like a list |
| a whole recipe (a heading for the steps, numbered or short step sentences, or more than a list may hold) | read like a pasted text in a draft, then rated like a list |
| a photo or PDF | read like in a draft, then rated like a list |
| several lines, commas or amounts | rated line by line by `daolicious_ingest.host_list` in the import queue, about two seconds |

A name alone never counts as fine: words that are a food and a dish ("Schnitzel", "Fondue") ask for
the ingredients too, unless the food itself is a problem. The dish's name on top of a list and headings
("Für die Sauce:") are rated as well, because they may be a food: one shows only when a list knows a
problem in it or an own word is in it. A heading that says what its lines are for ("Für die Nudeln")
is never "leave out" but "not checked" then, and what must be very fresh is named from headings too.
A list uses the same parse, role and score path as a draft but stores no recipe and asks no paid
service. Limits: 4,000 characters, 60 lines, 100 lists per link; too much is refused, never cut. A refused text stays
in the field to be shortened: it is kept and counted like a list, and never stands in the address. The
list is deleted after about two hours, at the next check or start; photos and PDFs as soon as they are read. The page keeps the typed list in
the field, so it can be corrected.
Without a way around it a single food is a "no", because there is no dish left to cook.

**Own words in another language:** "rice" is compared with the names of the household's ingredients in
every language, which come from the flags and the translations stored at import
(`IRecipeQuery.TranslatedIngredients`), and the German names found that way are looked for too
("Jasminreis"). When no recipe has the word as a food's whole name, the comparison may miss a food:
then the answer names the word and asks the host to look for it.

**Folded, in the host's browser language:**

- **Please leave out**: the allergy card's reviewed lines, merged for everybody, with "not even
  traces" where someone set it, then all of the household's own "not tolerated" words as typed, and
  apart from them the dislikes, so nobody takes them for an allergy.
- **Ideas for cooking**: up to six mains, three starters and three desserts, favourites first.
  Each links to its source and lists what to change, with amount and product hint.
- **Cooking tips**: the card's questions to a restaurant, turned into advice. The tip on buying fish
  goes when anyone eats no fish at all, not for "smoked fish".
- **On labels in the shop**: the same block as under the card ([travel-packs.md](travel-packs.md)).

### Scanning
`?scan=1` shows `ScanEntry` with `CheckAt`: camera, paste, photo or file, and the field. It opens by a tap,
because a page somebody was sent must not ask for the camera by itself. There is no preview to confirm
as in the app: nothing is added, so the answer follows at once. What was read stands in the field and
can be corrected. A QR code with a link only fills the field: a link may work once, so the host decides. A line that was hard to read shows as "not checked", beside its change if it has one, and the answer is never "Suits" then.
It belongs to the ingredient worded like it ("Milch" never to "Buttermilch"); when it could be several, it is listed unless
all of them are named. What was hard to read in the steps is left out only as a whole sentence: a single word may be a misread food.

**Limits on reading.** Photos, whole recipes and links can cost money (Claude reads and translates) and nobody
is signed in. So they have a limit of their own: 20 per link and 40 a day for the household over all links
(`HostGuideStore.MaxReadings`, `DraftStore.MaxHostReadingsPerDay`), apart from the household's own. When it
is reached, the page says so, and foods and lists still work. A page with more than 60 ingredients is refused like a list. Without a Claude key only links to recipe pages are read. A short recipe with its steps is then asked for without them.

**Sharing.** After the answer to a recipe with a title and steps the host can tap "Share the recipe with them",
once. Only then does the household get it: a web page is imported like any link; a photo or text
becomes a draft to check, because a misread line could hide an allergen. The round button tells them. Without the
tap it is deleted like a list, and so is the translation of a foreign page: it is kept in the list's own folder, never in the shared
cache, so a page the host shares is translated once more.

A product's barcode is not looked up here; a photo of the ingredients on the package works.

## Which dishes
`HostGuide` compares stored flags with the settings of the people (ADR 0001). It is stricter than
the household's own lists, because the host cooks from the source and does not know the app:

- The **original** is judged, not the household's own version. Texts edited in place and recipes
  without a web source are left out.
- Recipes with a line the household makes itself are left out: the host would use the bought one.
- No line that no list knows, nothing hot when someone likes it mild, no old rating, at most four
  changes.
- No own word (disliked or not tolerated) in the title, in an ingredient as stored or as printed, in a
  substitute or in the product named for it. `OwnWords` compares in every language of the app, splits
  lists typed as one entry ("rice and pasta") and finds a word next to others ("rice" in "basmati
  rice") or anywhere in a longer one ("Kirsche" in "Sauerkirschen", "Nüsse" in "Walnusskerne").
  "Ei" is too short for that, so its words are listed; "Reis" is not found in "Preiselbeeren". That is wider than the
  verdict, on purpose: a dish too few does no harm here. Other names of a food are not known: with
  "Nudeln" not tolerated a dish with "Teigwaren" can still appear, and with "Rindfleisch" one with
  "Rinderhackfleisch". The word itself always stands in the list.
- A line without a substitute says "Leave out", as everywhere in the app.
- A problem that cannot be matched to a line is still named.

The choice stays the same for every view of one link.

## The household behind the link
Nobody is signed in, so the token names the household (`HouseholdRegistry.OwnerOfHostLink`). The
page pins it to the request before it asks for any store.
