# Configurable CLI path for the ingest (automatic)

- Status: done (PR on `auto/cli-path`)
- Date: 2026-12-08
- Origin: automatic, backlog entry `cli-path` (score 0.3)

## Problem and benefit

`score_bridge.py` and `rules_stamp.py` look for the scoring CLI only in
`src/DAOlicious.Ingest.Cli/bin/Debug/net11.0`. A Release publish, a build in another folder
or a container with a different layout falls back to `dotnet run` (slow, needs the SDK) or
silently hashes sources instead of the built assemblies. An environment variable makes the
location explicit without changing the default.

## Alternatives considered

- **Search `bin/*/net*` for the newest build**: guesses, and two builds (Debug and Release)
  would make the result depend on file times. Rejected.
- **Change the Docker image to a Release folder plus the variable**: would change the paths
  hashed by the re-rating fingerprint and re-rate every recipe once for no gain. Left as is.
- **Command-line flag on every entry point**: many entry points (`importer`, `rerate`,
  `seed_demo`, `pipeline`), one variable reaches them all.

## Design

- `score_bridge.cli_binary_dir(repo_root, environ)`: `DAOLICIOUS_CLI_DIR` wins when set
  (relative to the repository root unless absolute); otherwise the Debug output as before.
- `_default_cli_cmd(repo_root, environ)`: binary from that folder; a configured folder
  without a binary raises `ScoreBridgeError` (no silent `dotnet run`); unset keeps the
  `dotnet run` fallback.
- `rules_stamp._scorer_files` already calls `cli_binary_dir`, so it hashes the same build.
- Docs: `docs/hosting.md`, section "Where the ingest finds the scoring CLI".

## Architecture

Ingest only (Python), no runtime change, no contract change. The runtime path is untouched.

## Test strategy

`ingest/tests/test_cli_path.py`: default, blank variable, absolute and relative folder,
binary picked up, missing binary fails loudly, `dotnet run` fallback, fingerprint uses the
configured folder. Environment passed in as a mapping, no global state.

## Risks

Low. Unset variable = old behaviour; production does not set it.

## Acceptance criteria

- Without the variable nothing changes (same command, same fingerprint).
- With it, scoring and the fingerprint use the configured folder.

## Out of scope

Removing the hard-coded `net11.0` (also in the Dockerfile) when the next .NET major lands.
