#!/usr/bin/env python3
"""Weekly quality scorecard (docs/automation/idea-finder.md).

Collects the numbers that say whether the app stays at the top in every category, compares
each with its threshold and prints a Markdown table. The idea agent runs it once a week,
puts the table into the issue "Quality scorecard" (label `auto:scorecard`) and turns every
red line without a backlog row into a core row.

  scripts/scorecard.py [--base-url URL] [--json]

Live numbers come from `/ops/status` and the home page; from the cloud the agent proxy
adds the agent key (docs/automation/prod-access.md). A number that cannot be read is
"unknown", never green. Exit code 0; 1 when at least one line is red.
"""

from __future__ import annotations

import json
import re
import subprocess
import sys
import urllib.request
from dataclasses import dataclass
from datetime import UTC, date, datetime
from pathlib import Path

REPO = "Marvin-Mueller/DAOlicious"
ROOT = Path(__file__).resolve().parent.parent
NOW = datetime.now(UTC)


@dataclass
class Line:
    category: str
    metric: str
    value: str
    threshold: str
    ok: bool | None  # None = unknown

    @property
    def state(self) -> str:
        return {True: "green", False: "red", None: "unknown"}[self.ok]


def gh(path: str) -> list | dict | None:
    try:
        out = subprocess.run(["gh", "api", path], capture_output=True, text=True, check=True)
    except (OSError, subprocess.CalledProcessError):
        return None
    return json.loads(out.stdout or "null")


def fetch(url: str) -> tuple[str, dict[str, str]] | None:
    try:
        with urllib.request.urlopen(url, timeout=30) as res:  # noqa: S310 - fixed https URL
            return res.read().decode("utf-8", "replace"), {k.lower(): v for k, v in res.headers.items()}
    except OSError:
        return None


def days_since(value: str) -> float:
    return (NOW - datetime.fromisoformat(value.replace("Z", "+00:00"))).total_seconds() / 86400


def audit_age() -> Line:
    text = (ROOT / "docs/knowledge-base/accuracy-audits.md").read_text(encoding="utf-8")
    dates = [date.fromisoformat(d) for d in re.findall(r"^\| (\d{4}-\d{2}-\d{2})", text, re.M)]
    age = (NOW.date() - max(dates)).days if dates else None
    return Line("Accuracy", "Days since the last accuracy audit", "none" if age is None else str(age),
                "≤ 14", None if age is None else age <= 14)


def gold_set() -> Line:
    found = sorted(p.name for p in (ROOT / "tests").rglob("*GoldSet*.cs"))
    return Line("Accuracy", "Gold-set test in CI (false green = 0)", ", ".join(found) or "missing",
                "present", bool(found))


def false_green(status: dict | None) -> Line:
    cov = (status or {}).get("knowledgeCoverage") or {}
    gap = cov.get("green_with_gap")
    value = None if gap is None else sum(gap.values())
    return Line("Accuracy", "Live recipes rated Green with a knowledge gap", "?" if value is None else str(value),
                "0", None if value is None else value == 0)


def gap_lines(status: dict | None) -> Line:
    cov = (status or {}).get("knowledgeCoverage") or {}
    lines, gaps = cov.get("lines"), cov.get("gap_lines")
    if not lines or gaps is None:
        return Line("Accuracy", "Live ingredient lines without data", "?", "≤ 5 %", None)
    share = 100 * sum(gaps.values()) / lines
    return Line("Accuracy", "Live ingredient lines without data", f"{share:.1f} %", "≤ 5 %", share <= 5)


def prod_errors(status: dict | None) -> Line:
    errors = ((status or {}).get("errors") or {}).get("last7Days")
    return Line("Operations", "Server errors in the last 7 days", "?" if errors is None else str(errors),
                "0", None if errors is None else errors == 0)


def requests(home: tuple[str, dict[str, str]] | None) -> Line:
    if home is None:
        return Line("Performance", "CSS and JS files on the home page", "?", "≤ 10", None)
    n = len(set(re.findall(r'(?:href|src)="([^"]+\.(?:css|js))(?:\?[^"]*)?"', home[0])))
    return Line("Performance", "CSS and JS files on the home page", str(n), "≤ 10", n <= 10)


def vitals(status: dict | None) -> list[Line]:
    """Slowest page area in real use, by the limits the app itself reports (WebVitals.cs)."""
    data = (status or {}).get("vitals") or {}
    limits = data.get("limits") or {}
    lines = []
    for key, name in (("lcp", "LCP"), ("inp", "INP")):
        limit = limits.get(f"{key}Ms")
        views = [(a[key]["p75"], a["area"]) for a in data.get("areas") or []
                 if a.get(key) and a[key]["count"] >= limits.get("minViews", float("inf"))]
        metric = f"Live {name} p75 of the slowest area"
        threshold = "good limit" if limit is None else f"≤ {limit:.0f} ms"
        if limit is None or not views:
            lines.append(Line("Performance", metric, "?", threshold, None))
        else:
            p75, area = max(views)
            lines.append(Line("Performance", metric, f"{p75:.0f} ms ({area})", threshold, p75 <= limit))
    return lines


def csp(home: tuple[str, dict[str, str]] | None) -> Line:
    if home is None:
        return Line("Security", "Script CSP enforced (not Report-Only)", "?", "enforced", None)
    enforced = "script-src" in home[1].get("content-security-policy", "")
    return Line("Security", "Script CSP enforced (not Report-Only)", "yes" if enforced else "report-only",
                "enforced", enforced)


def hsts(home: tuple[str, dict[str, str]] | None) -> Line:
    if home is None:
        return Line("Security", "HSTS max-age in days", "?", "≥ 365", None)
    match = re.search(r"max-age=(\d+)", home[1].get("strict-transport-security", ""))
    days = int(match.group(1)) // 86400 if match else 0
    return Line("Security", "HSTS max-age in days", str(days), "≥ 365", days >= 365)


def dependabot() -> list[Line]:
    prs = gh(f"repos/{REPO}/pulls?state=open&per_page=100")
    alerts = gh(f"repos/{REPO}/dependabot/alerts?state=open&per_page=100")
    lines = []
    if isinstance(prs, list):
        ages = [days_since(p["created_at"]) for p in prs if p["user"]["login"] == "dependabot[bot]"]
        oldest = max(ages, default=0)
        lines.append(Line("Security", "Oldest open Dependabot PR (days)", f"{oldest:.0f}", "≤ 3", oldest <= 3))
    else:
        lines.append(Line("Security", "Oldest open Dependabot PR (days)", "?", "≤ 3", None))
    if isinstance(alerts, list):
        lines.append(Line("Security", "Open Dependabot alerts", str(len(alerts)), "0", not alerts))
    else:
        lines.append(Line("Security", "Open Dependabot alerts", "?", "0", None))
    return lines


def wcag22() -> Line:
    axe = (ROOT / "e2e/tests/axe.ts").read_text(encoding="utf-8")
    on = "wcag22aa" in axe
    return Line("Accessibility", "axe checks WCAG 2.2 AA", "yes" if on else "no", "yes", on)


def master_ci() -> list[Line]:
    runs = gh(f"repos/{REPO}/actions/workflows/ci.yml/runs?branch=master&per_page=100")
    if not isinstance(runs, dict):
        return [Line("Tests", "Red CI runs on master (7 days)", "?", "0", None)]
    week = [r for r in runs["workflow_runs"] if days_since(r["created_at"]) <= 7 and r["conclusion"]]
    red = sum(r["conclusion"] == "failure" for r in week)
    flaky: list[int] = []
    perf: dict[str, dict[str, float]] = {}
    for run in week[:40]:
        if len(flaky) == 10:
            break
        jobs = gh(f"repos/{REPO}/actions/runs/{run['id']}/jobs?per_page=50")
        parts = [job for job in (jobs.get("jobs", []) if isinstance(jobs, dict) else [])
                 # "tests / E2E …": jobs of a called workflow carry the calling job's name in front.
                 if job["name"].split(" / ")[-1].startswith("E2E ")]
        # An overtaken push starts no browser tests, and a part can be cancelled.
        if not parts or any(job["conclusion"] not in ("success", "failure") for job in parts):
            continue
        logs = [subprocess.run(["gh", "api", f"repos/{REPO}/actions/jobs/{job['id']}/logs"],
                               capture_output=True, text=True, check=False).stdout for job in parts]
        # Without Playwright's summary (log gone, build failed) there is no data, which is not "0 flaky".
        if not all(re.search(r"^\S+ +\d+ passed", log, re.M) for log in logs):
            continue
        # Playwright's list reporter only; its GitHub reporter repeats the summary as a notice.
        flaky.append(sum(int(n) for log in logs for n in re.findall(r"^\S+ +(\d+) flaky", log, re.M)))
        perf = perf or e2e_perf("\n".join(logs))
    count = sum(flaky)
    return [Line("Tests", "Red CI runs on master (7 days)", f"{red} of {len(week)}", "0", red == 0),
            Line("Tests", f"Flaky E2E tests in the last {len(flaky)} full master runs",
                 str(count) if flaky else "?", "≤ 2", count <= 2 if flaky else None),
            *perf_lines(perf)]


def e2e_perf(log: str) -> dict[str, dict[str, float]]:
    """The "perf" lines of the E2E run (perf-budget and instant-budget specs): kind -> name -> value.
    A run overtaken by a newer push has none; after a retry the last try counts."""
    found: dict[str, dict[str, float]] = {}
    for kind, name, ms in re.findall(r"\bperf (tap|stored) (.+?): (\d+) ms", log):
        found.setdefault(kind, {})[name] = float(ms)
    for page, lcp, cls in re.findall(r"\bperf (/\S*): \d+ files, LCP (\d+) ms, CLS ([\d.]+)", log):
        found.setdefault("lcp", {})[page] = float(lcp)
        found.setdefault("cls", {})[page] = float(cls)
    return found


def perf_lines(perf: dict[str, dict[str, float]]) -> list[Line]:
    """The slowest value of the newest measured master run, against e2e/perf-budget.json."""
    budget = json.loads((ROOT / "e2e/perf-budget.json").read_text(encoding="utf-8"))
    lines = []
    for kind, metric, key, unit in (("lcp", "largest LCP of the core pages", "lcpMs", " ms"),
                                    ("cls", "largest CLS of the core pages", "cls", ""),
                                    ("tap", "slowest core tap, slow network", "tapMs", " ms"),
                                    ("stored", "slowest stored page, slow network", "storedPageMs", " ms")):
        values = perf.get(kind)
        if not values:
            lines.append(Line("Performance", f"E2E: {metric}", "?", f"≤ {budget[key]}{unit}", None))
            continue
        name, value = max(values.items(), key=lambda item: item[1])
        lines.append(Line("Performance", f"E2E: {metric}", f"{value:g}{unit} ({name})",
                          f"≤ {budget[key]}{unit}", value <= budget[key]))
    return lines


def workflow_green(category: str, metric: str, file: str) -> Line:
    runs = gh(f"repos/{REPO}/actions/workflows/{file}/runs?branch=master&status=completed&per_page=1")
    if not isinstance(runs, dict) or not runs.get("workflow_runs"):
        return Line(category, metric, "?", "green", None)
    run = runs["workflow_runs"][0]
    return Line(category, metric, f"{run['conclusion']} ({run['created_at'][:10]})", "success",
                run["conclusion"] == "success")


def mutation_floor() -> Line:
    config = json.loads((ROOT / "tests/DAOlicious.Domain.Tests/stryker-config.json").read_text(encoding="utf-8"))
    floor = config["stryker-config"]["thresholds"]["break"]
    return Line("Tests", "Mutation score floor of the domain (%)", str(floor), "≥ 85", floor >= 85)


def main() -> int:
    base = "https://daolicious.fly.dev"
    if "--base-url" in sys.argv:
        base = sys.argv[sys.argv.index("--base-url") + 1].rstrip("/")
    status_raw = fetch(f"{base}/ops/status")
    try:
        status = json.loads(status_raw[0]) if status_raw else None
    except json.JSONDecodeError:
        status = None
    home = fetch(f"{base}/")
    lines = [audit_age(), gold_set(), false_green(status), gap_lines(status), requests(home),
             *vitals(status), wcag22(), csp(home), hsts(home), *dependabot(), *master_ci(), mutation_floor(),
             workflow_green("Tests", "Last mutation run on master", "mutation.yml"),
             workflow_green("Security", "Last ZAP baseline scan", "zap.yml"),
             prod_errors(status)]
    if "--json" in sys.argv:
        print(json.dumps([line.__dict__ | {"state": line.state} for line in lines], ensure_ascii=False, indent=2))
    else:
        print(f"Quality scorecard, {NOW:%Y-%m-%d %H:%M} UTC\n")
        print("| Category | Metric | Value | Threshold | State |\n|---|---|---|---|---|")
        for line in lines:
            mark = {"green": "🟢", "red": "🔴", "unknown": "⚪"}[line.state]
            print(f"| {line.category} | {line.metric} | {line.value} | {line.threshold} | {mark} {line.state} |")
        red = [line for line in lines if line.ok is False]
        print(f"\nred={len(red)} unknown={sum(line.ok is None for line in lines)}")
    return 1 if any(line.ok is False for line in lines) else 0


if __name__ == "__main__":
    sys.exit(main())
