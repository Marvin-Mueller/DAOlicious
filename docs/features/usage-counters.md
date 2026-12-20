# Usage counters

Which pages and actions people actually use, so that features nobody uses can be merged,
hidden or dropped on evidence instead of guesses (audit 2026-12-19, chapter 2).

## What is counted

- Every request a **route** answers successfully (2xx, or any redirect after a form post
  except one to sign-in, since the app's posts answer 302 as well as 303), by a person: page views (`GET /recipes/{id}`) and actions (`POST /week/plan`) alike.
- The key is the HTTP method and the **route template**, never the filled-in path, so no
  recipe id, token or name ends up in the counts. Per calendar month (UTC), 13 months kept.
- Not counted: static files, `/healthz`, `/ops/*`, Blazor internals (`/_…`), failures, redirects
  of page views, the sign-in, invite and not-found pages, anything sent with the agent key (ADR 0038), so
  the scheduled checks do not inflate the numbers, and prefetches (`Purpose: prefetch`,
  which the service worker sends when it stores pages for offline use, or `Sec-Purpose`).
- No household, account, person, cookie or IP: the counts are for the whole instance.

## Where it lives

- `UsageCounters` (`src/DAOlicious.Web/Operations/`), fed by the request-timing middleware.
- Stored in `ops/usage.json` on the data volume, written at most every 10 minutes and when
  the app stops; a lost or broken file only restarts the count.
- `/ops/status` → `usage.months[]` (`month`, `total`, `counts[]` of `key` and `count`, most
  used first) and `usage.neverUsed[]` (routes of the app no kept month counted; a page
  answering GET and POST is listed by its GET only).
- `/privacy` says so under "What is stored".

## Reading it

A route in `neverUsed` or far down the list for a whole quarter is a candidate for
merging into another page, hiding behind a feature area or dropping. Low numbers on a new
feature only mean it is new: compare months, not single days. The numbers are one input,
never a reason on their own; the maintainer's wishes stand.

## Rejected

- A third-party analytics service: health data context, cookies and consent banners.
- Counting in the browser: needs a script and a beacon, and the server already sees
  every page and action.
- Per household counts: not needed to judge a feature and would make the data personal.
