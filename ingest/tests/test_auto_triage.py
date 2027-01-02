"""How many developer runs the automation starts (scripts/auto-triage.py), with made-up PRs."""

from __future__ import annotations

import importlib.util
import subprocess
from datetime import timedelta
from pathlib import Path
from types import ModuleType
from typing import Any

import pytest

SCRIPT = Path(__file__).resolve().parents[2] / "scripts/auto-triage.py"
BUDGET = {
    "max_parallel": "12",
    "new_work": "yes",
    "fired_60m": "3/30",
    "fired_24h": "255/300",
    "fire": "yes",
}

LEDGER = 1300
FULL_LEDGER = 322

FIX = "Fixes Marvin-Mueller/DAOlicious-data#1"


@pytest.fixture
def triage() -> ModuleType:
    spec = importlib.util.spec_from_file_location("auto_triage", SCRIPT)
    assert spec is not None and spec.loader is not None
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class GitHub:
    """Stands in for the API; every PR is quiet for five minutes unless told otherwise."""

    def __init__(self, triage: ModuleType, monkeypatch: pytest.MonkeyPatch) -> None:
        self.t = triage
        self.prs: list[dict] = []
        self.comments: dict[int, list[dict]] = {}
        self.files: dict[int, list[dict[str, str]]] = {}
        self.conflicts: dict[int, list[bool | None]] = {}
        self.heads: dict[str, int] = {}
        self.errors: list[dict] = []
        self.notes: list[dict] = []
        self.deploys: list[tuple[str, int]] = []
        self.issues: list[dict] = []
        self.budget = dict(BUDGET)
        self.paused = False
        self.full_ledger_age = 1
        self.checks: list[dict] = []
        monkeypatch.setattr(triage, "api", self.api)
        monkeypatch.setattr(triage, "budget", lambda *_: self.budget)
        monkeypatch.setattr(triage, "paused", lambda: self.paused)
        monkeypatch.setattr(triage, "free_entries", lambda _: ([], 0, [], "track=wishes"))
        monkeypatch.setattr(triage.time, "sleep", lambda _: None)
        monkeypatch.setattr(triage.subprocess, "run", lambda *_, **__: None)

    def red_deploy(self) -> None:
        self.deploys = [("failure", 60)]

    def at(self, minutes: float) -> str:
        return (self.t.NOW - timedelta(minutes=minutes)).strftime("%Y-%m-%dT%H:%M:%SZ")

    def pr(
        self,
        n: int,
        *labels: str,
        ref: str = "",
        draft: bool = False,
        quiet: int = 5,
        body: str = "",
    ) -> None:
        repo = {"full_name": self.t.REPO}
        self.prs.append(
            {
                "number": n,
                "labels": [{"name": name} for name in ("auto", *labels)],
                "draft": draft,
                "body": body,
                "updated_at": self.at(quiet),
                "created_at": self.at(300 - n),
                "head": {"ref": ref or f"auto/x{n}", "sha": f"s{n}", "repo": repo},
                "base": {"ref": "master"},
                "user": {"login": "Marvin-Mueller"},
            }
        )

    def comment(
        self, issue: int, body: str, minutes: float, author: str = "Marvin-Mueller"
    ) -> None:
        self.comments.setdefault(issue, []).append(
            {"body": body, "created_at": self.at(minutes), "user": {"login": author}}
        )

    def note(self, body: str, minutes: float = 5) -> None:
        self.notes.append({"body": body, "created_at": self.at(minutes)})

    def api(self, path: str) -> Any:
        tail = path.partition("?")[0].split("/")
        answer: Any = self.prs
        if "/DAOlicious-data/" in path:
            answer = (
                self.errors if "prod-error" in path else self.notes if "comments" in path else []
            )
        elif tail[-1] == "comments":
            page = int(path.partition("&page=")[2] or 1)
            answer = self.comments.get(int(tail[-2]), [])[(page - 1) * 100 : page * 100]
        elif tail[-1] in ("runs", "check-runs"):
            deploys = [
                {"conclusion": end, "html_url": "x", "created_at": self.at(minutes)}
                for end, minutes in self.deploys
            ]
            answer = {"workflow_runs": deploys, "check_runs": self.checks}
        elif "labels=auto:ledger" in path:
            answer = [
                {"number": n, "updated_at": self.at(age)}
                for n, age in ((LEDGER, 1), (FULL_LEDGER, self.full_ledger_age))
            ]
        elif "labels=auto:needs-human" in path:
            answer = self.issues
        elif tail[-1] == "files":
            answer = self.files.get(int(tail[-2]), [])
        elif tail[-2] == "commits":
            answer = {"commit": {"committer": {"date": self.at(self.heads.get(tail[-1], 300))}}}
        elif tail[-2] == "pulls":
            answers = self.conflicts.get(int(tail[-1]), [True])
            answer = {"mergeable": answers.pop(0) if len(answers) > 1 else answers[0]}
        return answer


@pytest.fixture
def github(triage: ModuleType, monkeypatch: pytest.MonkeyPatch) -> GitHub:
    return GitHub(triage, monkeypatch)


def result(github: GitHub, capsys: pytest.CaptureFixture[str], role: str = "review") -> str:
    capsys.readouterr()
    getattr(github.t, role)(["--end"])
    return capsys.readouterr().out.strip().splitlines()[-1].split(" ")[0]


def test_handback_one_run_per_waiting_pr(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.pr(1, "auto:changes-requested")
    github.pr(2, "auto:changes-requested", "auto:in-progress")
    github.pr(3, "auto:changes-requested", "auto:urgent")
    github.pr(4, "auto:review-requested")
    github.pr(5, "auto:review-requested")
    github.conflicts[5] = [None, False]
    assert result(github, capsys) == "handback_fires=3"


def test_handback_stays_within_the_caps(github: GitHub, capsys: pytest.CaptureFixture[str]) -> None:
    for n in range(1, 5):
        github.pr(n, "auto:changes-requested")
    github.budget["fired_24h"] = "298/300"
    assert result(github, capsys) == "handback_fires=2"
    github.budget["fire"] = "no"
    assert result(github, capsys) == "handback_fires=0"


def test_handback_leaves_protected_paths_to_their_thread(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    for n in range(1, 4):
        github.pr(n, "auto:changes-requested", ref=f"claude/x{n}", quiet=40)
    github.files[1] = [{"filename": "scripts/backup.sh"}]
    github.files[2] = [{"filename": "scripts/b.sh", "previous_filename": "scripts/backup.sh"}]
    github.files[3] = [{"filename": "scripts/b.sh", "previous_filename": "scripts/a.sh"}]
    assert result(github, capsys) == "handback_fires=1"


def test_handback_none_while_paused(github: GitHub, capsys: pytest.CaptureFixture[str]) -> None:
    github.pr(1, "auto:changes-requested")
    github.paused = True
    assert result(github, capsys) == "handback_fires=0"


def test_handback_a_starting_run_takes_one(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.pr(1, "auto:changes-requested")
    github.pr(2, "auto:changes-requested")
    github.comment(LEDGER, "<!-- auto-fire kind=dev run=rev-a -->", 8)
    assert result(github, capsys) == "handback_fires=1"
    # The fired run has its PR by now, so it is no longer about to take one of the others.
    github.pr(3, "auto:changes-requested", "auto:in-progress")
    github.comment(3, "<!-- auto-lock run=6e6a2c -->", 5)
    assert result(github, capsys) == "handback_fires=2"


def test_a_run_written_down_before_the_ledger_changed_still_takes_one(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.pr(1, "auto:changes-requested")
    github.pr(2, "auto:changes-requested")
    github.comment(FULL_LEDGER, "<!-- auto-fire kind=dev run=rev-a -->", 8)
    assert result(github, capsys) == "handback_fires=1"
    github.comment(LEDGER, "<!-- auto-fire kind=dev run=rev-b -->", 4)
    assert result(github, capsys) == "handback_fires=0"


def test_handback_a_fan_out_run_takes_none(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.pr(1, "auto:changes-requested")
    github.comment(LEDGER, "<!-- auto-fanout slug=a run=dev-a until=x -->", 4)
    github.comment(LEDGER, "<!-- auto-fire kind=dev run=dev-a -->", 4)
    assert result(github, capsys) == "handback_fires=1"


def test_production_error_with_an_open_fix_starts_nobody(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.errors = [{"number": 1, "labels": [], "comments": 0}]
    github.budget["finish_only"] = "yes"
    assert result(github, capsys) == "handback_fires=1"
    assert result(github, capsys, "dev") == "successor=yes"
    github.pr(1, "auto:in-progress", ref="auto/fix-error", body=FIX)
    assert result(github, capsys) == "handback_fires=0"
    assert result(github, capsys, "dev") == "successor=no"


def test_production_error_and_its_handed_back_fix_are_one_piece_of_work(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.errors = [{"number": 1, "labels": [], "comments": 0}]
    github.pr(1, "auto:changes-requested", ref="auto/fix-error", body=FIX)
    assert result(github, capsys) == "handback_fires=1"


def test_what_only_the_maintainer_can_repair_starts_nobody(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.errors = [{"number": 1, "labels": [{"name": "auto:needs-human"}]}]
    github.red_deploy()
    assert result(github, capsys) == "handback_fires=1"
    github.issues = [{"title": "Deploy blocked", "created_at": github.at(9000)}]
    assert result(github, capsys) == "handback_fires=1"
    github.issues.append({"title": "Deploy needs a new token", "created_at": github.at(30)})
    assert result(github, capsys) == "handback_fires=0"


def test_a_later_red_deploy_keeps_the_open_issue(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.deploys = [("failure", 60), ("cancelled", 80), ("failure", 100), ("success", 200)]
    github.issues = [{"title": "Deploy needs a new token", "created_at": github.at(90)}]
    assert result(github, capsys) == "handback_fires=0"
    github.deploys.insert(1, ("success", 70))
    assert result(github, capsys) == "handback_fires=1"


def test_a_half_done_fix_covers_its_error_only_while_someone_works_on_it(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.red_deploy()
    github.pr(1, "auto:in-progress", ref="auto/fix-deploy-a", draft=True)
    assert result(github, capsys) == "handback_fires=0"
    github.prs.clear()
    github.pr(1, ref="auto/fix-deploy-a", draft=True)
    assert result(github, capsys) == "handback_fires=1"
    github.comment(1, "<!-- auto-watchdog stuck sha=s1 -->", 5)
    assert result(github, capsys) == "handback_fires=1"


def test_a_fix_stands_only_for_its_own_error(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.errors = [{"number": 1, "labels": [], "comments": 0}]
    github.pr(1, "auto:in-progress", ref="auto/fix-other", body=f"{FIX}2")
    assert result(github, capsys) == "handback_fires=1"
    github.pr(4, "auto:in-progress", body=FIX.replace("Fixes", "Not fixed here:"))
    assert result(github, capsys) == "handback_fires=1"
    github.pr(2, "auto:needs-human", ref="auto/fix-error", body=FIX)
    assert result(github, capsys) == "handback_fires=1"
    github.pr(3, "auto:review-requested", ref="auto/fix-error-2", body=FIX)
    assert result(github, capsys) == "handback_fires=0"


def test_a_red_deploy_is_covered_by_a_deploy_fix_only(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.red_deploy()
    github.pr(1, "auto:in-progress", ref="auto/fix-colours")
    assert result(github, capsys) == "handback_fires=1"
    github.pr(2, "auto:in-progress", ref="auto/fix-deploy-2026-12-22")
    assert result(github, capsys) == "handback_fires=0"


def test_a_stuck_alert_counts_after_a_hundred_comments(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.pr(1, draft=True)
    for _ in range(100):
        github.comment(1, "Note", 60)
    github.comment(1, "<!-- auto-watchdog stuck sha=s1 -->", 10)
    assert result(github, capsys) == "handback_fires=1"


def test_a_run_that_lost_a_lock_race_counts_once(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    for n in range(1, 4):
        github.pr(n, "auto:changes-requested")
    for _ in range(2):
        github.comment(LEDGER, "<!-- auto-fire kind=dev run=rev-a -->", 5)
    github.pr(4, "auto:changes-requested", "auto:in-progress")
    github.comment(3, "<!-- auto-lock released run=6e6a2c -->", 3)
    github.comment(4, "<!-- auto-lock run=6e6a2c -->", 2)
    assert result(github, capsys) == "handback_fires=2"


def test_a_fan_out_run_without_a_draft_takes_a_parallel_slot(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    for n in range(1, 4):
        github.pr(n, "auto:changes-requested")
    github.budget["max_parallel"] = "3"
    for slug in ("a", "b"):
        github.comment(LEDGER, f"<!-- auto-fanout slug={slug} run=dev-a until=x -->", 4)
        github.comment(LEDGER, "<!-- auto-fire kind=dev run=dev-a -->", 4)
    assert result(github, capsys) == "handback_fires=1"


def test_successor_under_finish_only_leaves_the_pr_to_a_starting_run(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.budget["finish_only"] = "yes"
    github.pr(1, "auto:changes-requested")
    assert result(github, capsys, "dev") == "successor=yes"
    github.comment(LEDGER, "<!-- auto-fire kind=dev run=dev-a -->", 1)
    assert result(github, capsys, "dev") == "successor=no"


def test_draft_with_a_stuck_alert_waits_no_longer_until_someone_answers(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.pr(1, draft=True, quiet=10)
    assert result(github, capsys) == "handback_fires=0"
    github.comment(1, "<!-- auto-watchdog stuck sha=s1 -->\nWaits.", 10)
    assert result(github, capsys) == "handback_fires=1"
    github.comment(1, "<!-- auto-lock released run=dev-a -->", 8)
    assert result(github, capsys) == "handback_fires=0"


def test_manual_pr_is_left_alone_while_its_head_is_fresh(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.pr(1, "auto:changes-requested", ref="claude/a")
    github.pr(2, "auto:changes-requested", ref="claude/b", draft=True)
    github.heads["s1"] = 10
    assert result(github, capsys) == "handback_fires=0"
    github.heads["s1"] = 40
    assert result(github, capsys) == "handback_fires=1"


def test_manual_pr_is_left_to_its_thread_after_a_verdict(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.pr(1, "auto:changes-requested", ref="claude/a")
    github.pr(2, "auto:changes-requested")
    for n in (1, 2):
        github.comment(n, f"<!-- auto-review verdict=changes sha=s{n} round=1 -->", 40)
    assert result(github, capsys) == "handback_fires=1"
    github.comments[1][0]["created_at"] = github.at(70)
    assert result(github, capsys) == "handback_fires=2"
    github.comment(1, "<!-- auto-review verdict=changes sha=s1 round=9 -->", 5, "stranger")
    assert result(github, capsys) == "handback_fires=2"


def test_production_error_that_waits_for_its_proof_starts_nobody(
    github: GitHub, capsys: pytest.CaptureFixture[str]
) -> None:
    github.errors = [{"number": 1, "labels": [], "comments": 1}]
    github.note("A new low.")
    assert result(github, capsys) == "handback_fires=1"
    github.note(f"<!-- auto-wait until={github.at(-60)} -->\nLive.")
    assert result(github, capsys) == "handback_fires=0"
    github.note(f"<!-- auto-wait until={github.at(5)} -->\nLive.")
    assert result(github, capsys) == "handback_fires=1"


@pytest.mark.parametrize(
    ("until", "written", "waiting"),
    [
        ("<time>", 5, 1),
        ("tomorrow", 5, 1),
        ("2099-01-01", 5, 0),
        ("2099-01-01T00:00:00", 5, 0),
        ("2099-01-01T00:00:00Z", 5, 0),
        ("2099-01-01T00:00:00Z", 2 * 24 * 60 + 5, 1),
        ("2020-01-01", 5, 1),
    ],
)
def test_a_slip_in_the_wait_marker_neither_stops_nor_hides_anything(
    github: GitHub, capsys: pytest.CaptureFixture[str], until: str, written: int, waiting: int
) -> None:
    github.errors = [{"number": 1, "labels": [], "comments": 1}]
    github.note(f"<!-- auto-wait until={until} -->", written)
    assert result(github, capsys) == f"handback_fires={waiting}"


@pytest.mark.parametrize(("newest", "waiting"), [("success", 0), ("failure", 1)])
def test_only_the_newest_run_of_a_check_makes_a_pr_red(
    github: GitHub, capsys: pytest.CaptureFixture[str], newest: str, waiting: int
) -> None:
    github.pr(1)
    github.checks = [
        {"id": 2, "name": "Build Docker image", "conclusion": newest},
        {"id": 1, "name": "Build Docker image", "conclusion": "failure"},
    ]
    assert result(github, capsys) == f"handback_fires={waiting}"


@pytest.mark.parametrize(
    ("again", "short_checks", "waiting"),
    [(None, "success", 0), (None, "failure", 1), ("failure", "success", 1)],
)
def test_full_tests_started_again_count_once_they_are_done(
    github: GitHub,
    capsys: pytest.CaptureFixture[str],
    again: str | None,
    short_checks: str,
    waiting: int,
) -> None:
    github.pr(1)
    github.checks = [
        {"id": 1, "name": "Guardrails", "conclusion": short_checks},
        {"id": 2, "name": "full / .NET web tests", "conclusion": "failure"},
        {"id": 3, "name": ".NET (build, tests, E2E phone + desktop)", "conclusion": "failure"},
        {"id": 4, "name": "full / .NET web tests", "conclusion": again},
    ]
    assert result(github, capsys) == f"handback_fires={waiting}"


@pytest.mark.parametrize("line", ["", "ledger unreadable: fire=no"])
def test_a_budget_check_without_an_answer_allows_nothing_new(
    triage: ModuleType,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    line: str,
) -> None:
    broken = subprocess.CompletedProcess([], 5, stdout=line, stderr="jq: error: no date")
    monkeypatch.setattr(triage.subprocess, "run", lambda *_, **__: broken)
    answer = triage.budget("dev", [])
    assert (answer["new_work"], answer["finish_only"], answer["fire"]) == ("no", "yes", "no")
    assert "budget check failed (exit 5: jq: error: no date)" in capsys.readouterr().out


def test_no_backlog_entry_is_offered_without_a_budget(
    github: GitHub, monkeypatch: pytest.MonkeyPatch
) -> None:
    entries = ([("some-entry", "| row |")], 1, [], "track=wishes")
    monkeypatch.setattr(github.t, "free_entries", lambda _: entries)
    assert github.t.dev([]) == ["new work: some-entry"]
    github.budget.clear()
    assert github.t.dev([]) == []


@pytest.mark.parametrize("value", ["x", "2026-99-99T10:00Z", ""])
def test_a_marker_without_a_readable_time_is_none(triage: ModuleType, value: str) -> None:
    assert triage.utc_time(value) is None
    assert triage.utc_time("2026-12-10T10:00Z") == triage.utc_time("2026-12-10T10:00")
