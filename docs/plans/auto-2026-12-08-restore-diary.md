# Restore the diary from the ZIP

- Status: implemented (automated)
- Date: 2026-12-08
- Origin: backlog entry `restore-diary` (idea from #136)

## Problem and benefit

"Download everything" puts the diary entries the downloader may see into the ZIP
(`food-diary.json`, ADR 0025), but "Restore from the ZIP" (#136) skipped the diary on
purpose: it is health data and must never reach someone who may not see it. After a move
to a fresh instance the diary, often the most valuable data for the doctor, was lost.

## Alternatives considered

- **Write `food-diary.json` like the other files**: would hand every exported entry to the
  household, also entries of a person linked to another account. Rejected (ADR 0025).
- **Replace the person's diary (snapshot)**: a restore from an older ZIP would delete newer
  entries. Adding missing entries by id never loses data and makes a second restore of the
  same ZIP harmless.

## Design

- `DataRestore`: reads `food-diary.json` from the ZIP (same size limit and JSON check as
  the other entries, same serializer options as the export) into `RestoreResult.Diary`; it
  still writes no diary file itself.
- `DiaryStore.Restore(entries, people, now)`: under the store's gate (the household gate in
  production) adds entries of the allowed people that are not there yet (same id), cleaned
  like new entries; entries past `KeepDays` are not taken. Returns the count.
- `DataRestoreEndpoints`: after the files are back, the allowed people are
  `DiaryAccess.Visible(context, people.GetAll())` (the restored people, the signed-in
  account), then `diary.Restore`. The redirect carries `tagebuch=<n>`.
- `DataRestoreForm.razor`: the success notice adds "n diary entries are back (only of people
  whose diary you may see)". The form's hint mentions the diary. Texts in all five languages.

## Architecture

Web project, Operations and Diary areas; no new file, store or contract. Runtime path:
file reads and writes only.

## Test strategy

`DataRestoreTests`: export with diary, restore returns the entries but writes no file;
`DiaryStore.Restore` adds only allowed people, skips existing ids and entries too old,
keeps foods, second restore adds nothing; export without diary gives no entries.
Existing E2E `data-restore.spec.ts` covers the form (no new control).

## Risks

Health data: the filter reuses `DiaryAccess`, the single place every diary page asks.

## Acceptance criteria

- After a restore, the restoring account finds the diary entries it may see again; nobody
  gets entries of a person linked to another account.

## Out of scope

Restoring own recipes (`restore-own-recipes`, separate PR), sign-in data, the shared link.
