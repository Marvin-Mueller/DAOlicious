# Repository images

Images for the README and the GitHub social preview, not used by the app.

| File | Use |
|---|---|
| `logo.png` | README header, scaled from `src/DAOlicious.Web/wwwroot/icons/icon-512.png` |
| `screenshots.png` | README hero: phone list and recipe page, light and dark, on a transparent background so it fits GitHub light and dark |
| `social-preview.png` | GitHub *Settings → General → Social preview* (1280 × 640) |

The screenshots show only the demo recipes (`ingest/seed_demo.py`), never imported
third-party recipes. They were taken like in the `check-ui` skill (390 × 844, scale 2,
English UI via the `dao-lang=en` cookie) and framed in the design system's
colors (`wwwroot/css/tokens.css`); the social preview also uses the app's fonts. Retake them when the
look of the list or recipe page changes noticeably.

## Photos in the screenshots

The demo recipes have no photos of their own. For these images only, they were shown
with public-domain (CC0) photos from Wikimedia Commons. The photos are not part of the
app or the demo data.

| Demo recipe | Photo | Author |
|---|---|---|
| Poached chicken with basmati rice | [Chicken breast … on fried rice and peas](https://commons.wikimedia.org/wiki/File:Chicken_breast,_roasted_with_garlic_olive_oil_and_black_pepper,_on_fried_rice_and_peas_with_soy_sauce_-_Massachusetts.jpg) | Daderot, CC0 |
| Pasta with courgette and crème fraîche | [Paccheri alle Zucchine e Gamberi](https://commons.wikimedia.org/wiki/File:Paccheri_alle_Zucchine_e_Gamberi_-_Wiki_Loves_Sicilia_01.jpg) | 8w9d, CC0 |
| Potato gratin with cream | [Gratin 4](https://commons.wikimedia.org/wiki/File:Gratin_4.jpg) | Wxao Zexw, CC0 |
| Shakshuka | [Shakshuka (Unsplash)](https://commons.wikimedia.org/wiki/File:Shakshuka_(Unsplash).jpg) | Jarosław Ceborski, CC0 |
