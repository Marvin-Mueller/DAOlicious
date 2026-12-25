# 0011. More import sources: recipe pages directly, photo and text via a reviewed draft

- Status: accepted
- Date: 2026-12-07

## Context
So far recipes only came from Chefkoch. The maintainer wants to take over any recipe pages, photos
and PDFs (handwritten or printed) and posts from Instagram and TikTok,
preferably via "Share" in the respective app.

## Decision
1. **Recipe pages** are read by the Python ingest with `recipe-scrapers` in "wild mode"
   (schema.org/Recipe), Chefkoch keeps its own scraper. IDs: `chefkoch-<id>`
   stays, other pages `web-<16 hex>` from the normalized URL (same page,
   same row). robots.txt is checked. The URL comes from people, therefore only
   http(s), standard ports and public addresses, also after redirects (SSRF).
2. **Photo, PDF and text** are not structured. In the ingest, Claude turns them into a
   **draft** (title, ingredient lines, steps) that is corrected on a review page.
   Only then does the normal rating run. Reading it out is a background job in the
   Python strand like the link import; the read path stays without an LLM (ADR 0001).
3. **Instagram and TikTok** are not scraped. The description comes from the
   official oEmbed interface (without a key) or from the shared or
   pasted text. Instagram's tokenless oEmbed returns no caption at all (checked
   2026-12-12, also for public posts), so for Instagram the app asks for screenshots
   of the caption; photo reading keeps the post link as the source. Reading
   Instagram's embed page instead would go against its robots.txt, which forbids all
   automated access.
4. **Sharing**: the app is installable as a PWA (manifest). Android accepts links,
   texts and images via `share_target`; iPhone web apps cannot be a share
   target, there a shortcut helps that passes the link to `/share`.

## Consequences
- Cost only for photo and text (one Claude call per draft, images downscaled,
  size and page limits). Without `ANTHROPIC_API_KEY` these sources are off.
- "Re-rate all" fetches recipe pages again; social and photo recipes are not
  fetched again.
- Manifest and icons are reachable without a password, because browsers load them
  without login when installing. They contain no private data.

## Rejected alternatives
- Reading Instagram/TikTok pages (scraping, unofficial APIs): against their rules
  and breaks at any time.
- Rating a photo directly without a review page: OCR and AI errors would go unseen into the
  traffic light; accuracy is the heart of it.
- Local text recognition (Tesseract): weak with handwriting and needs a lot of
  memory on the small machine.

(Since ADR 0095, decision 12, a reading that is certain is stored without the review page and can be
taken back; every other reading is still reviewed.)

## Addendum 2026-12-12: imports run in the background
(Where the person lands and what shows the import is replaced by ADR 0095, decision 9: the page of
the recipe taking shape and the round button instead of the list and its chip.)

Starting an import from the import page (link, photo, PDF, text, a share) no longer opens the
waiting page: the person lands on the recipe list, where a quiet chip next to "+" shows the
import while it reads ("Wird gelesen …", breathing like the loading shapes, the list
re-renders every few seconds but not while text is typed or a sheet is open) and afterwards
"Rezept ist da" or "Import fehlgeschlagen" until its status page was opened; a read draft
shows as an open draft. The device that started it gets a web push when it ends, if it has
reminders on (its reminder subscription, ADR 0049); nothing new to subscribe to. Job flags
live in the in-memory queue only, like the jobs themselves.
Saving a checked draft works the same way ("Wird gespeichert …"), and right after either
start the list shows a one-time toast that it runs in the background.
