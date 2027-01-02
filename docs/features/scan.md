# Scan: anything in front of the camera, from the clipboard or as a file

> How `/scan` behaves. Why it is one entry and what decides what a photo shows: [ADR 0095](../adr/0095-one-scan-for-everything.md).

1. **The picture itself says what happens.** A barcode is taken without a tap: the picture stands
   still, a frame with a tick snaps around the code and after 0.6 seconds the answer stands below the
   picture, while the camera goes on (without the script it opens as its own page). The
   start is calm: only after five seconds without a code do the viewfinder corners beckon closer.
   A page that keeps the camera open takes the code itself by cancelling the event `dao:scan-code`.
2. **A shopping list without doubt goes on ours at once**, with one message and an undo (item 8). Without
   doubt means: a photo recognised as a list with every line readable, or a pasted text that says so itself, by its
   title or boxes to tick. Any other leads to `/shopping/add/{id}`, where lines can be corrected or left out. What is on the list already starts
   unticked, whatever amount with a unit stands before or behind it, so nothing is bought twice. The page says when part of a photo could not be read. A short
   recipe can look like a list, so a pasted one can be read as a recipe from there.
3. **A package without its barcode is read like a label.** The person compares the list of
   ingredients with the package before anything is rated. A photo without a readable German list says that
   the barcode or that list is needed, and leads to the fields to type it in.
4. **A receipt goes on to its check against the shopping list.** That page says so when the list is
   empty. A form for the VAT refund counts as a receipt: with its customs stamp it marks the export slip it
   belongs to at once, with one message and an undo ([shopping-abroad.md](shopping-abroad.md), stage 3).
5. **A QR code with a link is shown, never opened.** Its page is not read before "Add". Packages carry QR
   codes with advertising, so a barcode in the picture wins, and a QR code counts only after about a
   second without one. On `/import` barcodes are ignored and QR codes read. An
   invitation to a household is opened, scanned or pasted, and never sent. Of Instagram only posts count, not
   profiles; a post is answered with the way to its screenshots.
6. **A page held still is photographed by itself.** About three times a second the phone looks for rows of
   letters. When they stay still for 0.6 seconds, a ring fills around the shutter for 0.9 more, then the
   photo is taken. Moving away stops it, a code in the picture goes first, the same page is not taken
   twice, and after six photos in ten minutes only the tap is left.
7. **On a phone the picture fills the screen**, always and without a choice. The controls lie on it as
   signs: close and light at the top; paste, photo or file, shutter and typing at the bottom. "Type"
   brings the page below it back with the field, open drafts and the other ways. It fills the screen while it
   starts, too, but only where the camera ran before, so nothing jumps on a phone without one. Without a camera, or
   when the page has something to say, it stays a page. What to do is shown, not written: viewfinder
   corners beckon closer after a few seconds, the ring says "hold still", signs name the kinds. The
   words are there for screen readers.
8. **What was added needs no page.** One message (`AddedNote.razor`, `js/pages/added-note.js`) sums up everything: a
   symbol and a count per kind, each leads there and has its undo. More of the same adds to the count and lets it
   stay longer. It goes after ten seconds, holds while touched, and a swipe or the cross takes it away; the camera
   stays open meanwhile. On a phone it lies above the shutter, on a wide screen top right.
   A change by somebody else renders the page anew and leaves the message as it is.
   What an undo had to leave, because somebody used or changed it since, stays in the message with the reason. It reads
   the [history](history.md), so nothing is lost with it. After an undo the photo asks what it is. A question (does
   this product suit, what is on this menu) still opens its answer. Other features join with
   `window.dao.added(part)`, `part` being an `AddedPart`.
9. **Typing is the way out, not a way in.** The field for a link, text or number shows when pasting is
   refused or not possible, when there is no camera and after a wrong number. When the camera finds
   nothing, a button to it comes with the hint; its place is kept from the start. When the reader of codes
   cannot load, picture and shutter stay. For the keyboard and screen readers that button is always there.
10. **Several things at once get a row each.** A recipe, a shopping list and an apple can come in one
   upload or lie in one picture. Each becomes a scan of its own with its photos, its reader and its way to be
   sorted again. They stand in a list (`ScanThings.razor`), with an open camera among its rows: photo, sign, name
   and how far it is. None opens by itself. What is added at once (item 2) has its tick and undo there. A list
   with something else in its picture goes to its check page first: a line may belong to the other thing. Every
   check page leads back to the list, and a recipe or menu also to the camera for its next page. What a next
   page shows besides joins the list of the first page. A single thing opens by itself as before, however many photos it has. A
   photo nobody could place is asked about, never dropped. Two things of the same kind in one picture stay one.

## The camera stays open

Why there is no mode to choose: [ADR 0098](../adr/0098-the-camera-stays-open.md).

1. **One thing takes no tap more than before.** A single photo opens its check page by itself. Only from
   the second catch on do rows collect below the picture, the newest answer on top.
2. **Further pages** of the same recipe or menu join the first one, which is read again as a whole (at
   most six pages); in doubt they stay two things. Photos go out one after the other, so each can name the
   one before it, however quickly they were taken. "Next page" on the check page leads back to the camera.
   So a scanned recipe is never stored without the check page, however certain its reading
   ([ADR 0095](../adr/0095-one-scan-for-everything.md), decision 15): the page after it may name one more food.
3. **A photo of a fridge or cupboard starts a walk.** From then on the camera takes stills by itself when
   the picture is calm, bright enough and shows something else than the last still. An arc round the
   shutter shows that, and the picture blinks with every still. After "Keep scanning" the first shelf
   counts as new. The thresholds were set with a drawn picture, not in a real kitchen.
4. **The walk never waits.** Stills queue on the phone, also without a connection and while the first
   photo is still being recognised; barcodes read in that moment join the walk too. Each still is a small
   picture with a sign: cloud (no connection), arc (under way), tick (read), cross (not taken any more).
   The words for it are for screen readers. What was caught besides the walk keeps its row below it, and
   nothing else opens by itself while a walk is on.
5. **Limits.** At most 30 stills per walk, each counting towards the 60 photos per household and day. Once
   one of the two is reached, no still is taken any more, and the shutter becomes a tick that leads to
   the check.
6. **What is certain goes home at once** (`StockPutAway`), after every photo read and every barcode looked
   up. The message of item 8 above counts along, and the whole walk is one entry of the history. Each food
   goes in once: taken back or used up meanwhile, it stays out however often the walk is read again. Opened
   with nothing to ask, the walk leads to "At home" with that message; its undo then asks what the photo
   shows. An entry already at home
   stays as it is, because the size on a package says nothing about what is left in it.
7. **Only what is unsure is asked**, once, at the end. The button to it shows a tick, or a question mark
   when there is something to answer. The check waits until everything is read; guesses start unticked,
   what is at home is only counted. A barcode nobody knows leads to the product check, where its label can
   be photographed. With nothing to ask, the way leads straight to "At home". When nothing was put away
   at all, the check says why and "Done" ends the walk.
8. **The walk was none.** Sorted as something else, only the photo that began it is read as that, and what
   went home from it is taken back. Stills,
   foods and barcodes wait in the scan for its day: sorted as food stores again, the walk goes on.
9. **What stays stored.** Stills are deleted as soon as they are read, except the first, which stays a
   day so the scan can be sorted again. Everything goes with the answer at the end, or after a day.
