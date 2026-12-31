# 0092. A page without sign-in may show health data, for a host and for one day

- Status: accepted
- Date: 2026-12-24
- Relates to: [ADR 0033](0033-eating-out.md) (allergy card),
  [ADR 0036](0036-households-as-tenants.md) (link tokens name the household),
  [features/guests.md](../features/guests.md)

## Context
Whoever invites the household needs to know what its members do not tolerate, what to cook
and what to buy. Until now no page without sign-in showed health data. A link to the diary
report was rejected for that reason (2026-12-08, [rejected.md](../product/rejected.md)): links
get forwarded, mail scanners open them, and ending a link does not undo a saved copy. A public
recipe link was rejected (2026-12-07) because it would republish third-party recipe texts.

The host's case differs in three ways. The content is what the household tells a host anyway.
It is needed for a few days, not as a record. And a photo of the card cannot carry dishes,
links and shopping words.

## Decision
`/host/{token}` is the only page without sign-in that shows health data, within these limits:

1. **Nobody is named and nobody is told apart.** The needs of the chosen people are merged into
   one list. No names, no number of people, no diary, no severity per person. The page title and
   the link preview say nothing about health.
2. **Short life.** The link works until the end of the day of the meal, at most 60 days ahead.
   Anyone in the household ends it earlier; ending deletes it.
3. **Only the hash is stored,** with the day and the person ids. The clear link is shown once.
   An unknown, ended and past link answer alike.
4. **Read live and closed on doubt.** The page reads the people when it is opened, so a new
   allergy shows at once. If one of them was deleted, the page closes.
5. **Dishes are links.** A title, the time, the website and our own changes; never the recipe's
   text or photo.
6. **No trace.** `no-store`, `noindex`, `no-referrer`, no view log.
7. **Household members only.** A guest of a meal answered for this household alone and is never on a
   link.
8. **The host can have a plan checked, nothing is kept unasked.** The page checks a food, a dish, an
   ingredient list, a recipe, a link or a photo. A list is rated by our own rules in a local process, at
   most 100 per link and 60 lines each. Reading a photo, a whole recipe or a link may use a paid
   service, so it has a limit of its own: 20 per link, 40 a day per household. All of it is deleted after
   about two hours (at the next check or start), photos right after reading.
9. **A recipe reaches the household only by the host's tap** on "Share the recipe with them", after the
   answer. What was read from a photo or text arrives as a draft to check.

The person who makes the link reads in the sheet what it shows and to whom.

## Consequences
- What a host has read or copied cannot be taken back. The sheet and the privacy page say so in
  plain words, and points 1 and 2 keep small what a leaked link gives away.
- Whoever has the link can ask about foods one by one and learn what the folded list says anyway,
  and which dishes with a web source the household has stored under a title.
- The rejected diary link stays rejected: it names a person and lasts as a record.
- A further page of this kind needs its own decision.
