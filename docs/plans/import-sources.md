# Plan: recipes from more sources

Status: in progress · Date: 2026-12-07 · Origin: Marvin's wish · Decision: [ADR 0011](../adr/0011-import-sources-draft.md)

## Wish

Fetch recipes not only from Chefkoch, but from any recipe site, via camera
or upload (handwritten, printed, PDF) and from Instagram and TikTok posts
where the recipe is in the description. Ideally directly in the respective app via
"Share → DAOlicious".

## Stages

| Stage | Content | Cost | Status |
|---|---|---|---|
| 1 | **Any recipe site** via link: schema.org/Recipe via `recipe-scrapers` (also sites without their own scraper), robots.txt is checked | none | ✅ |
| 1 | **Installable as an app** (web app manifest, icons) | none | ✅ |
| 2 | **Photo, camera, PDF**: Claude reads the recipe, you check and correct it on a review page, only then is it assessed and saved | approx. 1–5 Rappen per recipe | ✅ |
| 3 | **Instagram, TikTok, pasted text**: fetch the post's description (official oEmbed without a key) or have it pasted, Claude turns it into a draft, same review page | under 1 Rappen per recipe | ✅ |
| 4 | **Share → DAOlicious** (Web Share Target): Android via the installed app; iPhone via a shortcut | none | ✅ |

## Guidelines

- **The architecture cut stays** (ADR 0001): reading via Claude is ingest. It runs
  as a background job in the Python strand like the link import, never in the read path.
- **Review before saving**: what an AI reads from a photo or text is shown as a draft
  (title, ingredients, steps) and can be corrected. Only „Speichern und bewerten“
  ("Save and assess") sends it through the normal assessment. Accuracy is the heart.
- **Low cost**: one call per draft, images downscaled before sending, limits
  for file size and page count, nothing runs automatically without a tap. Without
  `ANTHROPIC_API_KEY` photo and text are off; the link import keeps working.
- **Low storage** (1 GB volume): uploads stay on disk only until the draft;
  the draft is stored as JSON (a few KB).
- **Platform rules**: no scraping of Instagram or TikTok. Only their
  public oEmbed interface (without a key) or the text that the share function
  or the person provides. If oEmbed returns no description, the app asks for the
  text to be pasted.
- **Re-assess** remains possible for all recipes: link recipes are fetched again,
  recipes from photo or text are re-assessed from the stored lines.

## Open / later

- Own photos as the recipe image (feature map "Upload own photos").
- Before a public release: connect to the checked IP instead of resolving again (DNS rebinding), see the review of #50.
- Offline reading via a service worker (ADR 0004, separate stage).
- Sharing photos on the iPhone: only works via camera/upload in the app, because
  Safari web apps can't be a share target.
