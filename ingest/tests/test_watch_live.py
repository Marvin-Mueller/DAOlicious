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
    "health": "Healthy",
    "startedAt": "2026-12-23T08:00:00+00:00",
    "errors": {"last6Hours": 2},
    "recentErrors": [{"time": "2026-12-23T09:00:00+00:00", "category": "c", "message": "secret"}],
    "disk": {"freeBytes": 20, "totalBytes": 100},
    "timings": {
        "areas": [
            {"area": "few", "count": 29, "medianMs": 2000, "p95Ms": 9000, "maxMs": 9000},
            {"area": "many", "count": 30, "medianMs": 100, "p95Ms": 3000, "maxMs": 9000},
        ]
    },
    "vitals": {"slow": []},
    "outsideChecks": {"checkOverdue": False},
}
SLOW_IN_BROWSER = {"vitals": {"slow": [{"area": "a", "measure": "lcp", "p75": 5000.0}]}}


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
            {"title": title, "number": n, "state": "open", "comments": 0}
            for n, title in enumerate(titles, 1)
        ]
        self.opened: list[tuple[str, ...]] = []
        self.closed: list[str] = []
        self.labels: list[str] = []

    def __call__(self, path: str, *fields: str) -> list | dict:
        if path.startswith("issues?"):
            return self.filed
        if path.startswith("labels?"):
            return [{"name": "prod-error"}]
        if path == "labels":
            self.labels.append(fields[-1])
        elif path == "issues":
            self.opened.append(fields)
        else:
            self.closed.append(path)
        return {}


def test_fine_and_older_versions_have_no_problem(watch: ModuleType) -> None:
    assert watch.problems(FINE) == {}
    assert watch.problems({"memory": {"availableBytes": 1}, "health": "Healthy"}) == {}


@pytest.mark.parametrize(
    ("change", "problem"),
    [
        ({"memory": {"low": True}}, "MEMORY"),
        ({"restarts": {"last24Hours": 2}}, "RESTARTS"),
        ({"health": "Unhealthy"}, "UNHEALTHY"),
        ({"errors": {"last6Hours": 3}}, "ERRORS"),
        ({"disk": {"freeBytes": 14, "totalBytes": 100}}, "DISK"),
        (
            {"timings": {"areas": [{"area": "a", "count": 30, "medianMs": 1, "p95Ms": 3001}]}},
            "SLOW",
        ),
        ({"timings": {"areas": [{"area": "a", "count": 5, "medianMs": 3001, "p95Ms": 1}]}}, "SLOW"),
        (SLOW_IN_BROWSER, "VITALS"),
    ],
)
def test_each_finding_is_its_own_problem(watch: ModuleType, change: dict, problem: str) -> None:
    assert list(watch.problems(FINE | change)) == [getattr(watch, problem)]


def test_no_answer_is_a_problem(watch: ModuleType) -> None:
    assert watch.problems(None) == {watch.DOWN: None}


def test_a_known_problem_is_not_filed_again(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch
) -> None:
    issues = Issues(watch.MEMORY.title)
    monkeypatch.setattr(watch, "github", issues)
    assert watch.report({watch.MEMORY: None, watch.BACKUP: None}, answered=True) == [watch.BACKUP]
    assert len(issues.opened) == 1
    assert "labels[]=auto:needs-human" in issues.opened[0]


@pytest.mark.parametrize(("happened_after_closing", "again"), [(-10, False), (10, True)])
def test_a_closed_problem_is_filed_again_only_when_it_happened_since(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch, happened_after_closing: int, again: bool
) -> None:
    issues = Issues(watch.RESTARTS.title)
    closed = datetime(2026, 12, 23, 12, tzinfo=UTC)
    issues.filed[0] |= {"state": "closed", "closed_at": closed.isoformat()}
    monkeypatch.setattr(watch, "github", issues)
    at = (closed + timedelta(minutes=happened_after_closing)).isoformat()
    found = watch.problems(FINE | {"restarts": {"last24Hours": 1, "lastAt": at}})
    assert watch.report(found, answered=True) == ([watch.RESTARTS] if again else [])


def test_what_only_the_maintainer_fixes_never_collects_production_errors(watch: ModuleType) -> None:
    assert "prod-error" not in watch.BACKUP.labels
    assert "auto:needs-human" in watch.BACKUP.labels
    for problem in (watch.DOWN, watch.MEMORY, watch.RESTARTS, watch.ERRORS, watch.FEEDBACK):
        assert "prod-error" in problem.labels
        assert "auto:needs-human" not in problem.labels


def test_missing_labels_are_created_before_the_first_issue(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch
) -> None:
    issues = Issues()
    monkeypatch.setattr(watch, "github", issues)
    assert watch.report({watch.BACKUP: None}, answered=True) == [watch.BACKUP]
    assert sorted(issues.labels) == ["name=auto:needs-human", "name=watch"]


def test_an_issue_with_another_finding_in_it_stays_open(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch
) -> None:
    issues = Issues(watch.DOWN.title)
    issues.filed[0]["comments"] = 1
    monkeypatch.setattr(watch, "github", issues)
    assert watch.report({}, answered=True) == []
    assert issues.closed == []


@pytest.mark.parametrize(("hours", "overdue"), [(None, True), (30, False), (40, True)])
def test_a_backup_counts_only_once_it_is_stored(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch, hours: int | None, overdue: bool
) -> None:
    now = datetime(2026, 12, 23, 12, tzinfo=UTC)
    broken = {"state": "starter", "created_at": now.isoformat()}
    stored = {"state": "uploaded", "created_at": (now - timedelta(hours=hours or 0)).isoformat()}
    assets = [broken] if hours is None else [broken, stored]
    releases = [
        {"tag_name": "other", "assets": [{"state": "uploaded", "created_at": now.isoformat()}]},
        {"tag_name": "backups", "assets": assets},
    ]
    monkeypatch.setattr(watch, "github", lambda path: releases)
    assert watch.backup_overdue(watch.stored_backups(), now) is overdue
    assert (watch.BACKUP in watch.problems(FINE, no_backup=overdue)) is overdue
    assert (watch.BACKUP in watch.problems(None, no_backup=overdue)) is overdue


def test_backups_go_after_14_days_even_when_no_new_one_comes(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch
) -> None:
    now = datetime(2026, 12, 23, 12, tzinfo=UTC)
    backups = [
        {"id": days, "state": "uploaded", "created_at": (now - timedelta(days=days)).isoformat()}
        for days in (13, 15, 20)
    ]
    calls: list[tuple[str, ...]] = []
    monkeypatch.setattr(watch, "github", lambda *call: calls.append(call))
    assert watch.backup_overdue(backups, now)
    watch.delete_expired(backups, now)
    assert calls == [
        ("releases/assets/15", "-X", "DELETE"),
        ("releases/assets/20", "-X", "DELETE"),
    ]


def test_an_outage_is_filed_even_when_an_old_backup_cannot_be_deleted(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch
) -> None:
    issues = Issues()
    old = {"id": 1, "state": "uploaded", "created_at": "2026-01-01T00:00:00Z"}

    def github(path: str, *fields: str) -> list | dict:
        if path.startswith("releases?"):
            return [{"tag_name": "backups", "assets": [old]}]
        if path.startswith("releases/"):
            sys.exit("refused")
        return issues(path, *fields)

    monkeypatch.setattr(watch, "github", github)
    monkeypatch.setattr(watch, "read_status", lambda password: None)
    monkeypatch.setenv("SITE_PASSWORD", "x")
    monkeypatch.setenv("GH_TOKEN", "x")
    with pytest.raises(SystemExit, match="refused"):
        watch.main()
    assert len(issues.opened) == 2


def test_only_what_passes_by_itself_is_closed(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch
) -> None:
    issues = Issues(watch.MEMORY.title, watch.BACKUP.title, "Production: something else")
    monkeypatch.setattr(watch, "github", issues)
    assert watch.report({}, answered=True) == []
    assert issues.closed == ["issues/2"]


def test_without_an_answer_nothing_is_closed(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch
) -> None:
    issues = Issues(watch.BACKUP.title)
    monkeypatch.setattr(watch, "github", issues)
    assert watch.report({watch.DOWN: None}, answered=False) == [watch.DOWN]
    assert issues.closed == []


def test_error_texts_go_into_the_issue_and_never_into_the_log(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    issues = Issues()
    monkeypatch.setattr(watch, "github", issues)
    monkeypatch.setattr(watch, "read_status", lambda password: FINE | {"errors": {"last6Hours": 3}})
    monkeypatch.setattr(watch, "ask_app", lambda path, password, send=None: [])
    monkeypatch.setenv("SITE_PASSWORD", "x")
    monkeypatch.setenv("GH_TOKEN", "x")
    with pytest.raises(SystemExit, match=watch.ERRORS.title):
        watch.main()
    assert "secret" in issues.opened[0][3]
    assert "secret" not in capsys.readouterr().out


def test_errors_from_before_a_closing_do_not_count_again(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch
) -> None:
    issues = Issues(watch.ERRORS.title)
    issues.filed[0] |= {"state": "closed", "closed_at": "2026-12-23T10:00:00+00:00"}
    monkeypatch.setattr(watch, "github", issues)
    before = [{"time": f"2026-12-23T09:0{n}:00+00:00"} for n in range(5)]
    after = [{"time": f"2026-12-23T11:0{n}:00.1234567+00:00"} for n in range(3)]
    status = FINE | {"errors": {"last6Hours": 6}, "recentErrors": before + after[:1]}
    assert watch.report(watch.problems(status), answered=True) == []
    status = FINE | {"errors": {"last6Hours": 8}, "recentErrors": after + before}
    assert watch.report(watch.problems(status), answered=True) == [watch.ERRORS]


@pytest.mark.parametrize(("days_since_closing", "again"), [(1, False), (6, False), (8, True)])
def test_slow_in_the_browser_rests_until_the_old_readings_are_gone(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch, days_since_closing: int, again: bool
) -> None:
    """The fix closes the issue and the deploy starts the app anew: the readings are still the
    old ones, so a newer start must not file it again."""
    issues = Issues(watch.VITALS.title)
    closed = datetime(2026, 12, 23, 10, tzinfo=UTC)
    issues.filed[0] |= {"state": "closed", "closed_at": closed.isoformat()}
    monkeypatch.setattr(watch, "github", issues)
    status = FINE | SLOW_IN_BROWSER | {"startedAt": (closed + timedelta(minutes=8)).isoformat()}
    now = closed + timedelta(days=days_since_closing)
    new = watch.report(watch.problems(status), answered=True, now=now)
    assert new == ([watch.VITALS] if again else [])


def test_feedback_that_is_not_fetched_for_a_day_is_a_problem(watch: ModuleType) -> None:
    overdue = FINE | {"outsideChecks": {"checkOverdue": True}}
    assert watch.problems(overdue, feedback_fetched=True) == {}
    assert list(watch.problems(overdue, feedback_fetched=False)) == [watch.FEEDBACK]
    assert watch.problems(FINE, feedback_fetched=False) == {}


def test_feedback_becomes_issues_and_is_marked_as_filed(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    issues = Issues()
    sent: list[dict | None] = []
    pending = [
        {"id": "a", "text": "private words\nsecond line", "time": "t", "version": "v"},
        {"id": "b", "text": "more", "time": "t", "version": "v"},
    ]

    def ask_app(path: str, password: str, send: dict | None = None) -> list | dict:
        sent.append(send)
        return pending if send is None else {"filed": 2}

    monkeypatch.setattr(watch, "github", issues)
    monkeypatch.setattr(watch, "ask_app", ask_app)
    watch.file_feedback("x")
    assert [fields[1] for fields in issues.opened] == [
        "title=Feedback: private words second line",
        "title=Feedback: more",
    ]
    assert issues.opened[0][3].startswith("body=> private words\n> second line\n")
    assert issues.labels == ["name=feedback"]
    assert sent == [None, {"ids": ["a", "b"]}]
    assert "private" not in capsys.readouterr().out


def test_a_refused_feedback_stops_neither_the_others_nor_the_deletion(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch
) -> None:
    sent: list[dict | None] = []
    opened: list[str] = []
    deleted: list[str] = []
    old = {"id": 1, "state": "uploaded", "created_at": "2026-01-01T00:00:00Z"}
    new = {"id": 2, "state": "uploaded", "created_at": datetime.now(UTC).isoformat()}

    def github(path: str, *fields: str) -> list | dict:
        if path.startswith("releases?"):
            return [{"tag_name": "backups", "assets": [old, new]}]
        if path.startswith("releases/"):
            deleted.append(path)
        if path == "issues":
            if fields[1] == "title=Feedback: two":
                sys.exit("::error::GitHub refused issues: no")
            if "\0" in fields[1]:
                raise ValueError("embedded null byte")
            opened.append(fields[1])
        labels = [{"name": "feedback"}, {"name": "watch"}, {"name": "prod-error"}]
        return labels if path.startswith("labels?") else []

    def ask_app(path: str, password: str, send: dict | None = None) -> list | dict:
        sent.append(send)
        texts = ("one", "two", "nul\0", "three")
        return [{"id": t, "text": t} for t in texts] if send is None else {}

    monkeypatch.setattr(watch, "github", github)
    monkeypatch.setattr(watch, "ask_app", ask_app)
    monkeypatch.setattr(watch, "read_status", lambda password: FINE | {"health": "Unhealthy"})
    monkeypatch.setenv("SITE_PASSWORD", "x")
    monkeypatch.setenv("GH_TOKEN", "x")
    with pytest.raises(SystemExit) as end:
        watch.main()
    assert "refused issues" in str(end.value)
    assert "not filed: ValueError" in str(end.value)
    assert "nul" not in str(end.value)
    assert opened == [
        "title=Feedback: one",
        "title=Feedback: three",
        f"title={watch.UNHEALTHY.title}",
    ]
    assert sent == [None, {"ids": ["one", "three"]}]
    assert deleted == ["releases/assets/1"]


def test_an_answer_cut_off_is_no_answer(
    watch: ModuleType, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    import http.client  # noqa: PLC0415

    def cut_off(request: object, timeout: int) -> None:
        raise http.client.IncompleteRead(b"private")

    monkeypatch.setattr(watch.urllib.request, "urlopen", cut_off)
    assert watch.ask_app("/ops/feedback", "x") is None
    assert capsys.readouterr().out == "/ops/feedback: IncompleteRead\n"
