# CLI folder follows the SDK

Status: built · Date: 2026-12-08 · Origin: automatic (backlog `cli-path-follows-sdk`, idea from #140)

## Problem and benefit

`Directory.Build.props` is meant to be the one place for the .NET version (principle 8:
always the newest major). Still, three places outside MSBuild name `net11.0` by hand:
`score_bridge.py` (default CLI folder, also the re-rating fingerprint in `rules_stamp.py`),
the `Dockerfile` publish folders and `deploy/entrypoint.sh`. On the next major bump the
ingest would silently fall back to `dotnet run` (missing in the runtime image, so imports
fail in production) and the container would not start. Benefit: a .NET bump stays a
one-line change.

## Alternatives considered

- **Publish to version-free folders** (`bin/Release/app`): would break the "repo layout
  mirrored under /app" convention and the local Debug path, which MSBuild names after the
  target framework anyway.
- **Glob for `bin/Debug/net*` in Python**: picks a stale older build left in the folder
  after a bump. Reading the props file is exact.
- **Build argument in the deploy workflow**: workflows are protected and it would still be
  a second place to keep in sync.

## Design

- `ingest/daolicious_ingest/score_bridge.py`: `target_framework(repo_root)` reads
  `<TargetFramework>` from `Directory.Build.props`; `cli_binary_dir` uses it for the
  default `bin/Debug/<tfm>`. `DAOLICIOUS_CLI_DIR` still wins. No props file: `bin/Debug`
  without a framework, so the existing `dotnet run` fallback applies.
- `Dockerfile`: the build stage reads the framework with `sed` (fails when empty),
  publishes to `bin/Release/<tfm>` and `bin/Debug/<tfm>` and copies
  `Directory.Build.props` into the image, so `score_bridge.py` finds the same folder.
- `deploy/entrypoint.sh`: starts the one `DAOlicious.Web.dll` under `bin/Release/*/`,
  with a clear error if there is none.
- `docs/hosting.md` updated.

## Architecture

Ingest and deployment only; no domain, runtime or contract change. The runtime path is
unchanged.

## Test strategy

- `ingest/tests/test_cli_path.py`: framework read from a fake props file (`net42.0`),
  default folder follows it, missing props → no framework, the real repository's props
  yields a `net…` value.
- `test_score_bridge.py` integration test finds the built CLI through `cli_binary_dir`.
- Docker: image built locally, container started; the entrypoint finds the web app and
  `score_bridge` resolves the published CLI.

## Risks

- A malformed props file: the Docker build stops (`test -n "$tfm"`), the ingest falls
  back to `dotnet run` locally. Both loud, not silent.

## Acceptance criteria

- No `net11.0` left in the ingest, the Dockerfile or the entrypoint.
- Image builds and starts; import scoring uses the published CLI.

## Out of scope

- `docs/automation/operations.md` still names `bin/Release/net11.0` in a `fly ssh`
  example (protected path; works until the next bump, listed for a manual edit).
- Comments in C# that mention `bin/Debug/net11.0` as an example.
