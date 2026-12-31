# 0036. Several households: the household folder is the tenant, recipes join by membership

- Status: accepted
- Date: 2026-12-08

## Context
Wish 17 (decided 2026-12-08, [big-directions.md](../plans/big-directions.md#17-several-households-and-sharing)):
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
Design and stages: [docs/plans/households.md](../plans/households.md).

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
    brake stays. More machines or volume only with the maintainer.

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

## Amendment 2026-12-08 (wish 17b, part 1)
- **Decision 3, how pages get stores:** instead of a scoped `CurrentHousehold` injected into
  every page, component and endpoint, the store types themselves are registered per request
  (`Household/HouseholdSetup.AddHouseholds`): each resolution asks `HouseholdRegistry.For`
  for the request's household and returns that household's cached instance. Pages keep
  `@inject ProfileStore` and the like. Same boundary, no change to about 60 files that many
  open PRs touch. Registrations are transient (the registry caches the instances), so code
  without a request (start-up, background jobs, tests) resolves household one.
- **No app-wide service holds a household store:** `HouseholdRegistryTests` checks every
  singleton of the app instead of the architecture test named in Consequences; the
  architecture rule (no store constructed outside `Household/`) follows in 17b part 3,
  because the architecture tests are a protected path for the automation.
- **Preconditions for 17c** (before a second household can exist):
  - requests without an account resolve to household one and keep it for the request:
    the verdict API with a token, the passkey sign-in endpoints and the shared shopping
    link must resolve their household first (decision 6, `links.json`);
  - import jobs, start-up purge and re-rating carry the household id (17b part 2);
  - an account with an unknown household is signed out instead of getting a server error;
  - `accounts.json` still takes household one's gate; as the global account index it needs
    its own lock (or stays on household one's) — decide in 17c.

## Amendment 2026-12-08 (wish 17b, part 2)
- **Memberships as built:** `recipe_households (recipe_id, household_id, added_at)`, schema 6
  ([data contract](../data-contract.md)). Every ingest run (`create_schema`) gives each row
  without a membership a `home` one: the rows that existed when the table came, and rows an
  older ingest or a rollback wrote later. The read side also counts a row **without any membership** as household one's,
  and every row of a file without the table (an older file after a rollback of the ingest),
  so household one never loses a recipe to a missing migration step.
- **Read side:** `SqliteRecipeQuery` and `SqliteRecipeCommands` take an optional household;
  `SharedRecipes.For(id)` builds one reader per household of the shared DB (row cache per
  household), a household with a DB of its own (the agent's demo household) reads all its
  rows. `GetById` and `Variants` return nothing for another household's recipe, and the
  ingredient check counts and finds only the household's recipes. The filtered list is cached
  with the row cache (same file stamp). Still open: the ingredient name suggestions
  (`IngredientNames`) read every row, so another household's unusual ingredient names can be
  suggested (names only, never a recipe); each household reader parses its own copy of all
  rows (one shared unfiltered cache before 17c adds many households).
- **Purge:** a household's purge removes its membership; the row and its image go only when
  no household has it any more. `trash.py` skips a recipe in "refresh all" only when every
  household that has it marked it deleted (`households/<id>/recipe-extras.json` for others).
- **Writers:** `import_recipes`, `import_draft` take `--household` (default `home`);
  re-rating and "refresh all" add no membership. A link import of a recipe that is already
  stored and that anyone but the importing household alone has only adds the membership (no
  scrape, no scoring, the shared row stays as it is; decision 5); a recipe only the importing
  household has is fetched again as before. "Refresh all" carries the memberships over when a
  recipe lands under a new id (canonical URL changed). Editing (`import_draft`) a recipe that
  another household has too is refused for now (`SharedRecipeError`); writing a copy per
  household is open for 17c. Still open for 17c: the web app's import
  jobs pass the request's household (today every job imports for `home`, the only one).

## Amendment 2026-12-08 (wish 17b, part 3)
- **Decision 9 as built:** `Operations/HouseholdFiles` names one household's files (its
  folder, its people file, groups and every file of `DataFiles.NextToProfiles`).
  `HouseholdRegistry.Kept` lists the households whose data is kept: household one today,
  17c adds the ones of `households.json`. The agent's demo household is not kept: it is
  rebuilt from demo data after every start (ADR 0038).
- **Backup:** `/ops/backup` writes household one's files at the top of the bundle as before
  (old bundles and `deploy/restore-data.sh` keep working) and every further kept household's
  files under `households/<id>/`, the same layout as on the volume. `restore-data.sh` puts
  those back into `households/<id>/`. The recipe DB in the bundle holds every household's
  memberships, so a whole-volume restore brings them back too.
- **Export and ZIP restore** act on the request's household only: the ZIP holds its files
  and its recipes (the household's reader of the shared DB), the restore writes into its
  folder and keeps the replaced files in its own `restore-backup/`.
- **Still open:** recipe photos and import drafts stay in the data root, shared by all
  households (photo names are random, a recipe's photos follow its extras); moving them into
  the household folder belongs to 17c. The restore queues missing recipes as import jobs for
  `home` until import jobs carry the household (see the part 2 amendment).

## Amendment 2026-12-08 (wish 17c, in progress)
- **Index as built:** `Household/HouseholdIndex` reads `households.json`; an entry counts only
  when its directory is exactly `households/<id>`, so a hand-edited index cannot point at
  household one's folder. `HouseholdRegistry` builds a listed household on first use and keeps
  it; `Kept` lists them for the backup.
- **Invitations:** `Invitation.HouseholdId` (the inviter's, null = household one) and
  `Invitation.NewHousehold` (name). The new household is created when its first passkey is
  saved (`HouseholdInvites.Join`), so an unused link leaves nothing behind. Only accounts of
  household one may start a household; accounts see and end only their household's
  invitations.
- **Preconditions met:** an account of an unknown household is signed out
  (`UnknownHouseholdMiddleware`); requests with an extension or app token are pinned to that
  account's household before endpoint parameters are bound; import jobs carry the household
  (`--household` for link import and saved drafts); import drafts live per household
  (household one's stay next to the DB); the accounts index keeps household one's gate.
- **Decision 6 changed:** the public shopping share link asks the request's household, then
  every kept household in turn instead of a global `links.json`; with a handful of households
  this is cheaper than keeping a second index in step. Guest links are resolved the same way,
  the agent's demo household included. Revisit with 17f (public sign-up).
- **Account actions stay in the household:** removing another account works only for an
  account of the same household (`HouseholdInvites.MayRemove`), and "delete my account" counts
  only the own household's accounts, so no household is left without access. The agent key
  (ADR 0038) is app-wide and belongs to the operator: only accounts of household one see the
  card and may create, renew or revoke it (`HouseholdInvites.IsOperator`).

## Amendment 2026-12-08 (wish 17d)

Point 8 is partly in place. `HouseholdIsolationTests` (Web tests) checks, generically over
`HouseholdStores`, that every store of a household is its own instance with every path inside
its folder, that a request is served exactly its household's stores, that pages of the demo
household (ADR 0038) never show household one's data, and that writes of one household leave
the other's files unchanged. Still open: the architecture test (protected path, manual
thread) and the E2E with two signed-in households, which needs the invitation of 17c.

## Amendment 2026-12-08 (wish 17f, stage 1)
- **Sign-up limits** (decisions 7 and 10): `SignUpLimits` caps further households
  (default 20), open links that start a household per account (3) and accounts per
  household, open invitations for new accounts included (12; device links do not count).
  An open start link reserves its household, so a link already handed out can still be
  used; the redemption checks the household limit once more and creates nothing beyond it.
  The operator changes the numbers through configuration (`SignUp__Households` …), not code.
- Deleting a household, abuse handling and the cost check are later stages of 17f
  ([plan](../plans/public-readiness.md)).

## Amendment 2026-12-08 (wish 17e)
- **Sharing as built:** `IRecipeCommands.Share` adds the receiver's membership (an unclaimed
  row first gets household one's), `Household/RecipeSharing` copies the sender's note and
  categories where the receiver has none, copies photos under new names and records
  `SharedFrom` (sender, day, tolerated and answered counts) in the receiver's extras.
- **Who knows whom:** only household one and the households it started send to each other;
  there is no list of all households. 17f revisits this if sign-up goes public.

## Amendment 2026-12-08 (wish 17f, stage 2)
- **Deleting a household** ([plan](../plans/public-readiness.md#stage-2-delete-a-household-built)): an account
  of a further household deletes its own, an account of household one any further one (abuse
  case); household one and the demo household never. The household's name is typed to
  confirm. `HouseholdDeletion` removes, in this order, the recipe memberships (rows and their
  images only when no other household has them, decision 5; the one step that can fail, so a
  failure leaves the household as it was and deletable again), the accounts with their device
  links, tokens and invitations, the `households.json` entry (entries are no longer only
  added), the cached stores, its own photos and its folder last (best-effort after the entry
  is gone). Import jobs queued for a deleted household add nothing. Backups keep it about 14 days.
- **Cookies of deleted accounts**: `UnknownHouseholdMiddleware` signs out a sign-in cookie
  whose account no longer exists, so it never falls back to household one before the
  stamp check.

## Amendment 2026-12-31: `/ops` is for machines
- With a passkey, `/ops` answers only `GET /ops/status`, for accounts of household one (and
  `POST /ops/vitals` for every signed-in browser). All other `/ops` paths, new ones included,
  take the site password. The nightly backup and the watch use it already; people download
  their own household's data under Settings.
