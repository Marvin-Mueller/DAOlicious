# 0082. English page addresses and query parameters

- Status: accepted
- Date: 2026-12-12

## Context
Everything in the repository is English except UI texts and domain data that is German by
nature (CLAUDE.md). Page addresses, endpoint paths and query parameter names had grown in
German (`/einkauf`, `/woche`, `/teilen`, `?fassung=`), so they showed up in every shared
link, in the iPhone share shortcut and in the code. The maintainer asked for English addresses
(2026-12-12) and accepted that old links break.

## Decision
1. **Every path segment and query parameter name is English**, for pages and endpoints
   alike: `/shopping`, `/week`, `/diary`, `/eating-out`, `/share`, `/recipe/{id}/cook`,
   `?version=`, `?sheet=`, `?back=`. Form actions follow their page (`/week/plan`,
   `/shopping/tick`). Recipe actions that are not a page live under `/recipes/…`, apart
   from the recipe page `/recipe/{id}`.
2. **No redirects from the old addresses.** Old bookmarks, the old share shortcut, open
   invite, guest and Bring! links and pages cached by the service worker end in "not found".
   The installed app starts at `/`, the manifest's share target is `/share`, and the service
   worker drops its page cache (`dao-pages-v2`), so the app itself works right after the deploy.
3. **Out of scope for now:** query values (`?sort=zeit`, `?sheet=darstellung`), element ids
   used as fragments (`#notiz`), POST form field names and cookie names and values. Cookie
   values and stored keys (`alle`) are persisted on devices and in data, so changing them
   needs a migration of its own.
4. New addresses are English from the start; reviews treat a German path or parameter
   name as a bug.

## Consequences
- The maintainer rebuilds the iPhone share shortcut once (the guide shows the new `/share` address).
- Links shared before the deploy stop working; guests and invitees need a fresh link.
