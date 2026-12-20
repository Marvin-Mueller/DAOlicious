# Several households: design (wish 17a)

- Status: stages 17b to 17e and 17f stages 1 to 3 live; later stages of 17f open (feature map). Decision in [ADR 0036](../adr/0036-households-as-tenants.md)
- Date: 2026-12-08
- Origin: automatic (developer agent), Maintainer wishes row 17a in `docs/automation/ideas.md`,
  direction in [big-directions.md](big-directions.md#17-several-households-and-sharing)

## Problem and benefit
Family and friends with their own intolerances want the app too, with their own people,
lists and recipes, and they want to pass on recipes that have proven themselves. Today the
app knows exactly one household: every store is a singleton on one folder, every account
sees everything, and every imported recipe is visible to everyone. Before any code for
17b to 17f, the tenant boundary has to be clear so that no later stage leaks data between
households.

## Alternatives considered
- **One app instance per household** (a second Fly app): perfect isolation, but double the
  cost, double the deploys and no sharing between households. Rejected (cost brake).
- **Separate recipe DB per household**: double ingest for the same portal recipe, sharing
  becomes a cross-DB copy. Rejected in the ADR.
- **Owner column on recipes**: the same recipe in two households needs two rows. Rejected
  in favour of a membership table.
- **Moving today's data into `households/home/`**: irreversible production move for no
  user benefit. Rejected; the registry maps `home` to the existing directory.

## Fit
1. **Flow and navigation:** nothing new in the tab bar or the header. A household is
   invisible as long as there is one. Creating a household lives where invitations live
   today: Settings → a person's page → access (`PersonAccess`) and the settings overview's
   access section (`AccessOverview`). The invitation sheet gets one choice, "into our
   household" (today) or "start their own household" (new, only for accounts of `home`).
   The invitee lands on the existing `InvitationPage` and registers a passkey as today.
   The household's name shows once, at the top of the settings overview, only when more
   than one household exists.
2. **Concepts:** no second notion of "household". The `HouseholdFolder` of ADR 0027 becomes
   the tenant; accounts (ADR 0015) gain the household they belong to; invitations stay the
   only way in; sharing (17e) reuses recipe extras and adds a membership. The default
   group "household" (ADR 0006) keeps its meaning inside one household.
3. **Design system:** no new pattern. The invitation choice is the existing segmented
   control (`.segmented`) inside the invitation sheet; the household name is a section title.
4. **Code architecture:** the singletons in `Program.cs` are the part that does not fit. It
   is restructured first (17b), before any feature uses a second household: a
   `HouseholdRegistry` plus a scoped `CurrentHousehold`, the recipe membership table as a
   versioned contract change (ADR 0026), and an architecture test that keeps it that way.

## Design
### Data
- Data root (unchanged location): `recipes.db`, `accounts.json` (now the global account
  index with `householdId`), new `households.json` (index of households), new `links.json`
  (hash prefix of share links and API tokens to household id), `ops/`.
- Household `home`: the existing data directory as today (profiles, groups, every file of
  `DataFiles`, `recipe-photos/`, `import-drafts/`).
- Further households: `households/<id>/` with the same file names, including
  `recipe-photos/` and `import-drafts/` inside the folder.
- `recipes.db`: new table `recipe_households (recipe_id TEXT, household_id TEXT,
  added_at TEXT, PRIMARY KEY (recipe_id, household_id))`; migration adds `home` for every
  existing row; contract version bumped (ADR 0026).

### Request flow
1. Sign-in resolves the account from `accounts.json`; its `householdId` (default `home`)
   is stored in the auth cookie as a claim.
2. A scoped `CurrentHousehold` reads the claim and asks the `HouseholdRegistry` for the
   `Household` (folder, gate, stores). Unknown id: sign out.
3. Share links and the API token resolve the household through `links.json`, then the
   same registry.
4. Import jobs and Python helpers get `--household <id>` and the household's directory;
   the Python side writes the membership with the recipe.

### What a second household sees
Its own people, groups, lists, plan, diary, markets, notes and recipes; the shared parts
are only the knowledge base, the news and the roadmap. Recipes another household imported
are invisible until shared (17e).

## Stages (rows in `ideas.md`, unchanged)
| Row | Stage | Content |
|---|---|---|
| 17a | this PR | ADR 0036 and this plan |
| 17b | `households-folders` | registry, `CurrentHousehold`, stores per request, account `householdId`, recipe memberships (schema + query + import + delete), backup per household, architecture test |
| 17c | `households-invite` | "start their own household" in the invitation sheet, `households.json`, empty folder, first account |
| 17d | `households-isolation` | E2E with two households (lists, recipes, photos, share link, API), extra architecture rules |
| 17e | `households-share-recipes` | send a recipe with chosen extras to an account of another household: membership plus copied extras |
| 17f | `public-readiness` | disclaimer, privacy text, sign-up limits, delete a household, cost check |

## Architecture
- `DAOlicious.Web/Household/`: `HouseholdRegistry`, `Household`, `CurrentHousehold`,
  `HouseholdIndex` (`households.json`), `LinkIndex` (`links.json`). Stores keep living in
  their feature folders and take a `HouseholdFolder` (ADR 0027).
- `DAOlicious.Data` (SQLite): `recipe_households` in the query and the commands;
  `IRecipeQuery`/`IRecipeCommands` take the household id (Razor pages keep going through
  interfaces, ADR 0004).
- Ingest (Python): writes the membership; `trash.py` deletes a row only without
  memberships. Runtime stays read-only and without network or LLM (ADR 0001).
- Domain: unchanged; verdicts stay per person and do not know households.

## Test strategy (for the stages)
- Unit: registry returns the same `Household` per id, unknown ids refused, account without
  `householdId` is `home`, membership filter in the query, delete keeps a row other
  households still have.
- Python: contract test for `recipe_households`, migration adds `home`, `trash.py` keeps
  shared rows.
- Architecture: no `HouseholdFolder` or store constructed outside `Household/`, no store
  injected from the root container into pages or endpoints.
- E2E (17d): two households side by side, each sees only its own data; share link and API
  token stay inside their household.

## Risks
- **Missed singleton**: a store left as singleton would show household one's data to
  everyone. Mitigation: architecture test in 17b itself, E2E in 17d before 17c is used.
- **Contract change on the live DB**: additive table plus a backfill; verified on a copy of
  the backup in CI (existing contract tests).
- **Python helpers with the wrong folder**: every helper gets the household directory as an
  explicit argument, no "next to the DB" default for household files.

## Acceptance criteria (for this PR)
- ADR 0036 states the tenant boundary, data layout, request flow, recipe membership,
  links, backups, isolation tests and the cost limit.
- The plan lists fit, stages and tests so that 17b to 17f can be built without new
  structural decisions.

## Out of scope
- Any code. Public sign-up, deleting households, billing (17f or never). Moving data
  between households. Shared shopping lists across households.
