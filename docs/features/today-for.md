# "Today for" sets itself

> Who a day starts with, before anybody taps: the household, plus whoever the week plan or the habit brings.

The choice itself (people, groups, guests, 04:00 reset) is [ADR 0006](../adr/0006-today-for-and-groups.md). Without one the day used
to start with the default group, the signed-in person alone ([ADR 0015](../adr/0015-accounts-with-passkeys.md)) or everyone.
That fixed start stays the base. It is worked out at runtime from stored rows (`PartyStart`, pure, ADR 0001); nothing new is stored.

## Rules that must hold

- **Only adds.** "Today for" decides whose intolerances count. A wrong guess may add somebody, never drop somebody.
- **Fewer takes a tap.** When somebody of the table probably stays away, the start page asks beside the pill: "Ohne Robin?".
- **By hand wins**, until 04:00, whatever the plan says later.
- **It says why.** The sheet names who came along without a tap: "Mia: heute eingeplant" or "Mia: sonst meist dabei".

## Who joins

| Sign | Who |
|---|---|
| A meal of today is planned for them, whatever meal | everybody named, guests of that meal too |
| They ate along on three of the last four same weekdays | the household's people and visitors |
| They ate along on five of the last six days | the same |

- Only days and meals count at which somebody of the fixed start eats. Who shares the kitchen but not the
  table is not brought in.
- Once today's dinner is planned, the plan decides and the habit is silent.
- The past is the week plan (62 days) and, where a dish was cooked, whom it was cooked for (`cooked.json`, 30 days).

## Who is asked about

Somebody at the table whom a planned dinner leaves out; without any plan for today, somebody of the fixed start who
was missing on three of the last four same weekdays. Never all of them.

## Around it

- **Planning another day** uses that day's own start, so today's visitor is not planned in for the week.
  "Fill the week" and the proposal pick dishes that suit everybody who eats on one of the open evenings.
- **Stored pages.** While somebody joins within a week, a page kept on the device does not open on a later day
  (`X-DAO-Day-Choice`): it would rate for too few people.
- **Native app:** the same rule over the synced plan. It does not know whom a dish was cooked for in the end, and
  it does not ask "Ohne Robin?" yet.

## Limits

- Picking a dish from the list for another day still shows the verdicts for today's table; the week then shows
  that day's own.
- What was planned with somebody who joined by habit counts as habit again. Taking them off on two such days ends it.
- The browser extension keeps the fixed start.
