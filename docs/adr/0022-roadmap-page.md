# 0022. Roadmap page from the public repository, read anonymously at runtime

- Status: accepted
- Date: 2026-12-07

## Context
Agents plan, build, review and merge features on their own (docs/automation/). The maintainer
wants one glanceable place, without much text, that shows what is planned, what is being
built and what is live, on the phone. The facts live in three places: the backlog
(`docs/automation/ideas.md`), the open pull requests and the changelog. The app has no
GitHub token and must not get one. Every merge deploys, but a new draft pull request does
not, so a snapshot baked in at deploy time would miss most of "in progress".

Options considered: a GitHub Projects board (needs maintenance by every agent, project
settings partly blocked from cloud sessions, another place to look); a JSON snapshot
committed by a workflow (extra commits on master on every idea run and PR change); reading
the public repository from the app.

## Decision
1. **Page `/roadmap`** ("Entwicklung" / "Roadmap") in the app, linked from Settings →
   "Help and tours". Three columns: planned, in progress, live. Phones show one column
   at a time via a segmented control (links, no JS; "in progress" first); from 64rem all
   three sit side by side. Titles only, a tag where it matters ("Wish", "Needs a decision",
   "Being fixed"), the PR number as the link. Behind the same login as every other page;
   every signed-in person sees it, so the tags are worded for any reader, not for the maintainer.
2. **Planned**: Maintainer wishes, "Needs the maintainer" and every "Ready" idea by score from
   `ideas.md` on master (the eight best open, the rest folded behind "N more ideas",
   the maintainer's wish), read from `raw.githubusercontent.com`. Entries whose slug has an
   open PR on `auto/<slug>` count as in progress. Ideas carry a short bold title
   (rule in the header of `ideas.md`), which is all the page shows. Pull request titles
   are shown whole, shortened only past 80 characters.
3. **In progress**: open pull requests from the GitHub REST API, anonymously (the
   repository is public), status from the automation labels and the draft flag. Backlog
   runs (`auto/ideas-*`) are left out, and so is every pull request outside the trusted
   circle of `docs/automation/README.md` (head branch in this repository, author the maintainer or
   Dependabot): titles from forks or strangers never reach the household's app. Without an
   answer, the backlog's "In progress" list stands in.
4. **Live**: every titled "New" entry of the changelog that ships with the app
   (`NewsCatalog`, changelog files plus `changelog.d/` fragments), in the reader's
   language, grouped by the day it shipped ("Today", "Yesterday", then the date), newest
   first. The newest day is open, older days fold away with their count; the column count
   is the full number (`LiveList`). No fixed cap: on busy days 20+ features ship at once.
5. **Cost and failure**: two requests per 10 minutes at most (cache in `RoadmapSource`),
   far below the anonymous limit of 60 per hour. 5 s timeout; after an error the last
   good board stays and the next try is after one minute. Any answer that cannot be read
   (an error object, missing fields, a broken backlog) counts as an error, never as a
   failed page. Repository and branch are
   configurable (`Daolicious:Roadmap`).

## Consequences
- The only outbound HTTP call of the app. It is on a meta page, never on the rating path:
  verdicts stay deterministic and offline (ADR 0001).
- Backlog titles are English (repo language). Amended 2026-12-08
  (`roadmap-titles-localized`): optional translations per backlog slug ship with the app in
  `src/DAOlicious.Web/Locales/roadmap/<code>.json` (`"slug": "Title"`, `RoadmapTitles`), used
  for planned items and for pull requests on `auto/<slug>`. A slug without a translation
  keeps the English title; a language only falls back within itself (Swiss German to
  German), never to another language. No network or LLM call is added. Titles of manual
  pull requests stay English. "Live" is localized because it comes from the translated
  changelog.
- Fly machines share egress IPs, so the anonymous limit of 60 requests per hour may be
  shared with other tenants. The fallback (last good board, retry after a minute) covers
  a rate-limited answer.
- If the repository goes private again, the page shows "GitHub can't be reached" until a
  read-only token is configured.
