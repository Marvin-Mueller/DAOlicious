#!/usr/bin/env python3
"""Asks the live app how it is and files what needs attention as issues in the private data repo
(.github/workflows/watch.yml, ADR 0009).

It runs from the public code repo on purpose: the data repo's own check stops without a
word when GitHub no longer starts jobs there, and nobody noticed for a day. The log of this
run is public, so it only names the kind of problem, never error texts or household data.

SITE_PASSWORD reads the status, GH_TOKEN (DATA_REPO_TOKEN) files the issues and deletes
old backups.
"""

from __future__ import annotations

import base64
import json
import os
import subprocess
import sys
import time
import urllib.error
import urllib.request
from dataclasses import dataclass
from datetime import UTC, datetime, timedelta

APP = "https://daolicious.fly.dev"
DATA_REPO = "Marvin-Mueller/DAOlicious-data"
RUNBOOK = "Runbook: docs/automation/operations.md in the code repo."
TRIES = 6
# The backup is due daily (backup.yml) and often starts hours late.
BACKUP_OVERDUE = timedelta(hours=36)
# /privacy promises that deleted data leaves the backups after this time.
BACKUP_KEPT = timedelta(days=14)
LABEL = "watch"


@dataclass(frozen=True)
class Problem:
    """One kind of trouble. The title finds its open issue again, so it never changes."""

    title: str
    text: str
    # Only the maintainer can fix it. Such an issue is never a prod-error: the hourly check adds
    # its findings to an open one, and agents skip auto:needs-human, so an outage noted there
    # would go unseen.
    needs_maintainer: bool = False

    @property
    def labels(self) -> list[str]:
        return [LABEL, "auto:needs-human" if self.needs_maintainer else "prod-error"]


DOWN = Problem(
    "Watch: the app does not answer", "`/ops/status` gave no answer for several minutes."
)
MEMORY = Problem(
    "Watch: the server was short of memory",
    "Available memory fell below the warning mark in the last 24 hours (`memory` in "
    "`/ops/status`). "
    "At 32 MB an import is stopped, below that the app hangs. Find what grew (section "
    '"The app hangs") before it happens.',
)
RESTARTS = Problem(
    "Watch: the app hung and was restarted",
    "The watchdog restarted an app that no longer answered (`restarts` in `/ops/status`, "
    "`ops/restarts.log` on the volume). The restart only hides the cause: find it.",
)
CHECK = Problem(
    "Watch: the hourly check no longer runs",
    'The workflow "Operations" of this repo has not reached the app for over 24 hours. Usually '
    "GitHub no longer starts its jobs: see https://github.com/settings/billing.",
    needs_maintainer=True,
)
BACKUP = Problem(
    "Watch: no backup for over 36 hours",
    'No new file in the release "backups" of this repo. See the last run of backup.yml in the code '
    "repo; a refused upload usually means that DATA_REPO_TOKEN has expired or lacks the permission "
    "contents: write. Fly's daily volume snapshots go on.",
    needs_maintainer=True,
)
# These end by themselves; the others stay open until someone found the cause.
PASSING = (DOWN, CHECK, BACKUP)


def read_status(password: str) -> dict | None:
    """The status, or None when the app does not answer; a restart takes about a minute."""
    login = base64.b64encode(f"dao:{password}".encode()).decode()
    request = urllib.request.Request(
        f"{APP}/ops/status", headers={"Authorization": f"Basic {login}"}
    )
    for attempt in range(TRIES):
        if attempt:
            time.sleep(30)
        try:
            with urllib.request.urlopen(request, timeout=60) as answer:
                return json.load(answer)
        except urllib.error.HTTPError as error:
            print(f"Try {attempt + 1}: HTTP {error.code}")
        except (OSError, ValueError) as error:
            print(f"Try {attempt + 1}: {type(error).__name__}")
    return None


def stored_backups() -> list[dict]:
    return [
        asset
        for release in github("releases?per_page=100")
        if release["tag_name"] == "backups"
        for asset in release["assets"]
    ]


def age(backup: dict, now: datetime) -> timedelta:
    return now - datetime.fromisoformat(backup["created_at"])


def backup_overdue(backups: list[dict], now: datetime) -> bool:
    """Looks at the stored files themselves: a backup that was fetched but not stored is none."""
    return not any(b["state"] == "uploaded" and age(b, now) <= BACKUP_OVERDUE for b in backups)


def delete_expired(backups: list[dict], now: datetime) -> None:
    """Here and not in the backup run: they have to go also when no new backup comes."""
    for backup in backups:
        if age(backup, now) > BACKUP_KEPT:
            github(f"releases/assets/{backup['id']}", "-X", "DELETE")


def problems(status: dict | None, *, no_backup: bool = False) -> dict[Problem, str | None]:
    """What the status says is wrong, and when it last happened if that is known. A field an older
    version does not send is no problem."""
    backup = {BACKUP: None} if no_backup else {}
    if status is None:
        return {DOWN: None} | backup
    memory = status.get("memory") or {}
    restarts = status.get("restarts") or {}
    outside = status.get("outsideChecks") or {}
    found = [
        (MEMORY, memory.get("low"), memory.get("lastLowAt")),
        (RESTARTS, restarts.get("last24Hours"), restarts.get("lastAt")),
        (CHECK, outside.get("checkOverdue"), None),
    ]
    return {problem: at for problem, wrong, at in found if wrong} | backup


def github(path: str, *fields: str) -> list | dict:
    done = subprocess.run(
        ["gh", "api", f"repos/{DATA_REPO}/{path}", *fields],
        capture_output=True,
        text=True,
        check=False,
    )
    if done.returncode:
        sys.exit(f"::error::GitHub refused {path.partition('?')[0]}: {done.stderr.strip()}")
    return json.loads(done.stdout or "{}")  # a delete answers with nothing


def report(found: dict[Problem, str | None], *, answered: bool) -> list[Problem]:
    """Opens an issue for each new problem, closes those that passed; returns the new ones."""
    filed = github(f"issues?state=all&labels={LABEL}&per_page=100")
    issues = {i["title"]: i for i in filed if i["state"] == "open"}

    def settled(problem: Problem, at: str | None) -> bool:
        """The status looks back 24 hours, so what an issue closed since still shows for a while."""
        return at is not None and any(
            i["title"] == problem.title
            and i["state"] == "closed"
            and datetime.fromisoformat(i["closed_at"]) > datetime.fromisoformat(at)
            for i in filed
        )

    # Not left to GitHub: without its label an issue is not found again and gets filed every hour.
    known = {label["name"] for label in github("labels?per_page=100")} if found else set()
    for name in {label for problem in found for label in problem.labels} - known:
        github("labels", "-f", f"name={name}")

    new = [p for p, at in found.items() if p.title not in issues and not settled(p, at)]
    for problem in new:
        labels = (part for label in problem.labels for part in ("-f", f"labels[]={label}"))
        body = f"body={problem.text}\n\n{RUNBOOK}"
        github("issues", "-f", f"title={problem.title}", "-f", body, *labels)
    # Without an answer nothing is known about the checks.
    for problem in PASSING if answered else ():
        issue = issues.get(problem.title)
        # A comment on a prod-error may be another finding of the hourly check: leave it to agents.
        if issue and problem not in found and (problem.needs_maintainer or not issue["comments"]):
            github(f"issues/{issue['number']}", "-X", "PATCH", "-f", "state=closed")
            print(f"Over: {problem.title}")
    return new


def main() -> None:
    password = os.environ.get("SITE_PASSWORD")
    if not password or not os.environ.get("GH_TOKEN"):
        print("::warning::SITE_PASSWORD or DATA_REPO_TOKEN missing, nothing watched.")
        return
    status = read_status(password)
    now = datetime.now(UTC)
    backups = stored_backups()
    found = problems(status, no_backup=backup_overdue(backups, now))
    new = report(found, answered=status is not None)
    print("\n".join(f"Open: {p.title}" for p in found) or "All good.")
    # After the report: a refused deletion ends the run, and must not hide an outage.
    delete_expired(backups, now)
    # Red only for something new: GitHub mails the maintainer once per problem, not every hour.
    if new:
        sys.exit("\n".join(f"::error::{p.title}" for p in new))


if __name__ == "__main__":
    main()
