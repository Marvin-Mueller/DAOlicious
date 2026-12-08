# Plan: stores resolved per household (wish 17b, part 1)

- Status: built (part 1 of 17b)
- Date: 2026-12-08
- Origin: automatic (developer agent), wish 17b `households-folders`, ADR 0036 and
  [the households design](auto-2026-12-08-households-design.md)

## Problem and benefit
Every household store (people, groups, list, plan, diary, markets, prices, notes, extras …)
was a root singleton built in `Program.cs` from the one data folder. A second household
(17c) has nowhere to go, and any store left as a singleton would show household one's data
to everyone. This stage puts the tenant boundary into the wiring without changing what the
one household sees.

17b in the design is one row with six parts. It is split so that each PR stays reviewable
and does not collide with the many open PRs that touch pages:
- **Part 1 (this PR):** `HouseholdStores`, `HouseholdRegistry`, every store type resolved
  per request, account `householdId`.
- **Part 2 (`households-membership`):** `recipe_households` table (versioned contract,
  ADR 0026), query and commands filtered by household, Python import writes the
  membership, `trash.py` keeps shared rows; import jobs carry the household id.
- **Part 3 (`households-backup`):** backup, export and restore per household, photos and
  drafts per household folder, architecture rule (protected path, done by hand or in a
  manual thread).
17c (invite into a new household) must wait for parts 2 and 3.

## Alternatives considered
- **Scoped `CurrentHousehold` injected into every page and endpoint** (the ADR's wording):
  changes the injection in about 60 pages, components and endpoints at once, and conflicts
  with nearly every open PR. Rejected for now: registering the store types themselves per
  request gives the same boundary, and pages keep `@inject ProfileStore`.
- **Scoped store registrations**: tests and start-up code resolve stores from the root
  provider, which scope validation refuses. Transient registrations that return the
  registry's cached instance behave like scoped ones (same instance per household) and
  work outside a request.
- **Household id as a cookie claim**: needs a claims factory and a re-sign-in after
  changes. The account is already read per request (`SignedIn.Account`), so its
  `householdId` is read from there and remembered in `HttpContext.Items`.

## Fit
1. **Flow and navigation:** nothing visible; no page, tab or setting.
2. **Concepts:** no second notion of household: `HouseholdFolder` (ADR 0027) stays the
   folder and gate, `HouseholdStores` bundles that folder's stores, the account gains the
   household it belongs to (ADR 0036, decision 4).
3. **Design system:** n/a.
4. **Code architecture:** this is the restructuring the households design asks for before
   any feature uses a second household. `Program.cs` loses fourteen singleton
   registrations (`Household/HouseholdSetup.AddHouseholds` instead).

## Design
- `Household/HouseholdStores`: id, folder, and one instance of each store of the folder,
  built once.
- `Household/HouseholdRegistry` (singleton): `Home` (id `home`, the existing data
  directory), `Find(id)` (null or `home` = household one, anything else unknown today),
  `For(HttpContext?)`: household one without a request or without an account, else the
  account's household; an unknown id throws `UnknownHouseholdException` (no other
  household's data is ever handed out). Remembered per request.
- `Household/HouseholdSetup.AddHouseholds`: registers the registry and every store type
  (and `HouseholdFolder`) as transient, picking from `For(current request)`.
- `AudienceResolver` and `RecipeTrash` depend on stores, so they are transient too (they
  hold no state of their own); `PythonMarketLoader` gets the markets file per search.
- ADR 0036 gets a dated amendment for the changed decision 3 and the 17c preconditions.
- `Account.HouseholdId` (null = `home`), copied by `Account.Copy`; nothing sets it yet
  (17c).
- Unchanged: file names and locations, `accounts.json` in the data root (global account
  index), recipe DB, photos, drafts.

## Architecture
Only `DAOlicious.Web` changes. No runtime cost beyond a dictionary lookup per request; no
I/O added (the account was already read per request for the person). Domain untouched.

## Test strategy
- `HouseholdRegistryTests`: every store property of `HouseholdStores` resolves to household
  one's instance, inside and outside a scope; home is the existing directory; `Find` and
  `For` for no request, no account, account without household, unknown household (throws),
  remembered per request; `Account.Copy` keeps the household.
- Existing suites (gate tests, store tests, page tests with overridden stores) stay green
  unchanged, which shows that the wiring is transparent for one household.

## Risks
- **A consumer captured a store in a singleton** (would pin household one): these were
  `AudienceResolver`, `RecipeTrash` (both now transient) and `PythonMarketLoader` (now gets
  the household's `markets.json` path with each search, so the rate limit stays app-wide
  while the file belongs to the household that searched). `HouseholdRegistryTests`
  checks every singleton of the app for a held store. Background work
  (`ImportJobWorker`, start-up purge and re-rating) runs without a request and uses
  household one; part 2 gives jobs the household id before a second household exists.
- **Unknown household id** gives a server error instead of a sign-out; no account can
  carry one until 17c, which adds the sign-out.
- **Requests without an account** (verdict API token, passkey sign-in, shared list link)
  get household one. Preconditions for 17c are listed in the ADR 0036 amendment.

## Acceptance criteria
- No household store is registered as a root singleton; each resolves through the
  registry.
- With one household the app behaves exactly as before (all suites green).

## Out of scope
Recipe memberships, backup and export per household, the architecture rule, creating
households, any UI.
