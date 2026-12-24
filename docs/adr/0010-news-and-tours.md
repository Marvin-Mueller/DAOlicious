# 0010 News and tours from the changelog

- Status: accepted
- Date: 2026-12-07

## Context
The maintainer did not notice new features so far and wants to be pointed to them
and ideally guided through them, callable again at any time. At the same time
the principles apply: no flicker, nothing intrusive, multilingual.

## Decision
- **One source:** `CHANGELOG.md` is the source for "News" (without "Technical").
  Translations live in `src/DAOlicious.Web/Locales/changelog/<code>.md` (en, es) with
  the same structure; CI checks versions, count and titles per group. Swiss
  variants and dialects use the German with ss. The files are embedded and
  read once at startup (the runtime stays read-only and deterministic).
  (Since the repo moved to English, `CHANGELOG.md` is English and the translations are
  `de` and `es`.)
- **Remembered per browser, in a cookie:** `dao-news` (version plus short keys of the
  seen entries, so entries added on the same day also count as new),
  `dao-news-hint=aus`, `dao-tours` (finished tours). The server renders the notice
  from the cookies, so nothing pops up after loading. No server state.
- **Notice only on the recipe list**, one tap hides it forever. A first visit gets no
  notice: everything up to then counts as seen. The introduction tour is not offered there,
  it waits in the help with the other tours.
- **Tours** (`News/Tours.cs`, `wwwroot/js/tour.js`): spotlight on elements with
  `data-tour`, never blocking (the page stays usable, skip/Escape), start only
  by a tap (link with `?tour=id`), steps across several pages via enhanced
  navigation. Texts come localized from the server. If a target is missing, the step
  is skipped.
- **"What's new" always shows, never only links** (2026-12-07, the maintainer: the hint still
  only led to the changelog). Every item under **New** carries `<!-- tour:id -->` or
  `<!-- spot:/path target -->` (CI). A spot is a one-step tour with the item's own title
  and text on its page (`/recipe/*`: the first recipe from the list); a missing target
  falls back to the page title instead of skipping the step. "Show me" chains the tours
  and spots of up to six unseen changes, new features first, grouped by page, with "All
  news" one tap away in every step. Spot steps are rendered only for the ids the page's
  `?tour=` asks for; `tour.js` keeps the running tour's steps in `sessionStorage`.
- **Callable at any time:** the help page `/help` behind the "?" at the top right of
  every page (news, every tour, the hint switch, short questions and answers, feedback).
  Until 2026-12-07 this sat under Settings → "Help and tours"; the maintainer found it did not
  belong there, so help became a place of its own outside the tabs.

## Consequences
- Every user-relevant PR maintains three changelog files; new features need
  a short title under **New** and a spot or tour. Features that are not
  self-explanatory get a tour (definition of done in `docs/automation/developer.md`).
- No context "?" on every element: help is collected on one page,
  explanations belong in clear texts in place (principles 3 and 6).

## Rejected alternatives
- A file of its own only for in-app news: double maintenance next to the changelog.
- Seen entries in `localStorage`: would only become visible after loading (flicker).
- Third-party library for tours (Shepherd, Driver.js): ~20 KB more for little added value,
  own style harder; the own solution has under 250 lines.
