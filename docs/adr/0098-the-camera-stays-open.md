# 0098. The camera stays open and works out what belongs together

- Status: accepted
- Date: 2026-12-25
- Extends: [ADR 0095](0095-one-scan-for-everything.md), [pantry](../features/pantry.md)

## Context
The scan of ADR 0095 takes one thing and leaves the camera. Shopping, a menu of several pages, a
recipe over two pages and above all taking stock of fridge and cupboards need many pictures in a
row. A "continuous mode" would be one more thing to choose beforehand, and scanning a single thing
must not take one tap more than before.

## Decision
1. **No mode.** The camera of `/scan` goes on by itself; what is caught decides what happens. Without
   the script the page's forms work one at a time as before.
2. **The ingest says what belongs together.** The photo taken right before is sent along with the next
   one, and the one sorting call of ADR 0095 also answers whether it is a further page.
3. **A scan of food stores becomes a walk and keeps its folder.** Stills and barcodes are added to the
   same scan folder while an ingest job of its own (`TakeStock`, `stocktake.py`, contract `stock.json`)
   reads them, several requests inside the one ingest process the machine allows (ADR 0003). The app
   takes stills on the phone; no video leaves it.
4. **The pantry only gains.** `Pantry.TakeStock` adds what is not there yet: what is certain at once,
   as one history entry per walk that can be undone, a guess only after the person said so at the end. The model names foods, it never rates them.
5. **Costs stay inside the daily limit of ADR 0095**: every still counts towards it.

How it behaves, step by step: [features/scan.md](../features/scan.md#the-camera-stays-open).

## Consequences
- A walk outlives the page: it waits under "At home" while it has something to ask, at most a day.
- A photo can arrive while the job that reads the walk is ending, so that job may be queued again
  while it runs, unlike other jobs.
- What is no longer at home is not noticed: the walk never removes anything.
