# Ready for the public (wish 17f)

- Status: stage 1 built (#338); stages 2 and 3 open
- Date: 2026-12-08
- Origin: automatic (developer agent), Marvin's wish 17f in `docs/automation/ideas.md`;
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
| Mandatory disclaimer | exists: `DisclaimerPreference` shows "no medical promise" on the list and recipe page until confirmed, per browser, so also for every new household; "How we rate" in help. Nothing to add. |
| Privacy text for third parties | **stage 1**: a "Who runs the app" item under "What the app stores" |
| Sign-up limits | **stage 1**: `SignUpLimits` (households, open start links per account, accounts per household) |
| Delete a household | stage 2 (below) |
| Abuse handling | stage 3 (below) |
| Cost check on the one machine | stage 3 (below) |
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
- `/konto/haushalt-einladen` and `/konto/einladen` refuse beyond the limits (redirect back
  without a link); `HouseholdInvite.razor` and `PersonAccess.razor` show a hint instead of
  the form.
- Privacy page: `Privacy.Stored.Operator` in all five locales.

## Stage 2: delete a household (next)
- Who: any account of that household (never household one), from "Other households" or a
  new line on the privacy page under "Deleting"; household one's accounts can delete
  another household from "Other households" (abuse case).
- Confirmation: type the household's name; the text says that people, lists, diary,
  recipes only this household has, photos and its accounts go, and that backups keep them
  about 14 days (as for recipes).
- Order: remove the accounts (sign-out everywhere), drop the index entry, evict the
  registry cache, purge memberships through `SqliteRecipeCommands` with the household id
  (rows go only when no other household has them), delete the folder last. Background
  jobs for an unknown household already stop (17c `UnknownHouseholdMiddleware`, import
  worker).
- Tests: data test that a second household's recipes and files stay; E2E for the
  confirmation sheet.

## Stage 3: abuse handling and cost check
| Part | State |
|---|---|
| 1. Capacity in `/ops/status` | built |
| 2. Overview and pause in "Other households" | next, after stage 2 has landed (same component as the delete) |

- **Part 1:** `/ops/status` reports the further households against the sign-up limit and
  the volume's use, so the live check and Marvin see when the one machine gets tight; no new
  machine, no autoscaling, more volume only by Marvin.
  - `Operations/CapacityCheck.cs` (pure): `HouseholdPercent`, `DiskUsedPercent`,
    `HouseholdsTight`, `DiskTight`, `Tight` (80 %); `FolderSize.Of(dir)` beside it (0 for a
    missing or unreadable folder).
  - `/ops/status`: `households { count, limit, accountsPerHousehold, largest[5] { id,
    createdAt, bytes } }` and `capacity { householdPercent, diskUsedPercent, tight }`; ids
    and sizes only, never names or content. Access unchanged (site password or agent key,
    ADR 0038); runtime reads only the index file and folder sizes.
  - `scripts/live-check.sh` prints one `WARN capacity tight …` line; exit code unchanged.
  - Rejected: an alert of its own when tight (the scheduled ops check and the live check
    already read `/ops/status`); failing the live check when tight (tight is Marvin's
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
- A limit set too low blocks Marvin's own family: defaults are generous for a private app
  and can be raised by configuration.
- Counting is not under one lock with the creation; two simultaneous links can overshoot
  by one. Acceptable for a sign-up brake (the volume is not at risk from one household).

## Acceptance criteria
- With 20 further households (or 20 minus open start links), "Other households" shows the
  hint and the endpoint makes no link; a used link beyond the limit creates nothing.
- A household with 12 accounts and open invitations offers no further invitation.
- The privacy page names who runs the app for invited households, in all five languages.

## Out of scope
Stages 2 and 3 above; open self sign-up; billing; more Fly machines (only with Marvin).
