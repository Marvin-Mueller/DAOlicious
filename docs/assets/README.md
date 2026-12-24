# Repository images

Images for the README and the GitHub social preview, not used by the app.

| File | Use |
|---|---|
| `logo.png` | README header, written by `scripts/icons.sh` from the mark in `scripts/icons/brand.cjs` (ADR 0087) |
| `screenshots.png` | README hero: phone list and recipe page, light and dark, on a transparent background so it fits GitHub light and dark |
| `screens/<feature>-light.png`, `-dark.png` | README gallery "A closer look"; GitHub shows the variant that matches the reader's theme (`<picture>`) |
| `desktop-light.png`, `desktop-dark.png` | README: recipe page on the desktop in a browser frame |
| `social-preview.png` | GitHub *Settings → General → Social preview* (1280 × 640) |
| `demo-photos/*.jpg` | CC0 photos shown for the demo recipes, only while taking the screenshots (see below) |

## Regenerating

All images except the logo (`scripts/icons.sh`) come from one script:

```bash
scripts/screenshots.sh
```

It seeds the demo recipes (`ingest/seed_demo.py`) into a temporary folder, starts the
app, fills it through the UI with a made-up household (`scripts/screenshots/scenario.cjs`:
Alex and Sam, a favourite, three planned dinners, a shopping list, a diary entry), takes
phone (390 × 844) and desktop (1440 × 900) shots in light and dark with the English UI
(`dao-lang=en` cookie), and frames them (`scripts/screenshots/compose.cjs`) with the app's
fonts and colors. The household's clock always stands at late morning, so the time of the
run does not show. The shot list is at the top of `scripts/screenshots/capture.cjs`.

Run it whenever a page shown in the README changes visibly, a tab or main feature is
added, or the texts on these pages change. Then look at every image before committing.
Never use imported third-party recipes or real names. The GitHub social preview is not
taken from the repo: after a change, upload `social-preview.png` by hand under
*Settings → General → Social preview*.

## Photos in the screenshots

The demo recipes have no photos of their own. For these images only, the script shows
them with public-domain (CC0 or public domain) photos from Wikimedia Commons, stored in `demo-photos/` so
the script works offline. The photos are not part of the app or the demo data. Every
demo recipe needs one (file name `<recipe id>.jpg`): the script stops when a recipe has
none, and `ingest/tests/test_demo_photos.py` fails in CI.

| Demo recipe | Photo | Author |
|---|---|---|
| Poached chicken with basmati rice | [Chicken breast … on fried rice and peas](https://commons.wikimedia.org/wiki/File:Chicken_breast,_roasted_with_garlic_olive_oil_and_black_pepper,_on_fried_rice_and_peas_with_soy_sauce_-_Massachusetts.jpg) | Daderot, CC0 |
| Pasta with courgette and crème fraîche | [Paccheri alle Zucchine e Gamberi](https://commons.wikimedia.org/wiki/File:Paccheri_alle_Zucchine_e_Gamberi_-_Wiki_Loves_Sicilia_01.jpg) | 8w9d, CC0 |
| Potato gratin with cream | [Gratin 4](https://commons.wikimedia.org/wiki/File:Gratin_4.jpg) | Wxao Zexw, CC0 |
| Mashed potatoes with cream | [Mashed potatoes](https://commons.wikimedia.org/wiki/File:MashedPotatoes.jpg) | Renee Comet, National Cancer Institute, public domain |
| Shakshuka | [Shakshuka (Unsplash)](https://commons.wikimedia.org/wiki/File:Shakshuka_(Unsplash).jpg) | Jarosław Ceborski, CC0 |
