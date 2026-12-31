# Scan: anything in front of the camera, from the clipboard or as a file

> How `/scan` behaves. Why it is one entry and what decides what a photo shows: [ADR 0095](../adr/0095-one-scan-for-everything.md).

1. **The picture itself says what happens.** A barcode is taken without a tap: the picture stands
   still, a frame with a tick snaps around the code and after 0.6 seconds the answer opens. The
   start is calm: only after five seconds without a code does one short hint stand in the picture.
   A page that keeps the camera open takes the code itself by cancelling the event `dao:scan-code`.
2. **Shopping lists are checked before they go on ours.** Photographed or pasted, both lead to
   `/shopping/add/{id}`, where lines can be corrected or left out. What is on the list already starts
   unticked, whatever amount with a unit stands before or behind it, so nothing is bought twice. The page says when part of a photo could not be read. A short
   recipe can look like a list, so a pasted one can be read as a recipe from there.
3. **A package without its barcode is read like a label.** The person compares the list of
   ingredients with the package before anything is rated. A photo without a readable German list says that
   the barcode or that list is needed, and leads to the fields to type it in.
4. **A receipt goes on to its check against the shopping list.** That page says so when the list is
   empty.
5. **A QR code with a link is shown, never opened.** Its page is not read before "Add". Packages carry QR
   codes with advertising, so a barcode in the picture wins, and a QR code counts only after about a
   second without one. On `/import` barcodes are ignored and QR codes read. An
   invitation to a household is opened, scanned or pasted, and never sent. Of Instagram only posts count, not
   profiles; a post is answered with the way to its screenshots.
6. **Typing is the way out, not a way in.** The field for a link, text or number shows when pasting is
   refused or not possible, when there is no camera and after a wrong number. When the camera finds
   nothing, a button to it comes with the hint; its place is kept from the start. When the reader of codes
   cannot load, picture and shutter stay. For the keyboard and screen readers that button is always there.
