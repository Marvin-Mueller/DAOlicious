# 0005. Enforce architecture rules automatically

- Status: accepted
- Date: 2026-12-07

## Context
Agents keep developing on their own. Without hard boundaries, code grows in the
wrong places (runtime accesses the knowledge base, huge files, UI knows
the database).

## Decision
Rules that CI checks instead of only documenting them:
- **Layers:** `tests/DAOlicious.Architecture.Tests` (NetArchTest) enforces the
  dependency table from `docs/architecture.md`.
- **File size:** `scripts/guardrails.sh` limits production files to 450 lines.
  Legacy files are on the list with a fixed cap and must not grow.
- **Complexity and style:** .NET analyzers in mode `All` plus Roslynator as
  errors; ruff (incl. Pylint rules) and mypy strict for Python.
- **Process:** new features are checked against `docs/architecture.md` in the plan;
  structural decisions get an ADR. The reviewer checks this.

## Consequences
- Exceptions are visible (list in the test or in the script) and can only be changed
  by manual PRs: auto PRs may change neither `scripts/guardrails.sh` nor
  `tests/DAOlicious.Architecture.Tests/`. Agents propose new rules in
  `docs/automation/ideas.md`.
- Known exception: `Home.razor` catches `SqliteException` (removal in the backlog).
