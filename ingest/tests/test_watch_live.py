"""What the watch on the live app files as issues (scripts/watch-live.py), without a network."""

from __future__ import annotations

import importlib.util
import sys
from datetime import UTC, datetime, timedelta
from pathlib import Path
from types import ModuleType

import pytest

SCRIPT = Path(__file__).resolve().parents[2] / "scripts/watch-live.py"

FINE = {
    "memory": {"availableBytes": 300_000_000, "low": False},
    "restarts": {"last24Hours": 0},
    "outsideChecks": {"checkOverdue": False, "backupOverdue": False},
}


@pytest.fixture
def watch() -> ModuleType:
    spec = importlib.util.spec_from_file_location("watch_live", SCRIPT)
    assert spec is not None and spec.loader is not None
    module = importlib.util.module_from_spec(spec)
    sys.modules["watch_live"] = module  # dataclasses look their module up
    spec.loader.exec_module(module)
    return module


class Issues:
    """Stands in for the data repo."""

    def __init__(self, *titles: str) -> None:
        self.filed: list[dict] = [
            {"title": title, "number": n, "state": "open"} for n, title in enumerate(titles, 1)
        ]
        self.opened: list[tuple[str, ...]] = []
        self.closed: list[str] = []

    def __call__(self, path: str, *fields: str) -> list | dict:
        if path.startswith("issues?"):
            return self.filed
        if path == "issues":
            self.opened.append(fields)
        else:
            self.closed.append(path)
        return {}


def test_fine_and_older_versions_have_no_problem(watch: ModuleType) -> None:
    assert watch.problems(FINE) == []
    assert watch.problems({"memory": {"availableBytes": 1}, "health": "Healthy"}) == []


@pytest.mark.parametrize(
    ("change", "problem"),
    [
        ({"memory": {"low": True}}, "MEMORY"),
        ({"restarts": {"last24Hours": 2}}, "RESTARTS"),
        ({"outsideChecks": {"checkOverdue": True, "backupOverdue": False}}, "CHECK"),
        ({"outsideChecks": {"checkOverdue": False, "backupOverdue": True}}, "BACKUP"),
    ],
)
def test_each_finding_is_its_own_problem(watch: ModuleType, change: dict, problem: str) -> None:
    assert watch.problems(FINE | change) == [getattr(watch, problem)]


def test_no_answer_is_a_problem(watch: ModuleType) -> None:
    assert watch.problems(None) == [watch.DOWN]


def test_a_known_problem_is_not_filed_again(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch
) -> None:
    issues = Issues(watch.MEMORY.title)
    monkeypatch.setattr(watch, "github", issues)
    assert watch.report([watch.MEMORY, watch.BACKUP], answered=True) == [watch.BACKUP]
    assert len(issues.opened) == 1
    assert "labels[]=auto:needs-human" in issues.opened[0]


@pytest.mark.parametrize(("hours", "again"), [(2, False), (30, True)])
def test_a_fixed_problem_is_filed_again_only_after_a_day(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch, hours: int, again: bool
) -> None:
    issues = Issues(watch.MEMORY.title)
    closed = datetime.now(UTC) - timedelta(hours=hours)
    issues.filed[0] |= {"state": "closed", "closed_at": closed.isoformat()}
    monkeypatch.setattr(watch, "github", issues)
    assert watch.report([watch.MEMORY], answered=True) == ([watch.MEMORY] if again else [])


def test_only_what_passes_by_itself_is_closed(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch
) -> None:
    issues = Issues(watch.MEMORY.title, watch.BACKUP.title, "Production: something else")
    monkeypatch.setattr(watch, "github", issues)
    assert watch.report([], answered=True) == []
    assert issues.closed == ["issues/2"]


def test_without_an_answer_nothing_is_closed(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch
) -> None:
    issues = Issues(watch.BACKUP.title)
    monkeypatch.setattr(watch, "github", issues)
    assert watch.report([watch.DOWN], answered=False) == [watch.DOWN]
    assert issues.closed == []
