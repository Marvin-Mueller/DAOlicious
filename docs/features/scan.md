# Scan: anything in front of the camera, from the clipboard or as a file

> How `/scan` behaves. Why it is one entry and what decides what a photo shows: [ADR 0095](../adr/0095-one-scan-for-everything.md).

1. **The picture itself says what happens.** A barcode is taken without a tap: the picture stands
   still, a frame with a tick snaps around the code and after 0.6 seconds the answer opens. The
   start is calm: only after five seconds without a code do the viewfinder corners beckon closer.
   A page that keeps the camera open takes the code itself by cancelling the event `dao:scan-code`.
2. **Shopping lists are checked before they go on ours.** Photographed or pasted, both lead to
   `/shopping/add/{id}`, where lines can be corrected or left out. What is on the list already starts
   unticked, so nothing is bought twice. The page says when part of a photo could not be read. A short
   recipe can look like a list, so a pasted one can be read as a recipe from there.
3. **A package without its barcode is read like a label.** The person compares the list of
   ingredients with the package before anything is rated. A photo without a readable list says that
   the barcode or the list is needed.
4. **A receipt goes on to its check against the shopping list.** That page says so when the list is
   empty.
5. **A QR code with a link is shown, never opened.** Its page is not read before "Add". Packages carry QR
   codes with advertising, so a barcode in the picture wins, and a QR code counts only after about a
   second without one. On `/import` barcodes are ignored and QR codes read.
6. **A page held still is photographed by itself.** About three times a second the phone looks for rows of
   letters. When they stay still for 0.6 seconds, a ring fills around the shutter for 0.9 more, then the
   photo is taken. Moving away stops it, a code in the picture goes first, the same page is not taken
   twice, and after six photos in ten minutes only the tap is left.
7. **On a phone the picture fills the screen**, always and without a choice. The controls lie on it as
   signs: close and light at the top; paste, photo or file, shutter and typing at the bottom. "Type"
   brings the page below it back with the field, open drafts and the other ways. Without a camera, or
   when the page has something to say, it stays a page. What to do is shown, not written: viewfinder
   corners beckon closer after a few seconds, the ring says "hold still", signs name the kinds. The
   words are there for screen readers.
