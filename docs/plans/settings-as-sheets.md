# Settings as one pattern (wish 49l)

- Status: stages 1 to 3 done, stage 4 open
- Date: 2026-12-12, automatic (developer run), origin: The maintainer's wish 49l, part of
  [look-and-feel.md](look-and-feel.md)

## Problem and benefit

The settings overview mixed three patterns: plain text rows to pages, a segmented control
and a fold with three more controls in the page itself, and a block of reading text
("So bewerten wir"). Rows had no icons, so the list was hard to scan, and every setting
opened differently. Phone settings apps solve this with one pattern: a grouped list,
an icon per row with the current value, and every setting opening the same way. Benefit:
the page reads at a glance, and new settings slot in without a new layout.

## Fit

- **Flow and navigation:** no new place. The overview `/profile` stays the entry; its rows
  open either a sheet (short settings) or the page they opened before (people, groups,
  areas, reminders: forms too long for a sheet). `/profile/language` stays as an address
  for old links and shows the same list.
- **Concepts:** nothing new. Language, appearance and "So bewerten wir" are the same
  settings and texts, only behind one row each. The fold "Akzentfarbe, Textgrösse, Texte"
  (declutter) is replaced by the appearance sheet, which holds all four look settings.
- **Design system:** two building blocks, added to the design README and `/design`:
  `SettingsRow` (icon or initial in a soft tile, value in grey, chevron; link or sheet
  trigger) and `SettingsSheet` (the existing bottom sheet with grabber, title centred,
  × on the right, scrolling body). Later stages and other settings reuse them.
- **Code architecture:** Razor components and one CSS file; no server, data or rating
  change. The way back from a choice reuses what exists: the cookie endpoints redirect to
  `returnUrl`, here `/profile?sheet=<id>`, and the page marks that sheet `data-open`, which
  `js/app.js` opens after the enhanced patch.

## Design

- Overview: section headings stay (household, others, guests, access, groups, app, about).
  People rows show their initial in the tile, groups the people icon, "add" rows a dashed
  tile with +. App: Sprache (languages icon, value: chosen language), Darstellung (sun,
  value: "Automatisch · Salbei"), Bereiche (grid), Erinnerungen (bell). "Über die App":
  So bewerten wir (info) opens the text and the disclaimer in a sheet.
- Sheets: language with a check mark on the chosen one; appearance with colour scheme,
  accent, text size and plain texts. A choice keeps the sheet open.
- News spots `text-size` and `plain-language` point at the Darstellung row,
  `about-rating` at the So bewerten wir row (tour.js picks the first visible target).

## Stages

| Stage | Slug | What | State |
|---|---|---|---|
| 1 | `settings-as-sheets` | grouped overview with icon tiles; language, appearance and "So bewerten wir" as sheets; `SettingsRow`, `SettingsSheet` | done |
| 2 | `settings-permissions` | a row "Berechtigungen" with the state of notifications and camera on this device ("erlaubt", "nicht erlaubt", "noch nicht gefragt", read in the browser through the Permissions API, progressively) and the way to change it (iPhone: Einstellungen → DAOlicious, or the browser's site settings) | done |
| 3 | `settings-person-sheets` | person page: diets and traits as chips with small icons (e.g. a crossed-out milk carton for lactose), each group as a `SettingsSheet`; own line icons in `Icon.razor` | done |
| 4 | `settings-book-tiles` | cookbooks (wish 40) and later collections as cover tiles with a count and a dashed "+" tile; needs a list of a household's books first | open, depends on a book list |

Stage 2 notes: the row "Berechtigungen" sits under App after Erinnerungen; its sheet
lists notifications and camera with their use and the state on the right. The server renders
every state hidden but "Unbekannt"; `js/permissions.js` shows the browser's state
(`Notification.permission` for notifications, the Permissions API for the camera, where the
browser knows the name) and follows `change` events while the page is open. The sheet never
asks for a permission: the features ask when they are used. The way to change it is one line
for the iPhone and one for the browser.

## Stage 3: person page

- The person page keeps one form and one "Speichern". Name and "Gehört zum Haushalt" stay on
  the page; every other group is a `SettingsRow` with its saved value (Portion, Unverträglich-
  keiten, Allergien und mehr, Eigene Erfahrung, Ernährung, Geschmack, Nährwerte when offered)
  and opens a `SettingsSheet` that sits inside the form, so a closed sheet still sends its
  fields. The rows show the saved state; a row whose sheet holds unsaved changes adds
  "Geändert, noch nicht gespeichert" once the sheet closes (`js/settings-sheets.js`). A field
  the browser finds invalid on "Speichern" opens its closed sheet, so the message shows instead
  of a silent block; the tolerated-amount stepper also clamps typed values. `?sheet=<sheet id>`
  opens a sheet on load (a recipe's "Ansehen" links to `person-own`). The common-cause redirect
  keeps `#ursachen`: that card stays on the page and confirms with a toast.
- `TraitFields` renders both halves (guest invitation form) or one (`Part`), so allergies and diet get
  sheets of their own. The common allergens and the diets carry a small line icon
  (`TraitIcons`, icons in `Icon.razor`: wheat, milk, egg, nut, peanut, bean, fish, leaf,
  sprout, utensils); a ticked chip shows the check mark in its place. Rarer traits stay
  name-only.
- Specs reach the fields through `openPersonSheet`, `closePersonSheet` and `savePerson`
  (`e2e/tests/fixtures.ts`); `person-sheets.spec.ts` taps the flow through.

## Test strategy

- `e2e/tests/settings-sheets.spec.ts`: rows open their sheets; a colour scheme and a
  language are chosen inside and the sheet stays open with the mark moved; × and Escape
  close. `text-size.spec.ts` and `plain-language.spec.ts` open the appearance sheet.
- `settings-permissions.spec.ts`: the row opens the sheet; granted permissions show
  "Erlaubt", a permission taken back while the sheet is open shows "Noch nicht gefragt".
- `a11y.spec.ts` checks the sheets of `/profile` (light and dark).
- Phone screenshots light and dark of the overview and each sheet.

## Risks

- A sheet that opens on load could surprise; it only opens with `?sheet=`, which only the
  way back from a choice inside it sets.
- WebKit could not run in the cloud; the sheet is the same native popover the app uses
  elsewhere, so the installed iPhone PWA behaves as with the other sheets.

## Out of scope

- Moving people, groups, access or reminders into sheets: their forms are long and have
  their own pages; they get the same row look only.
