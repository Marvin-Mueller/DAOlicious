# Ready for the public (wish 17f)

- Status: stage 1 built (#338), stage 2 built; stage 3 open
- Date: 2026-12-08
- Origin: automatic (developer agent), the maintainer's wish 17f in `docs/automation/ideas.md`;
  scope from [big-directions.md](big-directions.md#17-several-households-and-sharing) and
  [the households design](households.md)

## Problem and benefit
With 17c, an account of household one can hand out links that start new households. On a
public app that link is the only door, and the app runs on one Fly machine with a 1 GB
volume and no spend cap (ADR 0036 decision 10). Nothing stopped a household from inviting
a hundred accounts or an operator account from creating households without end, and the
privacy page still talked as if everyone were in the same household as the operator.

## What 17f asks, and what already exists
| Part | State |
|---|---|
| Mandatory disclaimer | "no medical promise" lives under "So bewerten wir" (linked from every traffic light, help and articles). The one-time card on the list and recipe page was dropped on 2026-12-10 to declutter the first screens (the maintainer). **Stage 1**: confirm it once when a new household signs up. |
| Privacy text for third parties | **stage 1**: a "Who runs the app" item under "What the app stores" |
| Sign-up limits | **stage 1**: `SignUpLimits` (households, open start links per account, accounts per household) |
| Delete a household | **stage 2** (below) |
| Abuse handling | stage 3 (below) |
| Cost check on the one machine | stage 3 (below) |
| "What can I eat?" lists foods with a histamine conclusion | before strangers can use the app: written permission of the SIGHI list's authors, or the histamine part goes ([ADR 0090](../adr/0090-what-a-food-overview-may-show.md)) |
| The nightly search reads Migusto, whose terms leave only private use open, and Swissmilk, which has none | must be off before strangers can use the app. Off by itself as soon as a second household exists (`HouseholdOnlyPortals`, [ADR 0094](../adr/0094-discover-recipes-at-night.md)); before going public also take it out of the configuration |
| The market line and tiles show the chains' logos, which are trademarks | must be off before strangers can use the app. Off by itself as soon as a second household exists (`MarketLogos`, [market logos](../features/market-logos.md)); before going public also take the folder out of the configuration, or have each chain's written permission |
| Link import: connect to the checked IP instead of resolving the host again (DNS rebinding; review of #50) | before going public, not built |

## Alternatives considered
- **Open self sign-up with a captcha**: rejected for now: invitations stay the only door
  (ADR 0036 decision 7); a captcha would be a third-party service with its own privacy text.
- **Limits as constants**: rejected: the operator may need to raise them without a PR, so
  they come from configuration with safe defaults (no new secret, plain env values).
- **Counting only created households, not open links**: a handed-out link would then fail
  when it is used; counting open start links as taken slots keeps every link usable.

## Fit (developer.md 4b)
1. **Flow:** no new page. The limits show where the links are made: "Other households"
   in Settings (17c) and "Access" on a person's page. When a limit is reached, the form or
   button is replaced by a quiet hint in the same place; open links stay listed and can be
   ended to free a slot.
2. **Concepts:** no new term: "household", "link", "account" as in 17c. The limits are one
   record next to `HouseholdInvites`, not a second invitation model.
3. **Design system:** existing `.hint` text; no new pattern.
4. **Architecture:** `SignUpLimits` lives in `Household/` with the other tenant rules,
   registered once in `HouseholdSetup` (no growth in `Program.cs`); the checks are pure
   functions over counts, the endpoints and components only ask. ADR 0036 gets an amendment.

## Design (stage 1)
- `Household/SignUpLimits.cs`: record with `Households` (20), `OpenStartLinks` (3),
  `AccountsPerHousehold` (12), read from the `SignUp` configuration section; invalid or
  negative values keep the default.
- `HouseholdInvites.MayCreateStartLink` / `MayInviteAccount` count from `households.json`
  and the open invitations; `Join` refuses to create a household beyond the limit (then no
  account is made, the existing "link no longer valid" path).
- `/account/invite-household` and `/account/invite` refuse beyond the limits (redirect back
  without a link); `HouseholdsPage.razor` (`/profile/households`) and `PersonAccess.razor` show a hint instead of
  the form.
- Privacy page: `Privacy.Stored.Operator` in all five locales.

## Stage 2: delete a household (built)
Since 17c, household one can hand out links that start new households, and stage 1 capped
how many. What was missing was a way out: an invited household could not leave and take its
data with it (privacy, and the 1 GB volume), and household one could not remove a household
that misbehaves or was created by mistake.

### Alternatives considered (stage 2)
- **Pause instead of delete**: that is stage 3 (abuse handling); a pause alone keeps the
  data on the volume, so the person's wish to leave would still need a manual step.
- **Soft delete with an undo period** (like recipes, 7 days): a deleted household would then
  still count against the limits and keep its folder; the backups already keep it about
  14 days, which covers the "by mistake" case without a second mechanism.
- **A confirmation sheet**: the settings use `<details class="confirm">` for "Delete my
  account"; the same pattern plus a typed name keeps one destructive pattern in Settings.

### Fit (stage 2)
1. **Flow:** the households page of Settings (`/profile/households`, earlier the section `#haushalte`) is the one place for
   households. For household one it already lists "Other households" (links); it now also
   lists the households themselves, each with "Delete household". For an invited household
   the same section shows "Your household" with its name and "Delete household" (before, the
   section did not show at all for them). No new page, tab or menu item.
2. **Concepts:** no new term: "household" and "account" as in 17c. The confirm word is the
   household's name (its id when it has none).
3. **Design system:** the existing confirm step (`details.confirm`, quiet danger summary,
   secondary danger button) as in "Delete my account", plus a text field; one small
   stylesheet `css/households.css` for spacing.
4. **Architecture:** `Household/HouseholdDeletion` (rules and the ordered delete) next to the
   other tenant code, registered in `HouseholdSetup`; the endpoint in its own file
   (`HouseholdDeleteEndpoints`), one line in `AccessEndpoints`. The recipe side is one method
   in `DAOlicious.Data` (`SqliteRecipeCommands.DeleteAll`) reusing the per-recipe purge. ADR
   0036 gets an amendment.

### Design (stage 2)
- **Who** (`HouseholdDeletion.MayDelete`): any account of a further household deletes its
  own; an account of household one deletes any further one. Household one and the agent's
  demo household are never deletable.
- **Confirmation** (`IsConfirmed`): the typed text must match the name (case and outer spaces
  ignored); otherwise nothing happens and an error notice says so.
- **Order** (`HouseholdDeletion.Delete`): read the household's own photo names; purge its
  recipe memberships in the shared DB (rows only when no other household has them; repeated
  until none is left, so one added meanwhile goes too). This is the only step that can fail
  (busy or broken DB): then nothing else has happened, the person sees an error notice and
  can delete again. Then remove its accounts with their device links and tokens, invitations
  into it and those its accounts made (`AccountStore.DeleteHousehold`); drop the
  `households.json` entry; forget the cached stores (`HouseholdRegistry.Forget`); delete the
  downloaded images of purged rows and its own photos (best-effort, logged); delete its
  folder last under the household's gate. A repeated or parallel delete changes nothing and
  shows no success notice. Import jobs still queued for the household fail quietly instead of
  adding a recipe to a deleted id or to household one.
- **Signed-in sessions**: deleting your own household signs you out (with `Clear-Site-Data`)
  and lands on the sign-in page with a notice. Other devices of the deleted accounts:
  `UnknownHouseholdMiddleware` now also signs out a cookie whose account no longer exists.
  Before, such a cookie counted as household one's until the next stamp check (5 minutes),
  which would have shown household one's data to a deleted account.
- **Texts**: privacy page "Deleting" gets "A whole household"; help "Can friends or family use
  the app too?" names the delete; five languages.

### Test strategy (stage 2)
- Data: `DeleteAll` removes the household's memberships, keeps shared rows and their images,
  deletes rows only it had; refused for household one.
- Web: `HouseholdDeleteTests` (other households and household one untouched, accounts and
  invitations, photos, folder, index, registry; refusal for home, demo and unknown ids; the
  rules; a cookie of a deleted account is signed out).
- E2E (`accounts.spec.ts`, phone): the invited household sees "Your household", a wrong name
  deletes nothing, its name deletes it and signs out; household one sees the household listed
  and then gone.

### Risks (stage 2)
- Irreversible for the household: hence the typed name, the explicit text, and the backups
  (about 14 days) as the operator's way back.
- A request of the deleted household that is still running may write a file after the folder
  is gone; the folder is deleted under the household's gate, and the household is no longer
  in the index, so such a file would be an orphan in `households/`, never read.

### Acceptance criteria (stage 2)
- An invited household's account deletes its household after typing its name; it is signed
  out; its accounts, folder, own photos and recipes only it had are gone; other households and
  household one are unchanged.
- Household one's account deletes another household from "Other households".
- A wrong name deletes nothing.

## Stage 3: abuse handling and cost check
| Part | State |
|---|---|
| 1. Capacity in `/ops/status` | built |
| 2. Overview and pause in "Other households" | next, after stage 2 has landed (same component as the delete) |

- **Part 1:** `/ops/status` reports the further households against the sign-up limit and
  the volume's use, so the live check and the maintainer see when the one machine gets tight; no new
  machine, no autoscaling, more volume only by the maintainer.
  - `Operations/CapacityCheck.cs` (pure): `HouseholdPercent`, `DiskUsedPercent`,
    `HouseholdsTight`, `DiskTight`, `Tight` (80 %); `FolderSize.Of(dir)` beside it (0 for a
    missing or unreadable folder).
  - `/ops/status`: `households { count, limit, accountsPerHousehold, largest[5] { id,
    createdAt, bytes } }` and `capacity { householdPercent, diskUsedPercent, tight }`; ids
    and sizes only, never names or content. Access unchanged (site password or agent key,
    ADR 0038); runtime reads only the index file and folder sizes.
  - `scripts/live-check.sh` prints one `WARN capacity tight …` line; exit code unchanged.
  - Rejected: an alert of its own when tight (the scheduled ops check and the live check
    already read `/ops/status`); failing the live check when tight (tight is the maintainer's
    decision, not a broken deploy).
  - Tests: `CapacityCheckTests` (thresholds, unknown volume, folder size),
    `OpsEndpointTests` (a created household shows with id and size, never its name).
  - Risk: summing a large household folder costs some file system calls per status
    request; acceptable while households are few and only the five largest are listed.
- **Part 2:** household one sees per household created, accounts, recipes and folder size;
  can pause a household (sign-in refused with a clear text) or delete it (stage 2).

## Test strategy (stage 1)
- `SignUpLimitsTests`: pure rules, configuration parsing, `Join` beyond the limit, counting
  of open links per account and per household (device links excluded).
- Existing `HouseholdInviteTests` stay green (default limits).
- No new interactive control: the hint replaces existing controls, so no new E2E.

## Risks
- A limit set too low blocks the maintainer's own family: defaults are generous for a private app
  and can be raised by configuration.
- Counting is not under one lock with the creation; two simultaneous links can overshoot
  by one. Acceptable for a sign-up brake (the volume is not at risk from one household).

## Acceptance criteria
- With 20 further households (or 20 minus open start links), "Other households" shows the
  hint and the endpoint makes no link; a used link beyond the limit creates nothing.
- A household with 12 accounts and open invitations offers no further invitation.
- The privacy page names who runs the app for invited households, in all five languages.

## Out of scope
Stage 3 above; open self sign-up; billing; more Fly machines (only with the maintainer).
