"""Which files an automation branch may not touch (scripts/guardrails.sh), in a small repo."""

import os
import shutil
import subprocess
from pathlib import Path

import pytest

ROOT = Path(__file__).resolve().parents[2]
REFUSED = "Auto PR changes protected files"
PROTECTED = [
    "deploy/restore-data.sh",
    "scripts/backup.sh",
    "scripts/newer-deploy.sh",
    "scripts/watch-live.py",
]
# What the script reads before it gets to the branch check.
NEEDED = (
    "fly.toml",
    "deploy",
    "scripts",
    ".github/workflows",
    "data/sighi-demo.json",
    "src/DAOlicious.Web/Components",
    "src/DAOlicious.Web/wwwroot/css",
    "src/DAOlicious.Web/Locales",
)


def git(repo: Path, *args: str) -> None:
    identity = ("-c", "user.name=Test", "-c", "user.email=test@example.org")
    subprocess.run(["git", *identity, *args], cwd=repo, check=True, capture_output=True)


@pytest.fixture
def repo(tmp_path: Path) -> Path:
    for name in NEEDED:
        source, target = ROOT / name, tmp_path / name
        target.parent.mkdir(parents=True, exist_ok=True)
        if source.is_dir():
            shutil.copytree(source, target, ignore=shutil.ignore_patterns("node_modules"))
        else:
            shutil.copy(source, target)
    git(tmp_path, "init", "-q", "-b", "master")
    git(tmp_path, "add", "-A")
    git(tmp_path, "commit", "-q", "-m", "Start")
    git(tmp_path, "remote", "add", "origin", str(tmp_path))
    git(tmp_path, "checkout", "-q", "-b", "work")
    return tmp_path


def guardrails(repo: Path, branch: str) -> str:
    git(repo, "add", "-A")
    git(repo, "commit", "-q", "-m", "Change")
    env = {**os.environ, "GITHUB_HEAD_REF": branch, "COMMIT_RANGE": "origin/master..HEAD"}
    result = subprocess.run(
        ["bash", "scripts/guardrails.sh"],
        cwd=repo,
        env=env,
        capture_output=True,
        text=True,
        check=False,
    )
    # Either the verdict of a full run or a refusal, never a script that stopped half way.
    assert "Guardrails ok" in result.stdout or "::error::" in result.stdout, result.stderr
    assert (result.returncode == 0) == ("::error::" not in result.stdout)
    return result.stdout


@pytest.mark.parametrize("path", PROTECTED)
def test_an_auto_branch_cannot_edit_a_protected_script(repo: Path, path: str) -> None:
    with (repo / path).open("a", encoding="utf-8") as script:
        script.write("# changed\n")
    assert f"{REFUSED}: {path}" in guardrails(repo, "auto/x")


def test_an_auto_branch_cannot_move_a_protected_file_away(repo: Path) -> None:
    git(repo, "mv", "scripts/newer-deploy.sh", "scripts/newer.sh")
    assert f"{REFUSED}: scripts/newer-deploy.sh" in guardrails(repo, "auto/x")


def test_a_protected_path_with_an_umlaut_counts(repo: Path) -> None:
    (repo / ".github/workflows/prüfung.yml").write_text("name: x\n", encoding="utf-8")
    assert f"{REFUSED}: .github/workflows/prüfung.yml" in guardrails(repo, "auto/x")


def test_a_private_file_with_an_umlaut_counts(repo: Path) -> None:
    (repo / "Käse.pdf").write_bytes(b"%PDF")
    assert "Private data in the repo: Käse.pdf" in guardrails(repo, "claude/x")


def test_other_scripts_and_other_branches_are_free(repo: Path) -> None:
    (repo / "scripts/new-tool.sh").write_text("true\n", encoding="utf-8")
    assert "Guardrails ok" in guardrails(repo, "auto/x")
    git(repo, "mv", "scripts/newer-deploy.sh", "scripts/newer.sh")
    assert "Guardrails ok" in guardrails(repo, "claude/x")
