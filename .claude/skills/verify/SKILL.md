---
name: verify
description: Run the matching checks (like the CI) before every commit/PR in DAOlicious. Use as soon as code, the knowledge base, the ingest or the extension has changed.
---

# Checking changes

One command does the same as the CI: `scripts/check.sh` (all parts) or specifically
`scripts/check.sh <part> ...`. If tools are missing: `scripts/setup-cloud.sh --force`.

## Which parts for which change

| Changed | Parts |
|---|---|
| `src/`, `tests/` (C#) | `dotnet` |
| `src/DAOlicious.Knowledge/data/*.json`, `data/sighi-cache.json` | `dotnet python` (the ingest uses the CLI) |
| `ingest/` | `python` (for `score_bridge.py`/schema also `dotnet`) |
| `extension/` | `extension` |
| DB schema, data contract | `dotnet python` (skill `change-schema`) |
| `fly.toml`, workflows, `scripts/`, data | `guardrails` |
| `Dockerfile`, `deploy/`, `ingest/requirements.txt` | `docker` (only with a Docker daemon, otherwise wait for the CI) |
| Docs only | nothing except `guardrails` |

Always run `guardrails`, `stylelint` and `duplication` as well before pushing. `stylelint`
fails on raw colours, font sizes/weights/families, radii, z-index or durations in CSS:
use the token from `tokens.css` (docs/design/README.md, "Enforcement"). `duplication` fails on
copy-pasted code that `master` does not have yet (jscpd, only new clones count): extract
a shared helper, component or CSS class instead of copying.

## Rules

- After a failure, rerun only the affected part, not everything.
- .NET builds with `TreatWarningsAsErrors` and all analyzers (CA, IDE, Roslynator).
  Common pitfalls: `ConfigureAwait(false)` (CA2007) also for `await using`
  (`await using (x.ConfigureAwait(false))`), block bodies for constructors (IDE0021),
  `_ =` for discarded return values, XML comments instead of `//` above members (RCS1181).
- Do not disable analyzer warnings via `#pragma` or `.editorconfig`, except with a
  justification in a comment right next to it.
- In `WebApplicationFactory` tests, set settings that `Program.cs` reads before `Build()`
  (e.g. `Daolicious:DbPath`) with `builder.UseSetting(...)`, not via
  `ConfigureAppConfiguration`.
- Python: `ruff format` instead of formatting by hand, `mypy --strict` must be green.
- New Python dependency: add it to `ingest/pyproject.toml` and regenerate the lockfile:
  `cd ingest && uv pip compile pyproject.toml --extra dev --python-version 3.12 -o requirements.txt`.
- Never skip, delete or weaken tests to get green.
