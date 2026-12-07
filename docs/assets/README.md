# Repository images

Images for the README and the GitHub social preview, not used by the app.

| File | Use |
|---|---|
| `logo.png` | README header, scaled from `src/DAOlicious.Web/wwwroot/icons/icon-512.png` |
| `screenshots.jpg` | README hero: phone list and recipe page, light and dark |
| `social-preview.png` | GitHub *Settings → General → Social preview* (1280 × 640) |

The screenshots show only the demo recipes (`ingest/seed_demo.py`), never imported
third-party recipes. They were taken like in the `check-ui` skill (390 × 844, scale 2,
English UI via the `dao-lang=en` cookie) and laid out on the design system's
background colors (`wwwroot/css/tokens.css`) with the app's fonts. Retake them when the
look of the list or recipe page changes noticeably.
