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
1. **No mode.** The camera of `/scan` simply goes on (`js/pages/scan-keep.js`). A product's answer
   appears below the picture, the next one turns it into a row. A single photo still opens its check
   page by itself; only from the second catch on do rows collect. Without the script the page's
   forms work one at a time as before.
2. **The model says what belongs together.** The photo taken right before is sent along with the next one,
   and the sorting question also asks whether it is a further page of the same recipe or menu.
   Then the pages are read again as one (at most six); in doubt they stay two things. "Next page" on
   the check page leads back to the camera.
3. **A photo of food stores starts the walk.** `recognise.py` knows the kind `stock`. From then on the
   camera takes stills by itself: when the picture is calm, bright enough and shows something else
   than the last still. No video leaves the phone. `stocktake.py` names the foods, three photos
   at a time. The walk never waits: stills queue on the phone, also without a connection, and what was
   found appears one by one.
   Each still is seen as a small picture whose sign says whether it waits, is read or is done; the
   words for it are for screen readers only.
   Barcodes read on the way come from the product data, not from the model.
4. **One check at the end.** Clear foods are ticked, guesses are not, what is at home already is only
   counted. One button puts the rest away. While photos are
   still read the app may be closed; the list waits under "At home". `Pantry.TakeStock` only adds: an item already there stays
   as it is, because the size on a package says nothing about what is left in it.
5. **Costs stay inside the limit of ADR 0095.** At most 30 stills per walk, each counting towards
   the 60 photos per household and day, read by the smallest model: about a cent per walk.

## Consequences
- Stills are deleted as soon as they are read, except the first, which stays a day so the scan can be
  sorted again. All of them go when the list is taken over.
- Nothing here rates food. Names from the walk are proposals until the person confirms them.
- Thresholds for "calm" and "something else" were set with a drawn picture, not in a real kitchen.
- What is no longer at home is not noticed: the walk never removes anything.
- Taking over several different things with one button is left for a next step.
