# Plan: delete your own account

Status: implemented (automatic), 2026-12-07. Origin: backlog `privacy-account-delete` (idea from #54).

## Problem and benefit

Someone can remove *other* people's access, but nobody can delete their own account. For the
planned public app (and for privacy rules) a person must be able to delete their account and
passkeys themselves.

## Alternatives considered

- **Delete the person's settings and diary too**: rejected. People, groups, recipes and
  lists belong to the household; a person may still be cooked for after their account is
  gone. Deleting a person stays its own, existing action on the person page.
- **Allow deleting the last account**: rejected. With no account left the app falls back to
  the first setup, so whoever visits next could take the household over.

## Design

- `POST /konto/loeschen` (`AccessEndpoints`, antiforgery like every form): signed-in only;
  refuses the last account (`AccessEndpoints.CanDeleteSelf`, back with `fehler=letztes`);
  otherwise `AccountStore.Delete` (account, passkeys, extension token, device links and the
  invitations it created), sign out, `Clear-Site-Data`, redirect to `/anmelden?geloescht=1`.
- UI: `Components/Access/DeleteOwnAccount.razor` at the end of your own access
  (`OwnAccess`): "Mein Konto löschen" as a quiet danger button that opens a confirm step
  with what goes and what stays; for the last account only a hint. `AccessNotices` shows
  the refusal, the sign-in page a success notice. Texts in all five languages.

## Architecture

Accounts stay in `Web/Accounts` (ADR 0015); no new store, no schema change. Runtime path
unchanged.

## Tests

- Unit: `CanDeleteSelf` only with more than one account.
- E2E (phone, virtual authenticator, `accounts.spec.ts`): the invited Robin deletes their
  account through the confirm step and lands on the sign-in page with the notice; afterwards
  Alex, the last account, sees the hint and no delete button.

## Risks

Irreversible for the account itself (by design, after a confirm step). Household data is
not touched.

## Acceptance criteria

- With two accounts, either can delete their own account after a confirm step.
- The last account cannot delete itself.

## Out of scope

Deleting the household's data (export exists; a full wipe would be its own feature).
