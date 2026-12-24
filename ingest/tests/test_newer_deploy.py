"""When a deploy leaves its changes to a newer run (scripts/newer-deploy.sh)."""

import json
import os
import subprocess
from pathlib import Path

import pytest

SCRIPT = Path(__file__).resolve().parents[2] / "scripts" / "newer-deploy.sh"
OWN = 862


def run(number: int, status: str, conclusion: str | None = None) -> dict[str, object]:
    return {
        "run_number": number,
        "status": status,
        "conclusion": conclusion,
        "head_sha": f"sha{number}",
    }


def newer(tmp_path: Path, answer: str, exit_code: int = 0) -> subprocess.CompletedProcess[str]:
    (tmp_path / "answer.json").write_text(answer, encoding="utf-8")
    gh = tmp_path / "gh"
    gh.write_text(f'#!/bin/sh\ncat "{tmp_path}/answer.json"\nexit {exit_code}\n', encoding="utf-8")
    gh.chmod(0o755)
    env = {
        **os.environ,
        "PATH": f"{tmp_path}:{os.environ['PATH']}",
        "GITHUB_REPOSITORY": "owner/repo",
        "GITHUB_RUN_NUMBER": str(OWN),
    }
    return subprocess.run(
        ["bash", str(SCRIPT)], env=env, capture_output=True, text=True, check=False
    )


@pytest.mark.parametrize(
    ("others", "expected"),
    [
        # A docs-only merge on top has no deploy run, so nobody else takes the change live.
        ([], ""),
        ([run(863, "pending")], "sha863"),
        ([run(863, "queued")], "sha863"),
        ([run(863, "in_progress")], "sha863"),
        # The newest one waits, the one between was replaced by it.
        ([run(864, "pending"), run(863, "completed", "cancelled")], "sha864"),
        # An old run started again must not put the old state back.
        ([run(863, "completed", "success")], "sha863"),
        ([run(863, "completed", "failure")], ""),
        ([run(863, "completed", "cancelled")], ""),
    ],
)
def test_hands_over_only_to_a_run_that_goes_live(
    tmp_path: Path, others: list[dict[str, object]], expected: str
) -> None:
    runs = [*others, run(OWN, "in_progress"), run(861, "completed", "success"), run(860, "queued")]
    result = newer(tmp_path, json.dumps({"workflow_runs": runs}))
    assert result.returncode == 0, result.stderr
    assert result.stdout.strip() == expected


def test_no_answer_names_no_run(tmp_path: Path) -> None:
    result = newer(tmp_path, "", exit_code=1)
    assert result.returncode != 0
    assert result.stdout == ""
