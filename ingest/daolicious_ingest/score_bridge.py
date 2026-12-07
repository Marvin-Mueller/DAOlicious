"""score_bridge.py -- Calls DAOlicious.Ingest.Cli via subprocess.

Design principle (CLAUDE.md):
  - Scoring logic lives exclusively in C# (RecipeScorer).
  - This module is the thin bridge: JSON in, JSON out, subprocess.
  - cli_cmd is injectable -> mockable in tests.
  - Robust error handling: non-zero exit -> ScoreBridgeError with stderr.
  - No datetime.now(), no scoring, no I/O except subprocess.
"""

from __future__ import annotations

import json
import os
import subprocess
from pathlib import Path
from typing import Any, cast

# ---------------------------------------------------------------------------
# Custom exception
# ---------------------------------------------------------------------------


class ScoreBridgeError(RuntimeError):
    """Raised when the CLI exits with a non-zero exit code."""


# ---------------------------------------------------------------------------
# Default CLI command
# ---------------------------------------------------------------------------


# Repository root = two levels above ingest/daolicious_ingest/
_REPO_ROOT = (Path(__file__).parent / ".." / "..").resolve()


def cli_binary_dir(repo_root: Path = _REPO_ROOT) -> Path:
    """Folder of the built CLI (the Docker image publishes it to the same place)."""
    return repo_root / "src" / "DAOlicious.Ingest.Cli" / "bin" / "Debug" / "net11.0"


def _default_cli_cmd() -> list[str]:
    """Determine the default command for the CLI invocation.

    Prefers the built binary; falls back to 'dotnet run'.
    The path is resolved relative to the repository root.
    """
    repo_root = _REPO_ROOT
    binary = cli_binary_dir(repo_root) / "DAOlicious.Ingest.Cli"
    if binary.is_file():
        return [str(binary)]
    if Path(str(binary) + ".exe").is_file():
        return [str(binary) + ".exe"]

    # Fallback: dotnet run (slower, but always available)
    project = repo_root / "src" / "DAOlicious.Ingest.Cli" / "DAOlicious.Ingest.Cli.csproj"
    return ["dotnet", "run", "--project", str(project), "--"]


# ---------------------------------------------------------------------------
# Public API
# ---------------------------------------------------------------------------


def score_recipe(
    recipe_dict: dict[str, Any],
    cli_cmd: list[str] | None = None,
    sighi_cache_path: str | None = None,
) -> dict[str, Any]:
    """Score a recipe dict via DAOlicious.Ingest.Cli.

    Parameters
    ----------
    recipe_dict:
        Recipe dict according to the JSON contract (id, title, source_url, ingredients).
    cli_cmd:
        Command to start the CLI (injectable for tests).
        Default: auto-detected binary or 'dotnet run'.
    sighi_cache_path:
        Optional path to sighi-cache.json.
        When provided, '--sighi-cache <path>' is appended to the command.
        Without it, the environment variable DAOLICIOUS_SIGHI_CACHE is used if set
        (E2E tests point it at the demo excerpt; production leaves it unset, ADR 0016).

    Returns
    -------
    dict[str, Any]
        Enriched recipe dict with verdict, flags, etc.
        The structure is determined by the C# CLI JSON contract; Any is used
        at this cross-language boundary. # noqa: ANN401

    Raises
    ------
    ScoreBridgeError
        When the CLI exits with a non-zero exit code.
    json.JSONDecodeError
        When the CLI output is not valid JSON.
    """
    cmd = list(cli_cmd) if cli_cmd is not None else _default_cli_cmd()

    if sighi_cache_path is None:
        sighi_cache_path = os.environ.get("DAOLICIOUS_SIGHI_CACHE") or None
    if sighi_cache_path is not None:
        cmd.extend(["--sighi-cache", sighi_cache_path])

    input_json = json.dumps(recipe_dict, ensure_ascii=False)

    result = subprocess.run(  # noqa: PLW1510 -- returncode is checked manually below
        cmd,
        input=input_json,
        capture_output=True,
        text=True,
        encoding="utf-8",
    )

    if result.returncode != 0:
        raise ScoreBridgeError(
            f"DAOlicious.Ingest.Cli exited with code {result.returncode}.\n"
            f"stderr: {result.stderr.strip()}"
        )

    # json.loads returns Any; cast to the expected dict type at the C#/Python boundary.
    return cast("dict[str, Any]", json.loads(result.stdout))


def score_recipes(
    recipe_dicts: list[dict[str, Any]],
    cli_cmd: list[str] | None = None,
) -> list[dict[str, Any]]:
    """Score several recipes with one CLI start (array in, array out, same order).

    Saves one .NET process start per recipe; used to re-rate many stored recipes.
    """
    if not recipe_dicts:
        return []
    # The CLI answers an array with an array; the cast only satisfies the signature.
    result = score_recipe(cast("dict[str, Any]", recipe_dicts), cli_cmd=cli_cmd)
    if not isinstance(result, list) or len(result) != len(recipe_dicts):
        raise ScoreBridgeError("DAOlicious.Ingest.Cli returned no array of the same length.")
    return cast("list[dict[str, Any]]", result)
