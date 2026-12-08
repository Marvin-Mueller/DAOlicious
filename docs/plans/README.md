# Plans

Working documents for features that are **not live yet**. A plan describes how a feature
will be built: problem, fit in the flow, design, stages, tests, risks, what is out of
scope.

- **One plan per feature**, `docs/plans/<feature>.md` (no date in the name). Later stages
  update the same plan (a stage table with their state) instead of adding a new file.
- **Small changes need no plan file.** A fix, chore, dedupe or a feature that fits in one
  PR carries its plan in the PR body (section "Plan"). A plan file is for a feature with
  stages, a design stage, or several PRs.
- **Design, not decisions.** A structural decision inside a plan (new project, dependency,
  store kind, contract or hosting change) also gets a short ADR in `docs/adr/`
  ([when an ADR](../adr/README.md#when-an-adr-when-not)).
- **Deleted once live.** The PR that ships the last open stage deletes the plan. Before
  that it moves whatever stays useful into `docs/features/<feature>.md` (how it works, the
  rules that are not obvious from the code, deliberate limits and rejected alternatives)
  or into an ADR, and points every reference to the plan (code comments, docs) there. A
  finished plan goes stale as the code grows and then misleads; git keeps its history.

Plans that span many features (`big-directions.md`) stay while any of their wishes is
open.
