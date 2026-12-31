# Own photos: recipe picture, photo strip and viewer

Live since 2026-12-11. Builds on ADR 0012 (own photos and videos as household extras) and
[step-media.md](step-media.md) (step pictures). The household's photos used to sit in a grid
at the end of the recipe page with a large remove button on each; nothing else used them.

## How it works
1. **One picture stands for a recipe** (`RecipeImage`): the own photo chosen with "Als
   Rezeptbild" (`RecipeExtras.Cover`), else the source's picture, else the first own photo.
   The recipe list, the photo shelves (wish 49h) and the recipe page's hero all use it, so a
   recipe imported from a photo, a text or by hand gets a picture as soon as it has a photo.
   Per household (extras, ADR 0036), a plain read at runtime (ADR 0001). The hero has no
   photo tone for own photos (tones are computed at ingest for source pictures only).
2. **"Foto vom fertigen Gericht"** on the cooking mode's last screen, only while the recipe has
   no picture at all and room for a photo (`CookDishPhoto`). The photo becomes the recipe
   picture and the post lands on the recipe page, which shows it.
3. **Photo strip** in the folded row "Fotos" of "Mehr zum Rezept" after the steps, together with
   linked videos (`RecipeGallery`, `css/recipe-gallery.css`): square
   thumbnails that scroll sideways, a step's picture with its step number, a "+" tile at the
   end. The photo already in the hero is not repeated in the strip; the hero opens it instead.
   With no own photos nothing shows; "⋯" → "Foto hinzufügen" adds the first.
4. **Viewer**: a full-screen popover on the media colour that swipes through every own photo
   (hero photo first, then recipe photos, then step pictures by step, `RecipeGalleryItems`).
   A thumbnail, the hero (when it is an own photo) and a step's camera mark open it at that
   photo (`js/recipe-gallery.js`; without script it opens at the first). Its bar names the
   photo ("Rezeptbild", "Schritt 3", "Foto 2 von 5") and holds "Als Rezeptbild" or "Bild der
   Quelle zeigen" and a quiet delete. Thumbnails carry no buttons.
5. **Adding** is one sheet for both kinds: "Gehört zu" picks "Ganzes Rezept" or a step, then
   the photo is chosen and sent at once (shrunk in the browser). A step photo replaces that
   step's earlier own picture, as in the cooking mode. Same limits as before: 12 own photos per
   recipe including step pictures, the household's photo budget.
6. **Videos** keep their own section at the end, shown only when a video is linked; "Video
   verlinken" moved into the "⋯" sheet next to "Foto hinzufügen".

## Rejected alternatives
- **Step videos with a start time in the cooking mode:** not built (decided 2026-12-11); a
  linked video stays a recipe-level link.
- **Remove buttons on the thumbnails:** they covered the photos; removing is a deliberate
  act in the viewer.
- **A separate gallery page:** the photos belong next to the recipe they show.
