# Features: how they work

One short document per **live** feature whose working is not obvious from the code: what
it does for people, where it lives in the flow, the rules and limits behind it (what is
stored, what is computed at runtime, what it deliberately does not do) and rejected
alternatives worth remembering. Not a changelog, not a build plan.

- Written by the PR that makes the feature live, from its plan in `docs/plans/` (which
  that PR deletes, see the [plans README](../plans/README.md)). Later PRs keep it true,
  like the README and the help.
- Short: what an agent or a person needs before changing the feature. Details that the
  code, tests or `docs/architecture.md` already say are left out.
- Structural decisions stay in `docs/adr/`; a feature document links them.

Several documents here were feature designs written as ADRs before 2026-12-08; they keep
their numbered points, so references such as "pantry.md point 5" still hold.
