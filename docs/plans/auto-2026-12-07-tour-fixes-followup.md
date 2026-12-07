# Tour fixes, follow-up

Status: done · Date: 2026-12-07 · Origin: automatic (review findings 1 and 2 on #59)

## Problem

1. The close button of the news card returned to the page's address with `?tour=…`, and
   `/neuigkeiten/gesehen` keeps the tour query on purpose. Closing the card during a tour
   therefore started that tour over.
2. Since #59, `js/tour.js` resumed a tour on any load of the same page, including a full
   reload (F5) or Back from another site in the same tab. Only an enhanced load (a form
   the step asked for) was meant.

## Design

- `NewsHint.razor`: the close link's return URL is `ReturnUrl.Without(HttpContext, ["tour", "neu"])`.
- `js/tour.js`: `check(enhanced)`; same-page resume only from the `enhancedload` handler.

Architecture: Web project only, no runtime cost. Out of scope: the review notes on the
baseline middleware running for static assets and the second query-dropping helper.

## Tests

- `NewsBaselineTests.ClosingTheCardDuringATour_DoesNotStartItOver`.
- E2E `Tours: doing what a step says…` now also reloads and expects the tour gone.
