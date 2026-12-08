# Open drafts on the import page

Status: implemented · Date: 2026-12-08 · Origin: automatic (backlog `import-open-drafts`, idea from #164)

## Problem and benefit

A draft read from a photo, PDF, text or post (ADR 0011), or an own recipe started by hand,
lives only behind its check page address. Leave the page (phone call, app switch, back
button) and the draft is lost from view, although the store keeps it for three days.
Reading a photo again costs a Claude call and time.

## Alternatives considered

- **Keep the drafts in "Recent" jobs only**: the extract job links to the draft, but the
  list holds five jobs of every kind and drops off quickly; it also cannot discard.
- **Delete the draft folder after saving** (instead of a marker): the status page's
  "Back to draft" after a failed save needs the folder, and a marker is a smaller change.
- **Autosave on every keystroke**: needs JavaScript and an endpoint; saving the typed text
  when "Save" fails a check is enough for now.

## Design

- `DraftStore.Open()` lists drafts that have a `draft.json`, carry no `saved` marker, no
  recipe `id` (edits and restores are saved right away) and are not an untouched empty own
  recipe; newest first, with the expiry (`last write + Lifetime`, same rule as pruning).
- `DraftStore.MarkSaved(id)` writes the `saved` marker; `ImportJobWorker` calls it after a
  successful `SaveDraft` job (a failure to write it is logged; the job still completes).
- Drafts with a `SaveDraft` job still queued or running are hidden from the list and cannot
  be discarded (`DraftSaving`, asks the in-memory job queue), so a save never loses its
  `draft.json` halfway.
- `POST /import/entwurf/verwerfen` (antiforgery via form binding) deletes an open draft and
  goes back to `/import`; drafts being saved or already saved stay.
- UI: `Components/UI/ImportOpenDrafts.razor` on the import page, between the link form and
  "More ways". Row: title (or "Recipe without a title"), source and "kept until"; the row
  opens the check page; "Discard" asks once more (`details.confirm`, as in access removal).
- The check page now keeps what was typed when "Save" fails a check (`KeepTyped`): every
  field that is filled in and parses replaces the stored one, an emptied title or line list
  does not wipe what was read. Rewriting `draft.json` touches the folder, so "kept until"
  and the order follow the last edit.
- "Kept until" is shown as a date in the household's time zone.

## Architecture

Web project only (import infrastructure + a UI component). Plain file reads in the store,
no ingest change, no data contract change, runtime path stays offline.

## Test strategy

Unit tests `DraftOpenTests` (listing rules, marker, expiry, order, worker marks only on
success); Playwright `import-open-drafts.spec.ts` on the phone (start, leave, continue,
discard with confirmation, draft gone).

## Risks

Low. Old drafts saved before this change have no marker and show as open until they expire
(at most three days); discarding them is harmless. Saving one of them again re-imports it
(and brings the recipe back from the trash); accepted for this short transition window.

## Acceptance criteria

- Unsaved drafts show on `/import` with continue and discard; saved ones do not.
- Discard needs a confirmation and removes the draft.
- Nothing shows when there are no open drafts.

## Out of scope

Autosave while typing; drafts per person (the household shares the import page).
