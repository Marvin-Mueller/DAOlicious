# Settings: one pattern for every setting

Live since 2026-12-12 (wish 49l). Look and parts: "Settings row and sheet" in the [design
README](../design/README.md).

- **A row shows the saved value and opens one thing.** `SettingsRow` opens a sheet for a short setting
  (`Sheet=`) and a page for a long form (`Href=`: groups, areas, history).
- **A choice inside a sheet is a plain link** that sets a cookie and comes back with `?sheet=<id>`. The
  page marks that sheet `data-open`, `js/app.js` opens it after the patch, and the check mark moves in
  front of the person. A sheet never opens on load for another reason. `/profile/language` stays as an
  address of its own.
- **Permissions** (`SettingsPermissionsSheet`, `js/permissions.js`): notifications and camera with the
  state the browser reports, followed while the page is open. Where the browser does not tell, it says
  "Unbekannt". The location is a switch without a state ("list opens in the shop", `js/in-store.js`),
  because Safari reports "not asked yet" for it also where it is allowed. Nothing in the sheet asks for
  a permission, the features ask when they are used; switching this one on is such a use and asks for
  the location right there.
- **Person page**: one form, one "Speichern". The sheets sit inside the form, so a closed sheet still
  sends its fields. A row whose sheet holds unsaved changes says so (`js/settings-sheets.js`). A field
  the browser finds invalid opens its closed sheet, otherwise saving would fail without a word.
  `TraitFields` renders allergies and diet together (guest form) or apart (`Part`). Only common
  allergens and the diets carry an icon (`TraitIcons`).
- Browser tests reach the fields through `openPersonSheet`, `closePersonSheet` and `savePerson`
  (`e2e/tests/fixtures.ts`).
