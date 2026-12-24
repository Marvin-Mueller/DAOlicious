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
import re
import subprocess
from collections.abc import Callable, Mapping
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


#: Environment variable with the path of the nutrition food table (ADR 0031).
NUTRITION_TABLE_ENV = "DAOLICIOUS_NUTRITION_TABLE"

#: Environment variable that points to the folder of a built CLI (e.g. a Release publish).
CLI_DIR_ENV = "DAOLICIOUS_CLI_DIR"

_TFM_PATTERN = re.compile(r"<TargetFramework>\s*([^<\s]+)\s*</TargetFramework>")


def target_framework(repo_root: Path = _REPO_ROOT) -> str | None:
    """Target framework from ``Directory.Build.props``, the one place for the .NET version.

    None when the file is missing or names none, so a .NET major bump needs no edit here.
    """
    try:
        text = (repo_root / "Directory.Build.props").read_text(encoding="utf-8")
    except OSError:
        return None
    match = _TFM_PATTERN.search(text)
    return match.group(1) if match else None


def cli_binary_dir(repo_root: Path = _REPO_ROOT, environ: Mapping[str, str] | None = None) -> Path:
    """Folder of the built CLI.

    ``DAOLICIOUS_CLI_DIR`` wins when set (relative paths count from the repository root);
    otherwise the Debug build output for the target framework of ``Directory.Build.props``,
    where the Docker image also publishes it.
    """
    env = os.environ if environ is None else environ
    configured = env.get(CLI_DIR_ENV, "").strip()
    if configured:
        path = Path(configured).expanduser()
        return path if path.is_absolute() else repo_root / path
    debug = repo_root / "src" / "DAOlicious.Ingest.Cli" / "bin" / "Debug"
    framework = target_framework(repo_root)
    return debug / framework if framework else debug


def _default_cli_cmd(
    repo_root: Path = _REPO_ROOT, environ: Mapping[str, str] | None = None
) -> list[str]:
    """Determine the default command for the CLI invocation.

    Prefers the built binary (see :func:`cli_binary_dir`); falls back to 'dotnet run'.
    A configured folder without a binary is an error, not a silent fallback.
    """
    binary_dir = cli_binary_dir(repo_root, environ)
    binary = binary_dir / "DAOlicious.Ingest.Cli"
    if binary.is_file():
        return [str(binary)]
    if Path(str(binary) + ".exe").is_file():
        return [str(binary) + ".exe"]
    env = os.environ if environ is None else environ
    if env.get(CLI_DIR_ENV, "").strip():
        raise ScoreBridgeError(
            f"{CLI_DIR_ENV} is set, but {binary_dir} holds no DAOlicious.Ingest.Cli"
        )

    # Fallback: dotnet run (slower, but always available)
    project = repo_root / "src" / "DAOlicious.Ingest.Cli" / "DAOlicious.Ingest.Cli.csproj"
    return ["dotnet", "run", "--project", str(project), "--"]


def default_cli_cmd() -> list[str]:
    """The command that starts the CLI here (for callers that add a sub-command)."""
    return _default_cli_cmd()


def nutrition_table_path(
    repo_root: Path = _REPO_ROOT, environ: Mapping[str, str] | None = None
) -> str | None:
    """Food table for nutrition values (ADR 0031), the one place that decides it.

    ``DAOLICIOUS_NUTRITION_TABLE`` wins (CI, E2E and local demos point it at the excerpt);
    otherwise ``data/nutrition-cache.json`` (BLS, private data repo) when present, the same
    file the rules stamp hashes; otherwise None: no nutrition is stored, never demo values.
    """
    env = os.environ if environ is None else environ
    configured = env.get(NUTRITION_TABLE_ENV, "").strip()
    if configured:
        return configured
    cache = repo_root / "data" / "nutrition-cache.json"
    return str(cache) if cache.is_file() else None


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
    nutrition_table = nutrition_table_path()
    if nutrition_table is not None:
        cmd.extend(["--nutrition-table", nutrition_table])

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


def score_each(
    inputs: list[dict[str, Any]],
    score_many: Callable[[list[dict[str, Any]]], list[dict[str, Any]]] = score_recipes,
) -> list[dict[str, Any] | Exception]:
    """Score a batch at once; if that fails, one by one so one bad row stays alone."""
    try:
        return list(score_many(inputs))
    except Exception:  # fall back to single scoring to find the culprit
        results: list[dict[str, Any] | Exception] = []
        for item in inputs:
            try:
                results.append(score_many([item])[0])
            except Exception as exc:  # reported per row, never aborts
                results.append(exc)
        return results
