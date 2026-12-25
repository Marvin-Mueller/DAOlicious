# Share a screenshot to DAOlicious on the iPhone (wish 52)

Status: stage 1 built 2026-12-20 (key, endpoint, guide); grouping waits for the iPhone check (stage 2). Origin: automatic, backlog entry 52a
`share-image-shortcut-fit` (decided 2026-12-12).
Decision: [ADR 0081](../adr/0081-share-key-for-the-image-shortcut.md) (share key).

## Problem and benefit

Recipes reach the iPhone as screenshots: an Instagram caption, a page of a cookbook, a
recipe a friend sent in a chat. Today the person opens DAOlicious, taps +, "Foto", and
picks the screenshots again from the library. With a Shortcut in the share sheet it is
"Share → Bild an DAOlicious" right where the screenshot is, and the draft is waiting when
they open the app. Android already has this (the installed app is a share target, ADR 0011).

## Stages

| Stage | Slug | What | State |
|---|---|---|---|
| 0 | `share-image-shortcut-fit` | This plan and ADR 0081 | done (#622) |
| 1 | `share-image-shortcut` | Share key on the account (create, renew, delete), `POST /share/image` (several files in one request), its throttle and daily cap, tests, the Shortcut guide on the share setup page, changelog | done (this PR) |
| 2 | `share-image-group` | Only if the iPhone check shows that Shortcuts sends a list one file per request: `gruppe`/`anzahl` grouping (ADR 0081 point 5), the guide's group step | waits for the iPhone check |

## Fit

- **Flow:** no new page. The Shortcut is a second, optional part of the share setup page's
  existing iPhone section "Direkt aus dem Teilen-Menü" (`/guide/share`), which already
  teaches the link Shortcut. The section gets two stacked guides: "Links" (today's)
  and "Bilder" (new), each a closed `<details>` with the same `guide-step` list and
  `GuideArt` drawings. The result lands where every import lands: the import page's open
  drafts and the draft review page.
- **Concepts:** the key is one more personal access item in the person page's "Access"
  group, built like the extension token (create shows it once, renew, delete with a
  confirmation). The share setup page links there and also offers "Schlüssel erstellen"
  inline, because the person is in the middle of the Shortcut setup and must not lose
  their place. No new store: the key lives on the account (`accounts.json`) like the
  extension token's hash. Drafts are the existing `DraftStore` drafts; grouped parts wait
  in the same draft folder (one draft in a new state "waiting for more images").
- **Design system:** existing pieces only: `SecretOnce`, `guide-steps`, `GuideArt` (two new
  drawings: "Bild teilen" in Photos and the "Text" action with a pasted key), `Notice`.
  Nothing to add to the catalogue.
- **Architecture:** one endpoint in `Import/DraftEndpoints.cs` (or a sibling file of its own
  to keep the file under the size limit), the key in `Accounts/AccountStore.ShareKey.cs`,
  the header check in its own small middleware or endpoint filter before
  `SitePasswordMiddleware`, following ADR 0038's pattern. Runtime does no reading: it stores
  files and queues the existing ingest job. Structural parts (new credential and its scope)
  are in ADR 0081.

## Design

### Setting up (share setup page, iPhone, "Bilder")

1. "Erstelle deinen Schlüssel." Button "Schlüssel erstellen"; after the post the key shows
   once with "Kopieren" (as the extension token). If one exists: "Du hast seit 3.12. einen
   Schlüssel. Er wird nur einmal gezeigt; erstelle einen neuen, wenn du ihn nicht mehr hast."
2. "Öffne Kurzbefehle, tippe +, nenne ihn „Bild an DAOlicious“."
3. "Schalte in den Details „Im Share-Sheet anzeigen“ ein und wähle nur „Bilder“."
4. "Füge „Inhalte von URL abrufen“ hinzu: diese Adresse, Methode POST, Header
   `X-DAO-Share` mit deinem Schlüssel, Haupttext „Formular“, Feld `image` vom Typ Datei mit
   „Kurzbefehleingabe“." Copy buttons for address and header name.
5. "Füge „Mitteilung anzeigen“ mit dem Ergebnis hinzu." (The answer is the sentence plus
   the status address; a second optional step "URL öffnen" for people who use DAOlicious in
   Safari.)
6. "Ab jetzt: Screenshot → Teilen → „Bild an DAOlicious“. Den Entwurf findest du
   danach in der App oben in der Rezeptliste." Drawing of the share sheet with the Shortcut.

Default ends with a notification, not with opening a page: the home-screen app cannot be
opened from a Shortcut with an address (it opens Safari, which has its own sign-in). The
draft shows up in the app's import page under "Offene Entwürfe" (household-wide) and its
status line, so nothing is lost.

### Answers (plain text, phone language)

- 202: "Danke, DAOlicious liest das Rezept. Du findest den Entwurf oben in der Rezeptliste." + address.
- 202 for a waiting group part: "Bild 2 von 3 angekommen."
- 401: "Der Schlüssel stimmt nicht mehr. Erstelle in DAOlicious einen neuen."
- 413 / 415: "Das Bild ist zu gross." / "Dieses Format kann DAOlicious nicht lesen."
- 429: "Für heute sind genug Bilder angekommen. Morgen geht es weiter."
- 503: "Das Lesen von Bildern ist gerade ausgeschaltet."
All as keys in `Locales/*.json` for de, en, es, gsw-zh, gsw-be.

### Expired or lost key

A renewed or deleted key, or a removed passkey, makes the Shortcut answer 401 with the
sentence above; the notification says what to do. The person page shows the key's creation
date only, never the key.

## Test strategy (stage 1)

- Unit: key create/renew/revoke/stamp change (`AccountStore`), scope (key refused on any
  other path and method; no identity on the request), throttle (wrong key counts), daily
  cap, size and type caps reused from `DraftEndpoints.Check`, grouping (all parts, timeout
  after 2 minutes, unknown group), answer texts per language.
- E2E (phone profile): person page creates and deletes the key (shown once, confirmation on
  delete); share setup page's "Bilder" guide opens, copy buttons work; an API-level post with
  the key creates a draft that shows under "Offene Entwürfe".
- On a real iPhone (the maintainer, after stage 1 is live): whether one form field with a list sends
  all images in one request; the guide then drops the group step if it does.

## Risks

- **Shortcuts behaviour changes between iOS versions** (field types, share-sheet input).
  The guide names the actions by their German and English titles; the endpoint accepts both
  one request with several files and grouped single requests.
- **API cost:** a looping Shortcut could fire many drafts; the daily cap per key (30) bounds
  it, and every draft is still one ordinary photo read.
- **Key in a screenshot of the Shortcut:** the guide says to keep it private; deleting the
  key is one tap.

## Acceptance criteria

- From Photos, one or three screenshots shared to the Shortcut become one draft each run,
  visible under "Offene Entwürfe" and readable like a photo upload.
- The key can do nothing but that; tests pin its scope.
- No key in the repo, in logs or in an address.

## Out of scope

- An Android counterpart (Android already has the share target).
- Text or PDF through the image Shortcut (the link Shortcut and the import page cover them).
- A shared iCloud Shortcut link: possible later with "Import Questions" (ADR 0081 point 7),
  only once the step-by-step guide works; it needs the maintainer's iCloud account to publish.
