# Cooking for us: a link for whoever invites the household

> How the feature works and why. What the page may show without sign-in is decided in
> [ADR 0092](../adr/0092-host-page-shows-health-data-by-link.md).

The reverse of [guests.md](guests.md): there guests tell the household what they cannot eat,
here the household tells a host.

## Making the link
"For your host" sits below the allergy card on `/eating-out`, because the card already says who
it is for. The sheet asks for the day of the meal, shows the link once and lists the links that
still work, with the day and the people, each with "End link". `host-guides.json` (`HostGuideStore`) keeps the token's hash,
the day and the person ids; at most ten links are open. It is in the backup, not in the
household's own export. Past links are deleted at the next change or start, links with a deleted
person when the next one is made. Open links can be ended from an empty card too.

Guests of a meal are never on a link: the guest form promises that only the inviting household sees
their answers. The sheet says so when a guest is on the card. A guest who asked to be kept and whom the
household confirmed is a person of the household from then on, so a link can be for them too.

## The page (`/host/{token}`)
In the host's browser language, top to bottom:

1. **Please leave out**: the allergy card's reviewed lines, merged for everybody, with "not even
   traces" where someone set it, then the household's own "not tolerated" words as typed, all of them: a word that is missing would read as fine.
2. **We don't like**: dislikes, apart from the list above, so nobody takes them for an allergy.
3. **What you can cook**: up to six mains, three starters and three desserts, favourites first.
   Each links to its source and lists what to change, with amount and product hint.
4. **While cooking**: the card's questions to a restaurant, turned into advice. The tip on buying fish
   goes when anyone eats no fish at all, not for "smoked fish".
5. **On labels in the shop**: the same block as under the card ([travel-packs.md](travel-packs.md)).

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
  rice") or at the start or end of a longer one ("Kokos" in "Kokosmilch"). That is wider than the
  verdict, on purpose: a dish too few does no harm here. Other names of a food are not known: with
  "Nudeln" not tolerated a dish with "Teigwaren" can still appear. The word itself always stands in
  the list on top.
- A line without a substitute says "Leave out", never "or use sparingly".
- A problem that cannot be matched to a line is still named.

The choice stays the same for every view of one link.

## The household behind the link
Nobody is signed in, so the token names the household (`HouseholdRegistry.OwnerOfHostLink`). The
page pins it to the request before it asks for any store.
