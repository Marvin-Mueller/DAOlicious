# 0095. One scan that works out what it sees

- Status: accepted
- Date: 2026-12-25

## Context
The app reads recipes, menus, meals, product labels and barcodes, each from its own place:
"+" on the recipe list, "Eating out", the diary, the shopping list. Whoever stands in front of
something has to know first which feature is meant for it. Wanted is one entry that takes
anything, from the camera, from the clipboard or from the photo library, and finds out itself.

What the iPhone's home-screen app allows sets the frame: the camera runs in the page
(`getUserMedia`; iOS asks again now and then), the clipboard is read only after a tap and iOS
shows its own "Paste" bubble, the photo picker needs a tap. App shortcuts on the icon do not exist
there. So one tap leads to a page with all three, the camera already running.

## Decision
1. **One entry.** A round "Scan" button beside the tab bar (in the rail on wide screens) opens
   `/scan`, a page of its own, so back leaves it and every tab reaches it with one tap. It is also
   the way to add a recipe, so it writes own recipes too and the recipe list has no "+" (two
   buttons to one page only raise the question which one to take). Its sign is a plus inside the
   corners of a viewfinder. `/import` is the same entry (`ScanEntry.razor`) where it is known to be
   a recipe: shared links, "try again", the empty recipe list.
2. **The phone decides what it can.** A barcode is read on the device, in the live picture
   and in a chosen or pasted photo (`js/pages/scanner.js`, ADR 0032). Book and magazine codes
   (977 to 979) are ignored, they stand next to the recipe. A link, a number and a text are told
   apart by the server without a model.
3. **One small question to a model for photos.** A photo becomes a scan folder of the draft store
   (`kind.txt` = `scan`); the ingest asks the smallest Claude model what it shows
   (`recognise.py`): recipe, menu, meal, package, plain food, shopping list, receipt or something else, and whether that is
   certain. It never rates anything. Costs well under a tenth of a cent; the reading that follows
   costs what it did before. At most 60 photos per household and day; sorting a photo again counts too.
4. **The existing readers do the rest.** When it is certain, the worker hands a copy of the photo to
   the reader for recipes, menus or meals and `/scan/{id}` shows what was recognised, waits and moves on
   to that reader's own check page. Nothing is read or rated in a second way.
5. **Correcting is one tap.** While it is being read, after a failure and on the check page, the
   other kinds are offered; the photo is still there, nothing is taken again. When uncertain the
   app asks instead of guessing.
6. **Never reassuring by mistake.** Recognition leads only to pages where the person checks what
   was read. A plain food is never opened by itself: "This looks like tomato" is a proposal to
   tap, because look-alikes differ in what they do. A package is not judged from its picture:
   it needs the barcode, read by the device and not guessed by a model, or its ingredient list (item 11).
7. **What was pasted is shown before it is added.** A link or text would start an import at once;
   instead the page shows the recipe behind the link, or the first lines of the text, and only then
   the button to add it exists. Pictures pasted on `/import` are shown too; on `/scan` the next page
   says what they are. For a link the server reads the page once more than the import does
   (`peek.py`, same URL rules, robots.txt and size caps; nothing is stored or rated). A person waits
   for that answer, so it is no queued job, but it takes its turn like every ingest process and ends
   when the person goes on. If it finds nothing out in 20 seconds, the link can still be added.
8. **The clipboard is read without a tap only where the browser has granted it** (Chromium's
   `clipboard-read`). Then only a link or text that is plainly a recipe is shown; anything else that
   was copied is ignored and not sent anywhere. Safari and Firefox have no such permission.
9. **The picture itself says what happens.** A barcode is taken without a tap: the picture stands
   still, a frame with a tick snaps around the code and after 0.6 seconds the answer opens. The start is
   calm: only after five seconds without a code does one short hint stand in the picture. What can
   be scanned is listed quietly below it. A page that keeps the camera open can take the code itself by
   cancelling the event `dao:scan-code`.
10. **Shopping lists are checked, too.** A photographed list is read by the ingest
   (`shopping_list_extract.py`), a pasted one is told apart and split without a model
   (`ListText`: short lines without sentences). Both lead to `/shopping/add/{id}`, where lines can be
   corrected or left out; what is on the list already starts unticked. A short recipe can look like a
   list, so a pasted one can be read as a recipe from there.
11. **A package without its barcode is read like a label.** The photo goes to the label reader of
   ADR 0032: the person compares the list with the package before anything is rated. In place of the
   barcode it gets a number from the GS1 range that is never printed on a product (`Gtin.Own`), so the
   answer, the products checked last and the shopping list work as with any other; it is
   never looked up or shown. A photo without a readable list says that the barcode or the list is needed.
12. **A receipt goes to the receipt reader** (ADR 0030) and its check against the shopping list. That a
   receipt belongs to a finished trip is no reason to look for it elsewhere: the check page says
   so when the list is empty.
13. **A QR code with a link is a pasted link.** It is shown first (item 7), never opened. Packages carry
   QR codes with advertising, so a barcode in the picture wins, and a QR code counts only after about
   a second without one. On `/import` barcodes are ignored and QR codes read.
14. **A page held still is photographed by itself.** The phone looks at the running picture about three times a
   second (`js/pages/scan-calm.js`, about 20 ms a look, nothing is sent) for rows of letters. When they stay still
   for 0.6 seconds, a ring fills around the shutter for 0.9 more, then `js/pages/auto-shutter.js` presses it.
   Moving away stops it, a code in the picture goes first, the same page is not taken twice, and after six
   photos in ten minutes only the tap is left. Tried on real photos (textures, food, faces, animals, rooms), on
   drawn tables, cloths and tiles, and on drawn pages, blurred, tilted and dim: no such scene fired, printed and
   handwritten pages at reading distance did. Food, plates and the front of a package do not start it: without writing the phone cannot
   tell them from a table, so they keep the tap. A page that keeps the camera open cancels `dao:still` and takes the photo its own way.
15. **The reader is up before the photo is, and says what it reads while it reads.** Measured live on a receipt
16. **On a phone the picture fills the screen**, always and without a choice. The controls lie on it as signs:
    close and light at the top; paste, photo or file, shutter, typing and what was added last at the bottom. It
    is a fixed layer of the page (`css/scan-any.css`), not the Fullscreen API, so closing is the ordinary way
    back. "Type" brings the page below it back with the field, open drafts and the other ways. The layer only
    exists while the picture runs: without a camera, or when the page has something to say, it stays a page.
    What to do is shown, not written: viewfinder corners beckon closer after a few seconds, the ring says
    "hold still", signs name the kinds. The words are there for screen readers.
   photo: 0.2 s upload, 2.5 s to start Python, 3 s for the model, and a scan started Python twice. Opening the
   camera now starts one process (`WarmReader`, `warm_reader.py`) that sorts and reads one folder after the
   other. It holds about 95 MB, so it ends after 45 s without a photo (15 s after one), when memory runs
   low, and before any other ingest process starts; it is not started with less than 192 MB free, and
   without it a job starts Python as before. The answer is streamed: the names in it go to `found.json`
   (`found_so_far.py`), and the page shows them on the photo. They are words from the photo; only the finished answer is a result,
   checked as before. A specially trained model or one on the phone would not have helped with the
   start, the larger half of the wait that can be avoided.

## Consequences
- The photo stays a day in the scan folder, for the correction. `DraftCleanup` then deletes it, at
  the start of the app and every hour while it is awake, in every household; the readers still delete
  their own copy as soon as they are done.
- Meals from here are estimated like a dish in a restaurant, without searching the household's
  own recipes; the diary's own photo button still does that. Without the diary area there is
  nowhere to put them, so the page says that dishes need it.
- The older buttons ("Check a product", "Photograph the dish", the menu photo) stay for now. Once
  the scan has proven itself in daily use, the ones that only duplicate it go.
- A receipt photo stays the same day in the scan folder as every other scan, longer than one sent from the
  receipt page, which is deleted right after reading.
