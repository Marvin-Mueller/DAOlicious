# Delete a household (wish 17f, stage 2)

- Status: built (this PR)
- Date: 2026-12-08
- Origin: automatic (developer agent), Marvin's wish 17f· in `docs/automation/ideas.md`;
  stage 2 of [public readiness](auto-2026-12-08-public-readiness.md), ADR 0036

## Problem and benefit
Since 17c, household one can hand out links that start new households, and 17f stage 1
capped how many. What was missing: a way out. An invited household could not leave and take
its data with it (privacy, and the 1 GB volume), and household one could not remove a
household that misbehaves or was created by mistake. The privacy page said "write via
feedback" for anything beyond recipes and people.

## Alternatives considered
- **Pause instead of delete**: that is stage 3 (abuse handling); a pause alone keeps the
  data on the volume, so the person's wish to leave would still need a manual step.
- **Soft delete with an undo period** (like recipes, 7 days): a deleted household would then
  still count against the limits and keep its folder; the backups already keep it about
  14 days, which covers the "by mistake" case without a second mechanism.
- **A confirmation sheet**: the settings use `<details class="confirm">` for "Delete my
  account"; the same pattern plus a typed name keeps one destructive pattern in Settings.

## Fit (developer.md 4b)
1. **Flow:** the households section of Settings (`#haushalte`) is the one place for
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

## Design
- **Who** (`HouseholdDeletion.MayDelete`): any account of a further household deletes its
  own; an account of household one deletes any further one. Household one and the agent's
  demo household are never deletable.
- **Confirmation** (`IsConfirmed`): the typed text must match the name (case and outer spaces
  ignored); otherwise nothing happens and an error notice says so.
- **Order** (`HouseholdDeletion.Delete`): read the household's own photo names; remove its
  accounts with their device links and tokens, invitations into it and those its accounts
  made (`AccountStore.DeleteHousehold`); drop the `households.json` entry; forget the cached
  stores (`HouseholdRegistry.Forget`); purge its recipe memberships in the shared DB (rows
  only when no other household has them, their downloaded images with them); delete its own
  photos; delete its folder last under the household's gate.
- **Signed-in sessions**: deleting your own household signs you out (with `Clear-Site-Data`)
  and lands on the sign-in page with a notice. Other devices of the deleted accounts:
  `UnknownHouseholdMiddleware` now also signs out a cookie whose account no longer exists.
  Before, such a cookie counted as household one's until the next stamp check (5 minutes),
  which would have shown household one's data to a deleted account.
- **Texts**: privacy page "Deleting" gets "A whole household"; help "Can friends or family use
  the app too?" names the delete; five languages.

## Test strategy
- Data: `DeleteAll` removes the household's memberships, keeps shared rows and their images,
  deletes rows only it had; refused for household one.
- Web: `HouseholdDeleteTests` (other households and household one untouched, accounts and
  invitations, photos, folder, index, registry; refusal for home, demo and unknown ids; the
  rules; a cookie of a deleted account is signed out).
- E2E (`accounts.spec.ts`, phone): the invited household sees "Your household", a wrong name
  deletes nothing, its name deletes it and signs out; household one sees the household listed
  and then gone.

## Risks
- Irreversible for the household: hence the typed name, the explicit text, and the backups
  (about 14 days) as the operator's way back.
- A request of the deleted household that is still running may write a file after the folder
  is gone; the folder is deleted under the household's gate, and the household is no longer
  in the index, so such a file would be an orphan in `households/`, never read.

## Acceptance criteria
- An invited household's account deletes its household after typing its name; it is signed
  out; its accounts, folder, own photos and recipes only it had are gone; other households and
  household one are unchanged.
- Household one's account deletes another household from "Other households".
- A wrong name deletes nothing.

## Out of scope
Stage 3 (pause a household, per-household numbers, volume use in `/ops/status`).
