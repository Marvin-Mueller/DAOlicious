# Backup, export and restore per household (wish 17b, part 3)

- Status: built (part 3 of 17b), stacked on #314 (part 2, recipe memberships)
- Date: 2026-12-08
- Origin: automatic (developer agent), wish 17b·· `households-backup`, ADR 0036 decision 9,
  [households folders plan](auto-2026-12-08-households-folders.md)

## Problem and benefit
Part 1 resolves every store per household and part 2 gives recipes a household. Backup,
"Download everything" and "Restore from the ZIP" still read and write the folder of the
start-up configuration, which is household one's. Once a second household exists (17c),
its data would be missing from the daily backup, and its people downloading or restoring
would get or overwrite household one's files. This stage puts the tenant boundary into the
three data paths before 17c creates a second household. For the one household today nothing
changes: same bundle layout, same ZIP.

## Alternatives considered
- **One bundle per household** (`/ops/backup?household=<id>`): the daily backup workflow in
  `DAOlicious-data` would have to learn the list of households and run several downloads;
  one bundle with the same layout as the volume stays one artifact and one restore.
- **Everything under `households/<id>/`, household one included**: breaks
  `restore-data.sh` for old bundles and the CI check of every backup; household one stays at
  the top, as its folder is the data root (ADR 0036 rejected moving it).
- **Pass `OpsPaths` and a household id**: `OpsPaths` describes the app's files (DB, caches,
  images); a household's files are a separate thing, so they get their own small record.

## Fit
1. **Flow and navigation:** nothing visible; the privacy page's download and restore keep
   their place and texts, they now act on the signed-in person's household.
2. **Concepts:** no new store or file. `HouseholdFiles` only names the files that
   `HouseholdStores` already reads (folder, people file name, `DataFiles.NextToProfiles`),
   and `HouseholdRegistry.Kept` is the registry's existing knowledge of households.
3. **Design system:** n/a.
4. **Code architecture:** stays in `DAOlicious.Web/Operations` (data paths) and
   `Household/` (registry). Export and restore lose their hand-built file lists
   (`Target(paths, configDir, name)`) in favour of one place that lists a household's files.

## Design
- `Operations/HouseholdFiles(Id, Directory, ProfilesPath)`: `Of(HouseholdStores)`,
  `Of(OpsPaths)` (household one from the start-up configuration), `All()` (name in bundle or
  ZIP, path on disk), `PathOf(name)`, `GroupsPath`.
- `HouseholdStores.ProfilesFileName`: the configured people file name, kept for the above.
- `HouseholdRegistry.Kept`: households whose data is kept (household one; the demo
  household is rebuilt every start and is left out).
- `BackupArchive.Write(paths, households, includeImages, output)`: household one at the top,
  others under `households/<id>/`. `/ops/backup` passes `registry.Kept`.
- `DataExport.Write(household, version, …)` and `DataRestore.Restore(household, …)`; the
  endpoints pass `HouseholdFiles.Of(registry.For(request))`. Restore's `restore-backup/`
  lives in that household's folder.
- `deploy/restore-data.sh`: puts `households/<id>/*.json` back into the same folder on the
  volume, keeping the old versions in `/data/backups`.
- ADR 0036: dated amendment for decision 9 as built; `docs/architecture.md` row updated.

## Architecture
Only `DAOlicious.Web` and the restore script change. No runtime cost (paths only), no
network, domain untouched. The recipe DB in the bundle already carries every household's
memberships (part 2), so the backup needs nothing extra for them; the export's
`recipes.json` reads through the household's reader of the shared DB, so it holds exactly
the household's recipes.

## Test strategy
- `HouseholdBackupTests`: files of a household with a configured people file; the start-up
  paths name the same files as household one's stores; `Kept` leaves the demo household
  out; the bundle has household one at the top and a second household under
  `households/<id>/` and nothing crosses over; export of household two holds only its
  people, and restoring it writes only into household two's folder (and its
  `restore-backup/`).
- Existing export, restore, ops backup and data-file tests stay green with the new
  signatures, which shows the one-household case is unchanged.

## Risks
- A future data file that is not JSON would be skipped by the households loop of
  `restore-data.sh` (`*.json`); `DataFilesTests` keeps every listed file in the top-level
  loop, and every store today writes JSON.
- Stacked on #314: if part 2 changes, this branch merges it in; it touches none of part 2's
  files.

## Acceptance criteria
- With one household the bundle, the ZIP and the restore behave exactly as before.
- A second kept household's files are in the bundle under `households/<id>/` and come back
  with `restore-data.sh`.
- Export and restore never read or write another household's folder.

## Out of scope
- Recipe photos and import drafts per household folder (17c, noted in the ADR amendment).
- Import jobs of the restore carrying the household (part 2's open point).
- The architecture rule "no store constructed outside `Household/`" (protected tests, manual
  thread).
