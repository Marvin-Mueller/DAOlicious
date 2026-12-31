#!/usr/bin/env python3
"""Asks the live app how it is and files what needs attention as issues in the private data repo
(.github/workflows/watch.yml, ADR 0009).

It runs from the public code repo on purpose: Actions are free here, while a check in the
private data repo stops without a word once the account's included minutes are used up. The
log of this run is public, so it only names the kind of problem, never error texts, feedback
or household data; those go into the issues, which are private.

SITE_PASSWORD reads the status and the feedback, GH_TOKEN (DATA_REPO_TOKEN) files the issues
and deletes old backups.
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
FEEDBACK_LABEL = "feedback"
ERRORS_IN_6_HOURS = 3
VOLUME_FREE_PERCENT = 15
SLOW_MS = 3000
# With few requests the 95th percentile is just the slowest one and stays until the next
# deploy, so it counts only from this many; below that most requests have to be slow.
P95_FROM = 30
MEDIAN_FROM = 5
# The app keeps the browser readings this long (WebVitals.DaysKept), also across a deploy.
VITALS_KEPT = timedelta(days=7)


@dataclass(frozen=True)
class Problem:
    """One kind of trouble. The title finds its open issue again, so it never changes."""

    title: str
    text: str
    # Only the maintainer can fix it. Such an issue is never a prod-error: agents skip
    # auto:needs-human, so what they note on it about another failure would go unseen.
    needs_maintainer: bool = False
    # The status cannot tell old readings from new ones: after a closing the finding rests until
    # the readings from before it are gone.
    rests_after_closing: timedelta | None = None
    # The issue also gets the errors and timings the status showed when it was found.
    shows_status: bool = False

    @property
    def labels(self) -> list[str]:
        return [LABEL, "auto:needs-human" if self.needs_maintainer else "prod-error"]


DOWN = Problem(
    "Watch: the app does not answer",
    "`/ops/status` gave no answer for several minutes.",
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
UNHEALTHY = Problem(
    "Watch: the app is not healthy",
    "`health` in `/ops/status` is not `Healthy`; `healthDetail` says which part.",
    shows_status=True,
)
ERRORS = Problem(
    "Watch: errors pile up",
    f"{ERRORS_IN_6_HOURS} or more errors in the last 6 hours (`errors.last6Hours` in "
    "`/ops/status`).",
    shows_status=True,
)
DISK = Problem(
    "Watch: the volume is almost full",
    f"Less than {VOLUME_FREE_PERCENT} % of the volume is free (`disk` in `/ops/status`).",
    shows_status=True,
)
SLOW = Problem(
    "Watch: slow pages",
    f"The server takes over {SLOW_MS // 1000} s in an area: the 95th percentile from {P95_FROM} "
    f"requests, or the median from {MEDIAN_FROM} (`timings` in `/ops/status`, counted since the "
    "start).",
    shows_status=True,
)
VITALS = Problem(
    "Watch: slow in the browser",
    "LCP or INP of an area is above the limit the app sets for it (`vitals.slow` in "
    "`/ops/status`). The readings stay for 7 days, so after closing this issue the watch files "
    "it again only after 7 days.",
    shows_status=True,
    rests_after_closing=VITALS_KEPT,
)
FEEDBACK = Problem(
    "Watch: feedback is not fetched",
    "The watch has not read `/ops/feedback` for over 24 hours (`outsideChecks` in `/ops/status`), "
    "although the app answers. Messages from the feedback form wait in the app until then.",
)
BACKUP = Problem(
    "Watch: no backup for over 36 hours",
    'No new file in the release "backups" of this repo. See the last run of backup.yml in the code '
    "repo; a refused upload usually means that DATA_REPO_TOKEN has expired or lacks the permission "
    "contents: write. Fly's daily volume snapshots go on.",
    needs_maintainer=True,
)
# These end by themselves; the others stay open until someone found the cause.
PASSING = (DOWN, BACKUP, FEEDBACK)


def ask_app(path: str, password: str, send: dict | None = None) -> list | dict | None:
    """What the app answers, or None; the log gets only the kind of failure."""
    login = base64.b64encode(f"dao:{password}".encode()).decode()
    headers = {"Authorization": f"Basic {login}"}
    if send is not None:
        headers["Content-Type"] = "application/json"
    request = urllib.request.Request(
        f"{APP}{path}",
        headers=headers,
        data=None if send is None else json.dumps(send).encode(),
    )
    try:
        with urllib.request.urlopen(request, timeout=60) as answer:
            return json.load(answer)
    except urllib.error.HTTPError as error:
        print(f"{path}: HTTP {error.code}")
    # Also an answer cut off on the way (http.client): no failed request may end the run before
    # the report.
    except Exception as error:
        print(f"{path}: {type(error).__name__}")
    return None


def read_status(password: str) -> dict | None:
    """The status, or None when the app does not answer; a restart takes about a minute."""
    for attempt in range(TRIES):
        if attempt:
            time.sleep(30)
        status = ask_app("/ops/status", password)
        if isinstance(status, dict):
            return status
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


def problems(
    status: dict | None, *, no_backup: bool = False, feedback_fetched: bool = True
) -> dict[Problem, str | None]:
    """What the status says is wrong, and when it last happened if that is known. A field an older
    version does not send is no problem."""
    backup = {BACKUP: None} if no_backup else {}
    if status is None:
        return {DOWN: None} | backup
    memory = status.get("memory") or {}
    restarts = status.get("restarts") or {}
    disk = status.get("disk") or {}
    errors = (status.get("errors") or {}).get("last6Hours") or 0
    outside = status.get("outsideChecks") or {}
    found = [
        (UNHEALTHY, status.get("health", "Healthy") != "Healthy", None),
        (ERRORS, errors >= ERRORS_IN_6_HOURS, piled_up_at(status)),
        (DISK, volume_almost_full(disk), None),
        # The server's timings start again with the app, and a fix arrives as a new start.
        (SLOW, slow_areas(status), status.get("startedAt")),
        (VITALS, (status.get("vitals") or {}).get("slow"), None),
        # The app notes every fetch; one that just failed is overdue only with the earlier ones.
        (FEEDBACK, outside.get("checkOverdue") and not feedback_fetched, None),
        (MEMORY, memory.get("low"), memory.get("lastLowAt")),
        (RESTARTS, restarts.get("last24Hours"), restarts.get("lastAt")),
    ]
    return {problem: at for problem, wrong, at in found if wrong} | backup


def piled_up_at(status: dict) -> str | None:
    """When the newest errors became enough to count: errors from before a closing must not
    file the issue again together with a single new one."""
    times = sorted(
        (e["time"] for e in status.get("recentErrors") or [] if e.get("time")),
        key=datetime.fromisoformat,
        reverse=True,
    )
    return times[ERRORS_IN_6_HOURS - 1] if len(times) >= ERRORS_IN_6_HOURS else None


def volume_almost_full(disk: dict) -> bool:
    free, total = disk.get("freeBytes") or 0, disk.get("totalBytes") or 0
    return total > 0 and free * 100 // total < VOLUME_FREE_PERCENT


def slow_areas(status: dict) -> list[dict]:
    return [
        area
        for area in (status.get("timings") or {}).get("areas") or []
        if (area["count"] >= P95_FROM and area["p95Ms"] > SLOW_MS)
        or (area["count"] >= MEDIAN_FROM and area["medianMs"] > SLOW_MS)
    ]


def shown(status: dict) -> str:
    """What an agent needs to start on a finding. Only for an issue: it holds error texts."""
    disk = status.get("disk") or {}
    vitals = status.get("vitals") or {}
    errors = [
        f"{e.get('time')} {e.get('category')}\n  {e.get('message')}\n  {e.get('exception') or ''}"
        for e in (status.get("recentErrors") or [])[:10]
    ]
    areas = [
        f"- {a['area']}: n={a['count']}, median {a['medianMs']} ms, p95 {a['p95Ms']} ms, "
        f"max {a.get('maxMs')} ms" + (" (slow)" if a in slow_areas(status) else "")
        for a in ((status.get("timings") or {}).get("areas") or [])[:10]
    ]
    browser = [
        f"- {v.get('area')}: {str(v.get('measure')).upper()} p75 {v.get('p75')} ms "
        f"(limit {v.get('limit')} ms, n={v.get('count')})"
        for v in vitals.get("slow") or []
    ]
    return "\n".join(
        [
            f"Found {datetime.now(UTC):%Y-%m-%dT%H:%MZ}, version `{status.get('version', '?')}`, "
            f"health `{status.get('health', '?')}` ({status.get('healthDetail') or 'no detail'}), "
            f"{(status.get('errors') or {}).get('last6Hours', '?')} errors in 6 hours, "
            f"{(disk.get('freeBytes') or 0) // 1048576} MB of the volume free.",
            "",
            "Latest errors:",
            "",
            "```",
            *(errors or ["none"]),
            "```",
            "",
            f"Server time per area since the start {status.get('startedAt', '?')}:",
            "",
            *(areas or ["- none"]),
            *(["", "Slow in the browser:", "", *browser] if browser else []),
        ]
    )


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


def ensure_labels(names: set[str]) -> None:
    """Not left to GitHub: without its label an issue is not found again and filed every hour."""
    known = {label["name"] for label in github("labels?per_page=100")} if names else set()
    for name in names - known:
        github("labels", "-f", f"name={name}")


def file_feedback(password: str) -> tuple[bool, list[str]]:
    """Messages from the app's feedback form become issues; the app then stops offering them.
    Returns whether the app handed them out, and what GitHub refused: one refusal must stop
    neither the other messages nor the rest of the run."""
    pending = ask_app("/ops/feedback", password)
    if not isinstance(pending, list):
        print("::warning::Feedback not readable")
        return False, []
    print(f"{len(pending)} feedback message(s) open.")
    filed: list[str] = []
    refused: list[str] = []
    try:
        ensure_labels({FEEDBACK_LABEL} if pending else set())
        for item in pending:
            try:
                text = str(item.get("text") or "")
                quoted = "\n".join(f"> {line}" for line in text.splitlines())
                body = (
                    f"{quoted}\n\n_From the app, {item.get('time')}, version "
                    f"`{item.get('version')}`, language `{item.get('language')}`. "
                    f"Id `{item.get('id')}`._"
                )
                title = f"title=Feedback: {' '.join(text.split())[:70]}"
                label = f"labels[]={FEEDBACK_LABEL}"
                github("issues", "-f", title, "-f", f"body={body}", "-f", label)
                filed.append(item["id"])
            except SystemExit as refusal:
                refused.append(str(refusal))
            # Users write the text: whatever it does to this run (a NUL character cannot be
            # passed on at all), the message waits and would do it again every hour. Only the
            # kind goes into the public log.
            except Exception as error:
                refused.append(f"::error::A feedback message was not filed: {type(error).__name__}")
    except SystemExit as refusal:
        refused.append(str(refusal))
    finally:
        # What is an issue already must not be filed again.
        if filed and ask_app("/ops/feedback/done", password, {"ids": filed}) is None:
            print("::warning::Filed feedback could not be marked, it will be filed again")
    return True, refused


def report(
    found: dict[Problem, str | None],
    *,
    answered: bool,
    status_shown: str = "",
    now: datetime | None = None,
) -> list[Problem]:
    """Opens an issue for each new problem, closes those that passed; returns the new ones."""
    filed = github(f"issues?state=all&labels={LABEL}&per_page=100")
    issues = {i["title"]: i for i in filed if i["state"] == "open"}
    now = now or datetime.now(UTC)

    def settled(problem: Problem, at: str | None) -> bool:
        """The status looks back for hours or days, so what an issue closed since still shows for
        a while."""
        closed = [
            datetime.fromisoformat(i["closed_at"])
            for i in filed
            if i["title"] == problem.title and i["state"] == "closed"
        ]
        if problem.rests_after_closing is not None:
            return any(now - at_closing < problem.rests_after_closing for at_closing in closed)
        return at is not None and any(c > datetime.fromisoformat(at) for c in closed)

    ensure_labels({label for problem in found for label in problem.labels})

    new = [p for p, at in found.items() if p.title not in issues and not settled(p, at)]
    for problem in new:
        labels = (part for label in problem.labels for part in ("-f", f"labels[]={label}"))
        detail = f"\n\n{status_shown}" if problem.shows_status and status_shown else ""
        body = f"body={problem.text}{detail}\n\n{RUNBOOK}"
        github("issues", "-f", f"title={problem.title}", "-f", body, *labels)
    # Without an answer nothing is known about the checks.
    for problem in PASSING if answered else ():
        issue = issues.get(problem.title)
        # A comment on a prod-error means someone works on it or noted more: leave it to them.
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
    fetched, refused = file_feedback(password) if status is not None else (False, [])
    found = problems(status, no_backup=backup_overdue(backups, now), feedback_fetched=fetched)
    shows = shown(status) if status else ""
    new = report(found, answered=status is not None, status_shown=shows, now=now)
    print("\n".join(f"Open: {p.title}" for p in found) or "All good.")
    # After the report: a refused deletion ends the run, and must not hide an outage.
    delete_expired(backups, now)
    # Red only for something new: GitHub mails the maintainer once per problem, not every hour.
    # Feedback that could not be filed keeps the run red until it is: it waits in the app.
    if new or refused:
        sys.exit("\n".join([*(f"::error::{p.title}" for p in new), *refused]))


if __name__ == "__main__":
    main()
