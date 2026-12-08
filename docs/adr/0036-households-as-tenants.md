# 0036. Several households: the household folder is the tenant, recipes join by membership

- Status: accepted (decision 3 built 2026-12-08, see the note at the end)
- Date: 2026-12-08

## Context
Wish 17 (Marvin, 2026-12-08, [big-directions.md](../plans/big-directions.md#17-several-households-and-sharing)):
family and friends get households of their own and can share vetted recipes; the step
towards a public app. Today there is exactly one household:

- ADR 0027 groups the household's JSON files in one `HouseholdFolder` with one gate and
  already planned `households/<id>/` with the same file names; every store is still a
  singleton built in `Program.cs` from that one folder.
- ADR 0015 gives every person an account with passkeys, all accounts are equal and see the
  same data (decision 6: "one household").
- The recipe DB (`recipes.db`) holds every imported recipe once; delete, trash and import
  act on it as a whole. Photos (`recipe-photos/`) and import drafts (`import-drafts/`) sit
  next to the DB, not in the household folder.
- Two unauthenticated entry points exist: the shopping share link (`shopping-share.json`)
  and the verdict API with one configured token (`ApiTokenOptions`, the browser extension).

The open question of the architecture review (2026-12-07) is the same: stores are
singletons, so a second household has nowhere to go and nothing proves isolation.
Design and stages: [auto-2026-12-08-households-design.md](../plans/auto-2026-12-08-households-design.md).

## Decision
1. **The household folder is the tenant boundary.** Everything a household owns lives in
   its folder: people, groups, lists, plans, diary, markets, notes, extras, photos and
   import drafts. Nothing personal lives outside a household folder; the operator files
   (`ops/`, error journal, feedback) stay global and contain no household content.
2. **Nothing on the volume moves.** The existing data directory stays where it is and
   becomes household one (`id = "home"`); new households get `households/<id>/` with the
   same file names (`<id>` random, 10 base32 characters). A small global index,
   `households.json` in the data root, lists `{ id, name, directory, createdAt }`; a
   missing index means "only home". Photos and drafts of household one stay in their
   current directories; new households keep them inside their folder. No migration copies
   or deletes production files.
3. **Stores are resolved per request, not as singletons.** A `HouseholdRegistry`
   (singleton) owns one `Household` per id: its `HouseholdFolder`, gate and the store
   instances (created once and cached, so per-file caches and the gate survive). A scoped
   `CurrentHousehold` comes from the signed-in account (decision 4). Pages, components and
   endpoints take stores from `CurrentHousehold`, never from the DI root. Background jobs
   (import, re-rating) carry the household id in their job record and resolve through the
   registry.
4. **Accounts belong to exactly one household.** `accounts.json` stays in the data root and
   becomes the global account index (sign-in happens before the household is known);
   every account gets `householdId` (missing = `home`). Passkeys, device links and
   invitations stay as in ADR 0015; an invitation carries the household it joins, or
   `new` for "start a new household" (decision 7). The person links (`forProfileId`)
   refer to people in that household only.
5. **Recipes stay in one DB and join a household by membership.** Ingest is expensive and
   its result is the same for every household (ADR 0001), so an enriched recipe is stored
   once. A new table `recipe_households (recipe_id, household_id, added_at)` says which
   household has it. The runtime query (`IRecipeQuery`) filters by the current household's
   membership; per-person verdicts stay computed at runtime as today. Importing a URL a
   household does not have yet adds a membership; if the recipe is already in the DB (the
   same source), no new ingest runs. Deleting or trashing removes the membership; the row
   and its photos go only when no household has it any more. Own recipes from photos, PDF
   or text (ADR 0011) are memberships like any other and therefore private to the
   household. Existing rows get a membership for `home` (additive migration, versioned
   contract, ADR 0026).
6. **Unauthenticated links resolve to one household.** Share links and API tokens are
   stored as hashes in the household that created them, and a global lookup
   (`links.json` in the data root: hash prefix to household id) finds the household
   without scanning every folder. The configured extension token keeps working for
   `home`; other households create their own token in settings, no new Fly secret.
7. **Creating a household is an invitation.** A signed-in account of `home` (the operator
   household) can create an invitation "for a new household"; whoever registers a passkey
   with it becomes the first account of a fresh household with an empty folder. Inside a
   household all accounts stay equal (ADR 0015). Sign-up limits, abuse handling and
   deleting a household are wish 17f, not this ADR.
8. **Isolation is tested, not hoped for.** An architecture test fails when a type outside
   `Household/` constructs a `HouseholdFolder` or a store, or when a page or endpoint
   injects a household store from the root container. An E2E test with two households
   checks that lists, recipes, photos, share links and the API never cross over.
9. **Backup, export and restore work per household.** The daily backup writes every
   household's files and the global indexes; export and ZIP restore act on the current
   household only (its folder plus its memberships). `deploy/restore-data.sh` restores the
   whole volume as today.
10. **Still one Fly machine.** All households share the one machine and volume; the cost
    brake stays. More machines or volume only with Marvin.

## Consequences
- `Program.cs` registers the registry and `CurrentHousehold` instead of eleven singletons;
  every page that injects a store today changes its injection once (17b). That is the
  biggest change, done in one stage with the architecture test switched on in the same PR.
- `IRecipeQuery` and `IRecipeCommands` gain a household parameter; the Python side writes
  memberships at import (data contract change, skill `change-schema`). Python jobs started
  by the web app get the household id as an argument.
- Recipe extras (notes, favourites, tags, photos) are already per household (they live in the
  folder), so two households can rate and annotate the same recipe independently.
- Deleting is a `deletedAt` mark in the household's `recipe-extras.json` today, which
  `trash.py` reads next to the DB. With memberships the mark removes that household's
  membership; `trash.py` removes a row only when no membership is left, and reads the
  extras of every household folder.
- One household keeps working exactly as today when no second one is created: the index
  is missing, every account is `home`, every row has a `home` membership.
- Sharing a recipe with another household (17e) becomes "add a membership plus copy the
  chosen extras", no copy of the recipe row.

## Rejected alternatives
- **Separate `recipes.db` per household**: clean isolation, but every import of the same
  portal recipe would be ingested and paid for again, re-rating runs per DB, and sharing
  needs a cross-DB copy. Membership gives the same isolation for reads with one ingest.
- **`owner` column on `recipes` instead of a membership table**: two households importing
  the same URL would need two rows (double ingest) or a shared owner; sharing would copy
  rows. A membership table is one more table and none of these problems.
- **Moving the existing data into `households/home/`**: tidier on disk, but it moves every
  production file, breaks `restore-data.sh` and old backups, and is an irreversible data
  change for no user benefit. The registry maps `home` to the existing directory instead.
- **One SQLite `household.db` with a `household_id` column** (revisits ADR 0027): real
  transactions, but changes every store, the backup, export, restore and the Python reader
  at once. Still worth revisiting if households start writing into each other's data.
- **Household from a subdomain or path prefix** (`/h/<id>/…`): leaks the household in
  every URL and still needs the account check; the account already says which household.

## Implementation note (2026-12-08, stage 17b part 1)
Decision 3 is built without touching every page: `HouseholdServices` builds each household's
stores in a service provider of its own (one instance per household, so caches and the gate
survive), and the root container registers every type of `HouseholdServices.Types` as a
*scoped* forward to the request's household (`CurrentHousehold`). Pages and endpoints keep
injecting `ProfileStore` and friends. Services built only from stores (verdict audience,
recipe trash, ingredient check) are scoped in the root, so they always see the request's
stores. A test pins that no household type is a root singleton. A household names its own
recipe DB in `HouseholdSetup`; `home` keeps `recipes.db`. Recipe memberships (decision 5)
follow with the first household that shares the DB.
