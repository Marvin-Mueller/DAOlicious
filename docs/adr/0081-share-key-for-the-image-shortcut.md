# 0081. Share key: an iOS Shortcut sends images to the photo import

- Status: accepted
- Date: 2026-12-12

## Context
The maintainer wants to share a screenshot or photo from the iPhone's Photos app straight to
DAOlicious (wish 52, 2026-12-12). Apple keeps home-screen web apps out of the share sheet
(ADR 0004, 0018), so only a Shortcut that shows up in the share sheet can do it. The
existing Shortcut "DAOlicious" (`/guide/share`) only opens a link in Safari with the
shared address; images cannot travel in a link.

A Shortcut can post files with "Get Contents of URL" (multipart form, own headers), but it
runs outside every browser: it has no session cookie and no passkey (ADR 0015). The
endpoint therefore needs a credential of its own. The other credentials do too much:
the extension token (`X-DAO-Token`) opens the verdict API with the household's people, an
app token (`daoapp_`, ADR 0037) opens the whole app API, the agent key (ADR 0038) belongs
to the cloud checks and the demo household, the site password opens backups (ADR 0009).

## Decision
1. **One share key per account**, created, renewed and deleted by its owner on their person
   page (Settings → person → Access, next to the extension token) and from the share setup
   page's Shortcut section. The key is `daoshare_` plus 32 random bytes (Base64url), shown
   once (`SecretOnce`); the account stores only its SHA-256 hash, the creation time and the
   account's security stamp at that time. A new key replaces the old one. Removing a passkey
   or the account (new stamp) ends the key, like every app token (`AppDevice`).
2. **Sent as the header `X-DAO-Share`** to `POST /share/image` (multipart, field `image`,
   one or more files). Never in the address: addresses end up in logs and browser history.
3. **Scope: nothing but this one endpoint.** A request with a valid key gets no identity,
   no cookie and no page; it can only create an image draft (`DraftStore.CreateAsync`) in the
   key owner's household and queue its reading (`EnqueueExtractDraft`). It cannot read a
   recipe, a draft, a person or a list. The key is refused on every other path and method.
4. **Limits like the photo upload, plus a rate.** Same caps as `/import/extract`
   (`DraftEndpoints.MaxFiles`, `MaxFileBytes`, `DraftStore.IsSupported`, JPEG/PNG/HEIC), and
   at most 30 drafts per key and day: each draft costs a Claude request from the household's
   API budget. A wrong or ended key is a 401 and counts towards the login throttle
   (`LoginThrottle`, 10 per 15 minutes and client). Without a Claude key (`DraftReading`
   off) the endpoint answers 503 with a readable text.
5. **Several images, one draft.** A list of files in one request becomes one draft. Because
   Shortcuts may send a list one file per request, the endpoint also takes `gruppe` (any id
   the Shortcut makes once per run) and `anzahl` (how many images the run sends): parts of
   one group wait in the draft store until all arrived, or at most 2 minutes, then one draft
   is read. Which of the two the guide uses is settled on a real iPhone in stage 1.
6. **The answer is for a Shortcut, not a browser:** status 202 with a plain-text body in the
   language of `Accept-Language` (the phone's language): one short sentence and the address
   of the draft's status page (`/import/status/<job>`). Errors are plain sentences too
   (wrong key, too large, too many today, reading off), never a stack trace.
7. **No key in the repository.** The key exists only on the server (as a hash) and in the
   person's Shortcut. The guide never ships a Shortcut with a key: the person pastes their own
   key into a "Text" action when setting it up. A shared iCloud Shortcut link, if offered,
   asks for the key on import ("Import Questions") and contains none.

## Consequences
- The runtime split is untouched: the endpoint stores files and queues the reading in the
  ingest, exactly like the photo upload (ADR 0011). No LLM call in the request.
- A leaked key can only add drafts to one household, at most 30 a day, and is ended by one
  tap; it never exposes data. Drafts are reviewed before anything becomes a recipe.
- `/share/image` is open without a sign-in only with the header; `SitePasswordMiddleware`
  and the passkey sign-in check gain one narrowly tested exception, pinned by a test like the
  agent key's allowlist.
- The native app (wish 18c) will bring a real share extension; the share key stays for
  people without it and is not a step towards a general API key.

## Rejected alternatives
- **Reuse the extension token or an app token**: both open far more than an upload (people,
  verdicts, the app API); a stolen Shortcut would leak health-related data.
- **Key in the address (`?key=…`)**: ends up in proxy and access logs and in the Shortcut's
  shared link.
- **Open the draft page in Safari and upload there**: Safari cannot receive the images from
  the Shortcut (only text and links travel in an address), and the home-screen app has its
  own sign-in, so a second sign-in in Safari would still be needed.
- **One key per household**: no owner to show, no end when a person leaves; the agent key is
  per household only because it belongs to no person.
- **Upload to iCloud or a third-party store and pass a link**: data at a third party,
  accounts and possibly cost.
