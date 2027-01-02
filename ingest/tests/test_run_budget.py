"""Which ledger the start budget reads and writes (scripts/run-budget.sh), with a made-up `gh`."""

from __future__ import annotations

import json
import os
import re
import subprocess
import sys
from datetime import UTC, datetime, timedelta
from pathlib import Path
from typing import Any

import pytest

SCRIPT = Path(__file__).resolve().parents[2] / "scripts/run-budget.sh"
NOW = datetime(2026, 12, 10, 12, 0, tzinfo=UTC)
OWNER = "Marvin-Mueller"
FIRE = "<!-- auto-fire kind=dev run=a -->"

GH = """#!{python}
import json, re, sys
from pathlib import Path
state = Path({state!r})
data = json.loads(state.read_text())
args = sys.argv[2:]
post = "POST" in args
path = next(a for a in args if a.startswith("repos/"))
comments = re.search(r"/issues/(\\d+)/comments", path)
if data["down"] and data["down"] in ("POST " if post else "") + path:
    sys.exit(1)
if post:
    fields = dict(a.split("=", 1) for a in args if "=" in a and not a.startswith("repos/"))
    data["posts"].append([path, fields])
    answer = {{"number": 900, "comments": 0, "state": "open", "locked": False,
              "updated_at": data["now"]}}
    state.write_text(json.dumps(data))
elif comments and data["raw"] is not None:
    print(data["raw"])
    sys.exit()
elif comments:
    page = int(re.search(r"[?&]page=(\\d+)", path)[1])
    answer = data["comments"].get(comments[1], [])[(page - 1) * 100 : page * 100]
else:
    answer = data["ledgers"]
print(json.dumps(answer))
"""


class Ledger:
    def __init__(self, folder: Path) -> None:
        self.folder = folder
        self.state = folder / "state.json"
        self.data: dict[str, Any] = {
            "ledgers": [],
            "comments": {},
            "posts": [],
            "down": "",
            "raw": None,
            "now": self.at(0),
        }
        gh = folder / "gh"
        gh.write_text(GH.format(python=sys.executable, state=str(self.state)), encoding="utf-8")
        gh.chmod(0o755)

    def at(self, minutes: float) -> str:
        return (NOW - timedelta(minutes=minutes)).strftime("%Y-%m-%dT%H:%M:%SZ")

    def issue(self, number: int, comments: int, age: float = 5, **more: str | bool) -> None:
        issue = {"number": number, "comments": comments, "state": "open", "locked": False}
        self.data["ledgers"].append(issue | {"updated_at": self.at(age)} | more)

    def fires(self, issue: int, *minutes: float) -> None:
        self.data["comments"][str(issue)] = [
            {"body": FIRE, "created_at": self.at(age), "user": {"login": OWNER}} for age in minutes
        ]

    def comment(self, issue: int, body: str, author: str = OWNER) -> None:
        self.data["comments"].setdefault(str(issue), []).append(
            {"body": body, "created_at": self.at(20), "user": {"login": author}}
        )

    def run(self, *args: str) -> tuple[int, str]:
        self.state.write_text(json.dumps(self.data), encoding="utf-8")
        env = os.environ | {
            "PATH": f"{self.folder}:{os.environ['PATH']}",
            "RUN_BUDGET_NOW": str(int(NOW.timestamp())),
        }
        done = subprocess.run(
            [str(SCRIPT), "dev", *args], capture_output=True, text=True, env=env, check=False
        )
        self.data = json.loads(self.state.read_text(encoding="utf-8"))
        return done.returncode, done.stdout

    @property
    def posts(self) -> list[Any]:
        posts: list[Any] = self.data["posts"]
        return posts


@pytest.fixture
def ledger(tmp_path: Path) -> Ledger:
    return Ledger(tmp_path)


def fired(line: str) -> str:
    match = re.search(r"fired_60m=(\d+)/\d+ fired_24h=(\d+)/", line)
    assert match, line
    return f"{match[1]} {match[2]}"


def test_fires_count_from_every_ledger_of_the_last_day(ledger: Ledger) -> None:
    ledger.issue(50, 3)
    ledger.issue(40, 2500)
    ledger.issue(30, 2500, age=3000)
    ledger.fires(50, 10)
    ledger.fires(40, *[600] * 120, 30)
    ledger.fires(30, 20)
    _, line = ledger.run()
    assert line.startswith("ledger=50 ")
    assert fired(line) == "2 122"
    assert ledger.posts == []


def test_the_next_ledger_opens_before_the_old_one_is_full(ledger: Ledger) -> None:
    ledger.issue(40, 2300)
    ledger.fires(40, 10)
    _, line = ledger.run("--no-record")
    assert line.startswith("ledger=40 ")
    assert ledger.posts == []
    _, line = ledger.run("--usage", "10", "--resets-at", "1")
    assert line.startswith("ledger=900 ")
    assert fired(line) == "1 1"
    opened, reading = ledger.posts
    assert opened[1]["labels[]"] == "auto:ledger"
    assert reading[0].endswith("/issues/900/comments")


@pytest.mark.parametrize(
    ("comments", "state", "locked"),
    [
        (2500, "open", False),
        (10, "closed", False),
        (10, "open", True),
    ],
)
def test_nothing_is_fired_while_the_ledger_takes_no_entry(
    ledger: Ledger, comments: int, state: str, locked: bool
) -> None:
    ledger.issue(40, comments, state=state, locked=locked)
    code, line = ledger.run("--no-record")
    assert code == 1
    assert "fire=no" in line


@pytest.mark.parametrize("down", ["labels=auto:ledger", "/issues/40/comments"])
def test_nothing_is_fired_when_the_ledger_cannot_be_read(ledger: Ledger, down: str) -> None:
    ledger.issue(40, 10)
    ledger.data["down"] = down
    code, line = ledger.run()
    assert code == 1
    assert "fire=no" in line


def test_nothing_is_fired_without_any_ledger(ledger: Ledger) -> None:
    code, line = ledger.run()
    assert code == 1
    assert "fire=no" in line


def test_nothing_is_fired_when_a_full_ledger_gets_no_successor(ledger: Ledger) -> None:
    ledger.issue(40, 2500)
    ledger.data["down"] = "POST"
    assert ledger.run()[0] == 1


@pytest.mark.parametrize(
    ("until", "active"),
    [
        ("2026-12-10T12:10:00Z", 1),
        ("2026-12-10T12:10Z", 1),
        ("2026-12-10T12:10:00.5Z", 1),
        ("2026-12-10T12:10:00+00:00", 1),
        ("2026-12-10T12:10:00", 1),
        ("2026-12-10T11:50Z", 0),
        ("2026-99-99T12:10:00Z", 0),
        ("soon", 0),
    ],
)
def test_a_slip_in_a_heartbeat_stops_no_other_run(ledger: Ledger, until: str, active: int) -> None:
    ledger.issue(40, 10)
    ledger.comment(40, f"<!-- auto-review-active run=rev-a until={until} -->")
    _, line = ledger.run()
    assert f"review_active={active}/" in line
    assert "broke" not in line


def test_a_check_that_breaks_allows_nothing(ledger: Ledger) -> None:
    ledger.issue(40, 10)
    ledger.fires(40, 10)
    ledger.data["comments"]["40"][0]["created_at"] = "no time"
    code, line = ledger.run()
    assert code == 1
    assert "new_work=no finish_only=yes fire=no" in line


def test_an_unreadable_usage_reading_is_skipped(ledger: Ledger) -> None:
    ledger.issue(40, 10)
    ledger.comment(40, "<!-- auto-usage pct=40 resets=1796990400 -->")
    ledger.comment(40, "<!-- auto-usage pct=1.2.3 resets=1796990400 -->")
    assert "usage=40%" in ledger.run()[1]


@pytest.mark.parametrize("body", ['[{"body": "x"', '{"message": "x"}', "{}", "null", ""])
def test_an_answer_that_is_no_list_is_no_empty_ledger(ledger: Ledger, body: str) -> None:
    ledger.issue(40, 10)
    ledger.data["raw"] = body
    code, line = ledger.run()
    assert code == 1
    assert line.strip() == "ledger unreadable: fire=no"


def test_only_comments_of_the_owner_count(ledger: Ledger) -> None:
    ledger.issue(40, 10)
    ledger.fires(40, 10)
    ledger.comment(40, FIRE, author="somebody")
    assert fired(ledger.run()[1]) == "1 1"


def test_a_closed_ledger_gets_no_successor(ledger: Ledger) -> None:
    ledger.issue(40, 2400, state="closed")
    assert ledger.run()[0] == 1
    assert ledger.posts == []
