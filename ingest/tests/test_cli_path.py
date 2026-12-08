"""Where the ingest finds the scoring CLI (DAOLICIOUS_CLI_DIR, backlog entry cli-path)."""

from __future__ import annotations

from pathlib import Path

import pytest

from daolicious_ingest.rules_stamp import _scorer_files
from daolicious_ingest.score_bridge import (
    CLI_DIR_ENV,
    ScoreBridgeError,
    _default_cli_cmd,
    cli_binary_dir,
    target_framework,
)

DEBUG_DIR = Path("src") / "DAOlicious.Ingest.Cli" / "bin" / "Debug" / "net42.0"

_PROPS = """<Project>
  <PropertyGroup>
    <!-- One place for the .NET version -->
    <TargetFramework>net42.0</TargetFramework>
  </PropertyGroup>
</Project>
"""


@pytest.fixture(autouse=True)
def _props(tmp_path):
    """Each fake repository root names its own target framework."""
    (tmp_path / "Directory.Build.props").write_text(_PROPS, encoding="utf-8")


def _build(folder: Path) -> Path:
    folder.mkdir(parents=True)
    binary = folder / "DAOlicious.Ingest.Cli"
    binary.write_bytes(b"cli")
    (folder / "DAOlicious.Domain.dll").write_bytes(b"domain")
    return binary


def test_default_is_the_debug_build_output(tmp_path):
    assert cli_binary_dir(tmp_path, {}) == tmp_path / DEBUG_DIR


def test_blank_variable_keeps_the_default(tmp_path):
    assert cli_binary_dir(tmp_path, {CLI_DIR_ENV: "  "}) == tmp_path / DEBUG_DIR


def test_absolute_folder_from_the_environment(tmp_path):
    folder = tmp_path / "publish"
    assert cli_binary_dir(tmp_path / "repo", {CLI_DIR_ENV: str(folder)}) == folder


def test_relative_folder_counts_from_the_repository_root(tmp_path):
    env = {CLI_DIR_ENV: "out/cli"}
    assert cli_binary_dir(tmp_path, env) == tmp_path / "out" / "cli"


def test_command_uses_the_configured_binary(tmp_path):
    binary = _build(tmp_path / "publish")
    assert _default_cli_cmd(tmp_path, {CLI_DIR_ENV: str(binary.parent)}) == [str(binary)]


def test_configured_folder_without_binary_fails_loudly(tmp_path):
    with pytest.raises(ScoreBridgeError, match=CLI_DIR_ENV):
        _default_cli_cmd(tmp_path, {CLI_DIR_ENV: str(tmp_path / "missing")})


def test_without_any_build_falls_back_to_dotnet_run(tmp_path):
    cmd = _default_cli_cmd(tmp_path, {})
    assert cmd[:3] == ["dotnet", "run", "--project"]


def test_rules_stamp_hashes_the_configured_build(tmp_path, monkeypatch):
    _build(tmp_path / "publish")
    monkeypatch.setenv(CLI_DIR_ENV, str(tmp_path / "publish"))
    assert [p.name for p in _scorer_files(tmp_path)] == ["DAOlicious.Domain.dll"]


def test_framework_comes_from_directory_build_props(tmp_path):
    assert target_framework(tmp_path) == "net42.0"


def test_repository_framework_is_found():
    assert (target_framework() or "").startswith("net")


def test_without_props_the_debug_folder_has_no_framework(tmp_path):
    root = tmp_path / "bare"
    root.mkdir()
    assert target_framework(root) is None
    assert cli_binary_dir(root, {}) == root / "src" / "DAOlicious.Ingest.Cli" / "bin" / "Debug"
