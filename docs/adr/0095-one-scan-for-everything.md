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
   was read. The one exception is a shopping list read without a doubt: it says nothing about what anybody
   tolerates, so it goes on the list at once, and the message about it has the undo. A plain food is never opened by itself: "This looks like tomato" is a proposal to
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
9. **Waiting is a choice nobody has to make.** After "Add" the page of the import shows the recipe
   taking shape: first what the look at the link already found, then what the import reads
   (`Found:` line of `import_recipes.py`, before translation and rating). Whoever stays gets the
   recipe opened; whoever goes on sees a ring around the round button on every page, which leads back,
   and a message when it is there. The message is shown once per device that was waiting (cookie
   `dao-adding`), not once per household: two phones must not take it from each other. Only a draft that somebody
   saved or discarded meanwhile is not announced any more. Only imports a person started count, not
   what restoring a backup queues, and the ring closes with a tick only after a success. A failure and a
   draft to check stay on the button until they were opened. This replaces the chip on the recipe list
   (addendum of ADR 0011). Pages ask every two seconds, only while something runs and they are in view.
10. **Lists, packages and receipts use what is there.** A photographed shopping list has its own reader
   (`shopping_list_extract.py`), a pasted one is told apart without a model (`ListText`). A receipt
   goes to the receipt reader (ADR 0030), a package without its barcode to the label reader
   (ADR 0032). How they behave: [scan.md](../features/scan.md).
11. **A package without a barcode gets a number of its own**, from the GS1 range that is never printed
   on a product (`Gtin.Own`). So the answer, the products checked last and the shopping list work as
   with any other; the number is never looked up or shown.
12. **A QR code with a link is a pasted link** (item 7), except that its page is only read once the
   person adds it: a code only has to pass through the picture, and a link that works once must not
   be used up by that.
13. **The phone decides when a page is photographed.** It looks at the running picture for rows of
   letters (`js/pages/scan-calm.js`); nothing is sent before a page is held still. Food, plates and the
   front of a package keep the tap, the phone cannot tell them from a table. A page that keeps the
   camera open cancels `dao:still` and takes the photo its own way.
14. **The reader is up before the photo is, and says what it reads while it reads.** Measured live on a
   receipt photo while the Claude package was still loaded: 0.2 s upload, 2.5 s to start Python, 3 s
   for the model, and a scan started Python twice. Opening the camera now starts one process
   (`WarmReader`, `warm_reader.py`) that sorts and reads one folder after the other. It holds about
   35 MB, more with a photo, so it ends after 45 s without one (15 s after one), when memory runs low,
   and before any other ingest process starts (only the demo household's seed at app start does not
   ask, no camera is open then); it is not started with less than 192 MB free, and without it a job
   starts Python as before. The answer is streamed: the names in
   it go to `found.json` (`found_so_far.py`), and the page shows them on the photo. They are words from the
   photo; only the finished answer is a result, checked as before. A specially trained model or one on
   the phone would not have helped with the start, the larger half of the wait that can be avoided.
15. **On a phone the picture is a fixed layer of the page** (`css/scan-any.css`), not the Fullscreen API,
   so closing is the ordinary way back. It exists only while the picture starts or runs.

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
