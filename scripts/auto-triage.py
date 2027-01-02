#!/usr/bin/env python3
"""Cheap pre-check for automation runs (docs/automation/README.md, "Start of every run").

Decides from GitHub state alone whether a run of the given role has work, before the run
reads any playbook. Prints a few lines and ends with `work=yes` or `work=no`.

  scripts/auto-triage.py dev    [--usage U --resets-at T] [--end]
  scripts/auto-triage.py review [--usage U --resets-at T] [--end]
  scripts/auto-triage.py idea   [--usage U --resets-at T]

For `dev` it also prints the first free backlog entries with their full row, so a
developer run does not have to read docs/automation/ideas.md (section 4a), and
`fanout_now=<n>`: how many more developer runs to fire right after reserving an entry
(developer.md section 8). With `--end` (the last step of every developer run that worked
on something) it prints `successor=yes|no` instead: whether to fire one successor.
For `review --end` (the last step of every review run) it prints `handback_fires=<n>`: how
many developer runs to fire for open PRs that wait for one.
The check is conservative: when in doubt it says `work=yes`; a wrong "yes" only costs a
normal run, a wrong "no" delays work until the next hourly run.
Exit code 0 in both cases; 2 when GitHub cannot be read (treat as work=yes).
"""

from __future__ import annotations

import json
import re
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor
from datetime import UTC, datetime, timedelta
from itertools import count, takewhile
from pathlib import Path

REPO = "Marvin-Mueller/DAOlicious"
DATA_REPO = "Marvin-Mueller/DAOlicious-data"
ROOT = Path(__file__).resolve().parent.parent
IDEAS = ROOT / "docs/automation/ideas.md"
LIMITS = ROOT / "docs/automation/limits.md"
TRUSTED = {"Marvin-Mueller", "dependabot[bot]"}
NOW = datetime.now(UTC)
# The required checks that report the result of full-tests.yml, whose own jobs are named "full / …".
FULL_TEST_RESULTS = (".NET (build", "Build Docker image")


def api(path: str) -> list | dict:
    out = subprocess.run(["gh", "api", path], capture_output=True, text=True, check=True)
    return json.loads(out.stdout or "null")


def closed_prs() -> list[dict]:
    """Every closed PR, eight pages at a time (`gh api --paginate` can stop silently after
    the first page, and one page after the other takes over 10 s)."""

    def page(number: int) -> list[dict]:
        query = f"state=closed&sort=created&direction=desc&per_page=100&page={number}"
        return api(f"repos/{REPO}/pulls?{query}")  # type: ignore[return-value]

    result: list[dict] = []
    with ThreadPoolExecutor(max_workers=8) as pool:
        for first in count(1, 8):
            batches = list(pool.map(page, range(first, first + 8)))
            result += [pr for batch in batches for pr in batch]
            if len(batches[-1]) < 100:
                break
    return result


def ts(value: str) -> datetime:
    return datetime.fromisoformat(value.replace("Z", "+00:00"))


def utc_time(value: str) -> datetime | None:
    """A time written by hand into a marker; None when it is no time."""
    try:
        time_read = ts(value)
    except ValueError:
        return None
    return time_read if time_read.tzinfo else time_read.replace(tzinfo=UTC)


def age_min(value: str) -> float:
    return (NOW - ts(value)).total_seconds() / 60


def labels(pr: dict) -> set[str]:
    return {label["name"] for label in pr.get("labels", [])}


def urgent_first(pr: dict) -> tuple[bool, str]:
    """Sort key: `auto:urgent` (README, "States") before everything else, then oldest first."""
    return "auto:urgent" not in labels(pr), pr["created_at"]


def paused() -> bool:
    res = subprocess.run(
        ["git", "-C", str(ROOT), "cat-file", "-e", "origin/master:.automation-paused"],
        capture_output=True,
    )
    return res.returncode == 0


def limit(row: str) -> int:
    """Value of a throughput-table row in limits.md, boost or normal column by date."""
    text = LIMITS.read_text(encoding="utf-8")
    col = 1
    match = re.search(r"Boost until (\d{4}-\d{2}-\d{2} \d{2}:\d{2}) UTC", text)
    if match and NOW < datetime.strptime(match.group(1), "%Y-%m-%d %H:%M").replace(tzinfo=UTC):
        col = 2
    for line in text.splitlines():
        if line.startswith(f"| {row}"):
            cell = line.split("|")[col + 1].strip()
            return int(re.match(r"\d+", cell).group(0))  # type: ignore[union-attr]
    raise SystemExit(f"row not found in limits.md: {row}")


def budget(kind: str, passthrough: list[str]) -> dict[str, str]:
    """The line of run-budget.sh. What it leaves out counts as used up: a check that broke
    must not read as "no limits" and lift the finish-only switch."""
    res = subprocess.run(
        [str(ROOT / "scripts/run-budget.sh"), kind, *passthrough],
        capture_output=True,
        text=True,
    )
    line = (res.stdout.strip().splitlines() or [""])[-1]
    values = dict(re.findall(r"(\w+)=(\S+)", line))
    print(f"budget: {line}")
    if "new_work" not in values or "broke" in line:
        reason = (res.stderr.strip().splitlines() or ["no reason given"])[-1]
        print(f"budget check failed (exit {res.returncode}: {reason}): nothing new, fire nothing")
    return {"new_work": "no", "finish_only": "yes", "fire": "no"} | values


def trusted(pr: dict) -> bool:
    return pr["head"]["repo"] is not None and (
        pr["head"]["repo"]["full_name"] == REPO and pr["user"]["login"] in TRUSTED
    )


def locked(pr: dict) -> bool:
    """A lock with recent activity; the precise lock rules stay with the run."""
    return "auto:in-progress" in labels(pr) and age_min(pr["updated_at"]) < 60


def ci_red(sha: str) -> bool:
    runs = api(f"repos/{REPO}/commits/{sha}/check-runs?per_page=100")["check_runs"]  # type: ignore[index]
    # Full tests started again for the same head leave the checks of the first run behind.
    newest = {r["name"]: r for r in sorted(runs, key=lambda r: r["id"])}
    # Their result is reported only at the end, so until then an old one is the newest.
    if any(r["name"].startswith("full / ") and r["conclusion"] is None for r in newest.values()):
        newest = {name: r for name, r in newest.items() if not name.startswith(FULL_TEST_RESULTS)}
    return any(r["conclusion"] in ("failure", "timed_out", "action_required") for r in newest.values())


def mergeable(number: int, tries: int = 1) -> bool | None:
    """GitHub answers null while it recomputes after a push to master; more tries wait for it."""
    result = api(f"repos/{REPO}/pulls/{number}").get("mergeable")  # type: ignore[union-attr]
    if result is None and tries > 1:
        time.sleep(3)
        return mergeable(number, tries - 1)
    return result


def owner_only(pr: dict) -> bool:
    """A manual thread's PR on paths no `auto/` branch may change: a run cannot adopt it."""
    if pr["head"]["ref"].startswith("auto/"):
        return False
    guardrails = (ROOT / "scripts/guardrails.sh").read_text(encoding="utf-8")
    rule = re.search(r"protected='(.+)'", guardrails)
    if rule is None:
        raise SystemExit("protected paths not found in guardrails.sh")
    for page in count(1):
        files = api(f"repos/{REPO}/pulls/{pr['number']}/files?per_page=100&page={page}")
        # A moved file carries its old path only in previous_filename.
        paths = [f[key] for f in files for key in ("filename", "previous_filename") if key in f]  # type: ignore[union-attr]
        if any(re.match(rule.group(1), path) for path in paths):
            return True
        if len(files) < 100:  # type: ignore[arg-type]
            return False
    return False


# --- backlog ---------------------------------------------------------------------------


def rows(section: str, text: str) -> list[tuple[str, str, list[str]]]:
    """(slug, full row, depends-on slugs) of the table in an ideas.md section."""
    body = text.split(f"## {section}", 1)[1].split("\n## ", 1)[0]
    result = []
    for line in body.splitlines():
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        slug_cell = next((c for c in cells[:2] if c.startswith("`")), None)
        if not line.startswith("|") or slug_cell is None:
            continue
        deps = [d.strip().strip("`") for d in cells[-1].split(",") if d.strip()]
        result.append((slug_cell.strip("`"), line, deps))
    return result


def core_due(open_prs: list[dict], closed: list[dict], target: int) -> tuple[bool, int, int]:
    """Whether the core track is due (developer.md 4a): fewer than `target` of the last 10 merged
    feature PRs plus fresh drafts carry `auto:core`. Returns (due, core count, counted)."""

    def feature(pr: dict) -> bool:
        ref = pr["head"]["ref"]
        return "auto" in labels(pr) and not ref.startswith(("auto/ideas-", "auto/fix-"))

    merged = sorted(
        (pr for pr in closed if pr.get("merged_at") and feature(pr)),
        key=lambda pr: pr["merged_at"],
        reverse=True,
    )[:10]
    fresh = [pr for pr in open_prs if pr["draft"] and feature(pr) and age_min(pr["created_at"]) < 120]
    counted = merged + fresh
    core = sum(1 for pr in counted if "auto:core" in labels(pr))
    # The target is per 10 PRs; scaled when more than 10 PRs are counted.
    return core * 10 < target * max(len(counted), 10), core, len(counted)


def free_entries(open_prs: list[dict]) -> tuple[list[tuple[str, str]], int, list[str], str]:
    """Free entries in build order (due track first: core track, or wishes then Ready),
    free core and Ready rows, fan-out reservations and a line about the track."""
    text = IDEAS.read_text(encoding="utf-8")
    wishes = rows("Maintainer wishes", text)
    core = rows("Core track", text)
    ready = rows("Ready", text)
    in_progress = text.split("## In progress", 1)[1].split("\n## ", 1)[0]

    open_branches = {pr["head"]["ref"] for pr in open_prs}
    closed = closed_prs()
    # Rows stay in ideas.md until the next idea run, sometimes much longer, so a slug whose
    # branch was ever merged is done: neither free nor a dependency still to wait for.
    merged = {pr["head"]["ref"] for pr in closed if pr.get("merged_at")}
    backlog = [slug for slug, _, _ in wishes + core + ready]
    shipped = [slug for slug in backlog if f"auto/{slug}" in merged]
    if shipped:
        print(f"shipped, row still in ideas.md: {', '.join(shipped)}")
    pending = set(backlog) - set(shipped)
    reserved, taken = set(), set()
    for c in ledger_comments(minutes=30):
        m = re.match(r"<!-- auto-fanout slug=(\S+) run=\S+ until=(\S+) -->", c["body"])
        # An unreadable time keeps the entry reserved; the 30 minutes above end that.
        if m and ((until := utc_time(m.group(2))) is None or until > NOW):
            reserved.add(m.group(1))
        # Taken by the fired run, whose draft PR may not be open yet: still not free.
        m = re.match(r"<!-- auto-fanout taken slug=(\S+)", c["body"])
        if m and age_min(c["updated_at"]) < 30:
            taken.add(m.group(1))

    def free(slug: str, deps: list[str]) -> bool:
        branch = f"auto/{slug}"
        if branch in open_branches or branch in merged or slug in reserved | taken:
            return False
        if f"`{slug}`" in in_progress:
            return False
        # A dependency is met when it has an open PR or is no longer a pending row;
        # anything that is not a slug (e.g. "the maintainer") is never met by the automation.
        return all(
            re.fullmatch(r"[a-z0-9-]+", d) and (d not in pending or f"auto/{d}" in open_branches)
            for d in deps
        )

    # Wishes first (developer.md 4a): while the marker stands in the wishes section and a wish
    # the automation can build is still a row, the shares are swapped and core rows fill the
    # slots when no wish is free, before "Ready".
    wish_section = text.split("## Maintainer wishes", 1)[1].split("\n## ", 1)[0]
    wishes_first = "**Wishes first**" in wish_section and any(
        slug in pending and all(re.fullmatch(r"[a-z0-9-]+", d) for d in deps) for slug, _, deps in wishes
    )
    due, core_count, counted = core_due(open_prs, closed, 3 if wishes_first else 7)
    if wishes_first:
        order = core + wishes + ready if due else wishes + core + ready
    else:
        order = core + wishes + ready if due else wishes + ready + core
    ordered = [(s, line) for s, line, d in order if free(s, d)]
    ready_free = sum(1 for s, _, d in core + ready if free(s, d))
    other = "wishes" if wishes_first else "breadth"
    track = f"track={'core' if due else other} (auto:core {core_count} of last {counted})"
    offered = sorted(s for s in reserved - taken if f"auto/{s}" not in open_branches)
    return ordered, ready_free, offered, track


def recent_comments(issue: int, minutes: int) -> list[dict]:
    since = (NOW - timedelta(minutes=minutes)).strftime("%Y-%m-%dT%H:%M:%SZ")
    return api(f"repos/{REPO}/issues/{issue}/comments?since={since}&per_page=100")  # type: ignore[return-value]


def ledger_comments(minutes: int) -> list[dict]:
    """From every ledger that changed in that time: run-budget.sh opens a new one before the old
    one is full."""
    path = f"repos/{REPO}/issues?labels=auto:ledger&state=all&sort=created&direction=desc&per_page=100"
    ledgers = [i["number"] for i in api(path) if age_min(i["updated_at"]) < minutes]
    return [
        c
        for number in sorted(ledgers)
        for c in recent_comments(number, minutes)
        if c["user"]["login"] in TRUSTED
    ]


# --- roles -----------------------------------------------------------------------------


def open_prs() -> list[dict]:
    return [p for p in api(f"repos/{REPO}/pulls?state=open&per_page=100") if trusted(p)]  # type: ignore[union-attr]


def is_auto(pr: dict) -> bool:
    ref = pr["head"]["ref"]
    return "auto" in labels(pr) and not ref.startswith("auto/ideas-")


def dev_runs(prs: list[dict]) -> int:
    """Developer runs at work. With auto:review-requested the lock is a reviewer's, which
    takes no developer slot."""
    return sum(
        1
        for pr in prs
        if is_auto(pr)
        and "auto:in-progress" in labels(pr)
        and "auto:review-requested" not in labels(pr)
    )


def deploy_needs_human(runs: list[dict]) -> bool:
    """A run has already found that only the maintainer can repair the deploy. An issue from
    before the first failure since the last good deploy is about something else."""
    failed = [r for r in takewhile(lambda r: r["conclusion"] != "success", runs) if r["conclusion"] == "failure"]
    issues = api(f"repos/{REPO}/issues?labels=auto:needs-human&state=open&per_page=50")
    return any(
        "pull_request" not in i and "deploy" in i["title"].lower() and ts(i["created_at"]) > ts(failed[-1]["created_at"])
        for i in issues  # type: ignore[union-attr]
    )


def adoptable(pr: dict) -> bool:
    """A manual thread's PR is left alone while its head or its verdict is fresh (developer.md
    section 2): a verdict does not wake the thread, it looks for one after about 45 minutes."""
    if pr["head"]["ref"].startswith("auto/"):
        return True
    if pr["draft"]:
        return False
    head = api(f"repos/{REPO}/commits/{pr['head']['sha']}")
    if age_min(head["commit"]["committer"]["date"]) < 30:  # type: ignore[index, call-overload]
        return False
    return not any(
        c["user"]["login"] in TRUSTED
        and c["body"].startswith("<!-- auto-review verdict=")
        and age_min(c["created_at"]) < 60
        for c in recent_comments(pr["number"], 60)
    )


def waits_for_proof(issue: dict) -> bool:
    """The fix is live and only time can prove it (developer.md section 1). A slip in the
    marker must neither stop the triage nor hide an error for good: a value that is no time
    counts for nothing, and the wait ends two days after the comment at the latest."""
    if not issue["comments"]:
        return False
    path = f"repos/{DATA_REPO}/issues/{issue['number']}/comments?per_page=100"
    markers = [
        (m[1], ts(c["created_at"]))
        for c in api(path)
        if (m := re.match(r"<!-- auto-wait until=(.*?) *-->", c["body"]))
    ]
    if not markers:
        return False
    value, written = markers[-1]
    until = utc_time(value)
    return until is not None and min(until, written + timedelta(days=2)) > NOW


def handbacks(prs: list[dict], tries: int = 1) -> list[str]:
    """Open work that comes before any new entry: production errors, a red deploy and open
    PRs nobody holds that need a developer."""
    work: list[str] = []

    def rework(pr: dict, line: str) -> None:
        if owner_only(pr):
            print(f"left to its own thread (protected paths): {line}")
        else:
            work.append(line)

    for issue in api(f"repos/{DATA_REPO}/issues?labels=prod-error&state=open&per_page=20"):  # type: ignore[union-attr]
        if "auto:needs-human" not in labels(issue) and not waits_for_proof(issue):
            work.append(f"prod-error: {DATA_REPO}#{issue['number']}")
    runs = api(f"repos/{REPO}/actions/workflows/deploy.yml/runs?branch=master&per_page=30")
    last = runs["workflow_runs"][:1]  # type: ignore[index]
    if last and last[0]["conclusion"] == "failure" and not deploy_needs_human(runs["workflow_runs"]):
        work.append(f"red deploy: {last[0]['html_url']}")

    for pr in sorted(prs, key=urgent_first):
        lab = labels(pr)
        if not is_auto(pr) or "auto:needs-human" in lab or locked(pr) or not adoptable(pr):
            continue
        n = pr["number"]
        if pr["draft"]:
            # The watchdog's comment counts as activity, so its marker ends the wait as well.
            if (
                "auto:changes-requested" in lab
                or age_min(pr["updated_at"]) > 120
                or stuck_unanswered(pr)
            ):
                rework(pr, f"draft left behind: #{n} {pr['head']['ref']}")
            continue
        if "auto:changes-requested" in lab:
            rework(pr, f"changes requested: #{n} {pr['head']['ref']}")
        elif "auto:stacked" in lab and pr["base"]["ref"] not in {p["head"]["ref"] for p in prs}:
            rework(pr, f"stacked, base merged: #{n}")
        elif mergeable(n, tries) is False:
            rework(pr, f"conflict: #{n} {pr['head']['ref']}")
        elif ci_red(pr["head"]["sha"]):
            rework(pr, f"red CI: #{n} {pr['head']['ref']}")
    return work


def unheld(work: list[str], prs: list[dict]) -> list[str]:
    """The hand-backs worth a run of their own. A production error or red deploy stays open
    until its fix is live, so its open fix PR stands for it: held, or in the list itself."""
    fixes = [
        pr
        for pr in prs
        if "auto:needs-human" not in labels(pr)
        and (not pr["draft"] or locked(pr) or any(f": #{pr['number']} " in w for w in work))
    ]

    def fixing(line: str) -> bool:
        if line.startswith("red deploy:"):
            return any(pr["head"]["ref"].startswith("auto/fix-deploy-") for pr in fixes)
        issue = line.removeprefix("prod-error: ")
        return issue != line and any(re.search(rf"\bFixes {re.escape(issue)}\b", pr["body"] or "", re.I) for pr in fixes)

    return [w for w in work if not w.startswith(("fanout reservation:", "new work:")) and not fixing(w)]


def starting_runs(prs: list[dict]) -> tuple[int, int]:
    """Developer runs fired moments ago that hold nothing yet: for a hand-back, for a fan-out."""
    ledger = [c for c in ledger_comments(10) if age_min(c["created_at"]) < 10]
    fires = sum(c["body"].startswith("<!-- auto-fire kind=dev") for c in ledger)
    if not fires:
        return 0, 0
    slugs = {m[1] for c in ledger if (m := re.match(r"<!-- auto-fanout .*?slug=(\S+)", c["body"]))}
    # A draft younger than that is new work, not a hand-back.
    older = [p for p in prs if is_auto(p) and age_min(p["created_at"]) >= 10 > age_min(p["updated_at"])]
    locks = {
        m[1]
        for pr in older
        for c in recent_comments(pr["number"], 10)
        if (m := re.match(r"<!-- auto-lock .*?run=(\S+)", c["body"]))
        and not m[1].startswith("rev-")
        and age_min(c["created_at"]) < 10
    }
    return max(0, fires - len(slugs) - len(locks)), len(slugs - {p["head"]["ref"].removeprefix("auto/") for p in prs})


def handback_fires(passthrough: list[str]) -> None:
    """Prints `handback_fires=<n>`: one developer run per piece of waiting work, because a run
    rarely gets through more than one."""
    if paused():
        print("handback_fires=0 (paused)")
        return
    b = budget("dev", passthrough)
    prs = open_prs()
    waiting = unheld(handbacks(prs, tries=3), prs)
    for line in waiting:
        print(f"waiting: {line}")
    starting, fanouts = starting_runs(prs)
    slots = int(b.get("max_parallel", limit("Max developer runs in parallel"))) - dev_runs(prs) - fanouts
    fired = (re.match(r"(\d+)/(\d+)", b.get(key, "")) for key in ("fired_60m", "fired_24h"))
    left = [int(m[2]) - int(m[1]) for m in fired if m]
    n = max(0, min(len(waiting) - starting, slots - starting, *left)) if b.get("fire") == "yes" else 0
    print(f"handback_fires={n} (waiting {len(waiting)}, starting {starting}, parallel slots {slots}, "
          f"fire={b.get('fire', 'no')})")


def dev(passthrough: list[str]) -> list[str]:
    end = "--end" in passthrough
    passthrough = [a for a in passthrough if a != "--end"]
    prs = open_prs()
    work = handbacks(prs, tries=3 if end else 1)
    waiting = len(unheld(work, prs)) - starting_runs(prs)[0] if end else 0

    b = budget("dev", passthrough)
    auto_open = [p for p in prs if is_auto(p) and p["user"]["login"] != "dependabot[bot]"]
    in_progress = dev_runs(prs)
    max_parallel = int(b.get("max_parallel", limit("Max developer runs in parallel")))
    max_open = limit("Max open auto PRs")
    feedback = [
        i
        for i in api(f"repos/{DATA_REPO}/issues?labels=feedback&state=open&per_page=50")  # type: ignore[union-attr]
        if "pull_request" not in i and "auto:needs-human" not in {x["name"] for x in i["labels"]}
    ]
    entries, ready_free, fanouts, track = free_entries(prs)
    conflicts = sum(1 for w in work if w.startswith("conflict:"))
    print(track)
    for slug in fanouts:
        work.append(f"fanout reservation: {slug}")
        print(f"fanout: {slug}")
    print(f"open_auto_prs={len(auto_open)}/{max_open} in_progress={in_progress}/{max_parallel}")
    print(f"free_entries={len(entries)} free_ready={ready_free} feedback_issues={len(feedback)}")
    capacity = (
        b.get("new_work") == "yes" and len(auto_open) < max_open and in_progress < max_parallel
    )
    if capacity and (entries or feedback):
        work.append("new work: " + ("feedback issue" if feedback else entries[0][0]))
    elif not capacity:
        print("no capacity for new backlog work (usage, finish-only switch, open-PR or parallel limit)")
    # The run's own entry plus one for every run it may fire.
    for slug, line in entries[: limit("Max fan-out per run") + 1]:
        print(f"next: {slug}\n  {line}")
    chain(b, work, entries, auto_open, in_progress, max_parallel, max_open, conflicts, end, waiting)
    return work


def chain(
    b: dict[str, str],
    work: list[str],
    entries: list,
    auto_open: list[dict],
    in_progress: int,
    max_parallel: int,
    max_open: int,
    conflicts: int,
    end: bool,
    waiting: int,
) -> None:
    """Self-chaining decision (developer.md section 8), computed here so no run has to
    work it out (and none forgets it). Prints `fanout_now=<n>` or, with --end,
    `successor=yes|no`, each with the reason."""
    handback = waiting > 0
    brake = []
    if b.get("fire") != "yes":
        brake.append("start budget (fire=no)")
    # finish_only stops new work; what is already open still gets its run (limits.md rule 5).
    if b.get("finish_only") == "yes" and not handback:
        brake.append("finish_only")
    if conflicts >= 4:
        brake.append(f"conflict brake ({conflicts} conflicts)")
    fired = re.match(r"(\d+)/(\d+)", b.get("fired_60m", "0/0"))
    # Three tenths of the hourly fires stay free for reviews and hand-backs, so that new work
    # does not starve what is already open.
    share = 10 if handback else 7
    hour_left = int(fired.group(2)) * share // 10 - int(fired.group(1)) if fired else 0
    if end:
        ok = not brake and bool(work) and hour_left > 0
        why = ", ".join(brake) or ("no work left" if not work else "hourly fire cap" if hour_left <= 0 else "work left")
        print(f"successor={'yes' if ok else 'no'} ({why})")
        return
    # The calling run is about to hold one entry itself (counted in in_progress once its
    # draft is open); fill the remaining parallel slots, keep the fan-out threshold of
    # free entries, stay under the hourly fire cap and the per-run fan-out cap.
    slots = max_parallel - in_progress - 1
    # After the caller's own entry, len(entries) - 1 remain; every fire needs at least the
    # threshold still free before it.
    spare = len(entries) - limit("Fan-out only while at least this many more free entries remain")
    open_left = max_open - len(auto_open) - 1
    n = 0 if brake else max(0, min(slots, spare, open_left, hour_left, limit("Max fan-out per run")))
    print(f"fanout_now={n} (parallel slots {slots}, spare entries {spare}, open PRs left {open_left}, "
          f"fires left this hour {hour_left}{', blocked: ' + ', '.join(brake) if brake else ''})")


def review(passthrough: list[str]) -> list[str]:
    if "--end" in passthrough:
        handback_fires([a for a in passthrough if a != "--end"])
        return []
    active = re.match(r"(\d+)/(\d+)", budget("review", passthrough).get("review_active", "0/1"))
    if active and int(active.group(1)) >= int(active.group(2)):
        # The active review runs pick up newly ready PRs and do the hygiene themselves.
        print("enough review runs are active (heartbeats in the ledger)")
        return []
    work = []
    for pr in sorted(open_prs(), key=urgent_first):
        lab, n = labels(pr), pr["number"]
        if "auto:needs-human" in lab:
            continue
        if pr["user"]["login"] == "dependabot[bot]":
            work.append(f"dependabot: #{n}")
            continue
        if pr["draft"]:
            if age_min(pr["updated_at"]) > 24 * 60:
                work.append(f"quiet draft: #{n}")
            continue
        if "auto:review-requested" in lab and not locked(pr):
            work.append(f"review: #{n} {pr['head']['ref']}{' (urgent)' if 'auto:urgent' in lab else ''}")
        elif not lab and age_min(pr["updated_at"]) > 30:
            work.append(f"not handed over: #{n}")
        elif age_min(pr["updated_at"]) > 30 and not stuck_alert_posted(pr):
            # Hygiene (watchdog, stale lock, approved-but-conflicting, auto-merge guard).
            work.append(f"hygiene: #{n} quiet for {int(age_min(pr['updated_at']))} min")
    alerts = api(f"repos/{REPO}/dependabot/alerts?state=open&per_page=100")
    fresh = [a for a in alerts if age_min(a["created_at"]) < 24 * 60]  # type: ignore[union-attr]
    if fresh:
        work.append(f"new dependabot alerts: {len(fresh)}")
    return work


def stuck_alerts(pr: dict) -> list[bool]:
    """For every comment on the PR: is it the watchdog's alert for the current head?"""
    marker = f"<!-- auto-watchdog stuck sha={pr['head']['sha']} -->"
    found: list[bool] = []
    for page in count(1):
        comments = api(f"repos/{REPO}/issues/{pr['number']}/comments?per_page=100&page={page}")
        found += [c["body"].startswith(marker) for c in comments]  # type: ignore[union-attr]
        if len(comments) < 100:
            break
    return found


def stuck_alert_posted(pr: dict) -> bool:
    """The watchdog already alerted for this head SHA: nothing new until it moves."""
    return any(stuck_alerts(pr))


def stuck_unanswered(pr: dict) -> bool:
    """The alert for this head is the last word: no run has looked at the PR since."""
    return stuck_alerts(pr)[-1:] == [True]


def idea(passthrough: list[str]) -> list[str]:
    b = budget("idea", passthrough)
    if b.get("new_work") == "no" or b.get("finish_only") == "yes":
        print("near the weekly usage cap or daily fire budget: the backlog can wait")
        return []
    prs = open_prs()
    ideas_open = [p for p in prs if p["head"]["ref"].startswith("auto/ideas-")]
    if ideas_open:
        print(f"ideas PR already open: #{ideas_open[0]['number']} (only cleanup, section 4)")
    return [f"idea run{' (cleanup only)' if ideas_open else ''}"]


def main() -> int:
    if len(sys.argv) < 2 or sys.argv[1] not in ("dev", "review", "idea"):
        print(__doc__)
        return 2
    role, passthrough = sys.argv[1], sys.argv[2:]
    subprocess.run(["git", "-C", str(ROOT), "fetch", "-q", "origin", "master"], check=False)
    is_paused = paused()
    if is_paused and role != "review":
        print("paused (.automation-paused on master)\nwork=no")
        return 0
    try:
        work = {"dev": dev, "review": review, "idea": idea}[role](passthrough)
    except (subprocess.CalledProcessError, KeyError, ValueError) as error:
        print(f"GitHub not readable ({error}): treat as work=yes\nwork=yes")
        return 2
    if role == "review" and "--end" in passthrough:
        return 0
    if is_paused:
        # decided 2026-12-19: dependency and security updates keep flowing during a pause.
        work = [w for w in work if w.startswith(("dependabot: ", "new dependabot alerts"))]
        print("paused (.automation-paused on master): Dependabot PRs and alerts only")
    for item in work:
        print(f"work: {item}")
    print(f"work={'yes' if work else 'no'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
