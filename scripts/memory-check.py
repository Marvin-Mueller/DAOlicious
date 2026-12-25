#!/usr/bin/env python3
"""Runs the production image with the server's memory, uses it, and fails when the setup of the
demo household or an import needs too much (ADR 0009). Such an import once hung the app:
every test had passed.

    scripts/memory-check.py IMAGE               the memory check
    scripts/memory-check.py IMAGE --recovery    also: a frozen app comes back by itself

It reads what the container's processes hold for themselves (anonymous memory) from its control
group. Needs Docker and nothing else.
"""

from __future__ import annotations

import argparse
import contextlib
import html
import http.cookiejar
import json
import re
import subprocess
import sys
import threading
import time
import urllib.error
import urllib.parse
import urllib.request
from collections.abc import Callable
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

# What the 512 MB machine has; .NET sizes its heap after it.
SERVER_MB = 461
# 225 MB here was the app that left production 21 MB and hung, so this leaves it about 65 (ADR 0009).
MAX_USED_MB = 180
# .NET sizes its youngest heap generation after the CPU cache: up to a sixth of the memory on the
# server, far less on a small runner. An image that no longer sets it is tried with that amount.
HEAP_SETTING = "DOTNET_GCgen0size"
SERVER_HEAP = "0x4D00000"

NAME = "dao-memory-check"
URL = "http://localhost:8098"
PAGES = ["/", "/recipes", "/week", "/shopping", "/profile", "/diary", "/eating-out", "/help", "/import"]
INGREDIENTS = """500 g Mehl|250 g Butter|3 Eier|200 ml Milch|2 Tomaten|1 Zwiebel|100 g Parmesan|1 Dose Thunfisch
150 g Spinat|2 EL Sojasauce|1 TL Zimt|50 g Walnüsse|1 Zitrone|200 g Champignons|1 Becher Joghurt"""

browser = urllib.request.build_opener(
    urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar())
)


def docker(*args: str, check: bool = True) -> str:
    done = subprocess.run(
        ["docker", *args], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, check=False
    )
    if check and done.returncode:
        sys.exit(f"docker {args[0]} failed: {done.stdout.strip()}")
    return done.stdout.strip()


def get(path: str, form: dict[str, str] | None = None) -> tuple[str, str]:
    """Final address and body."""
    data = urllib.parse.urlencode(form).encode() if form else None
    with browser.open(urllib.parse.urljoin(URL, path), data, timeout=60) as answer:
        return answer.url, answer.read().decode()


def wait_for(what: str, seconds: int, ready: Callable[[], bool]) -> float:
    start = time.monotonic()
    while time.monotonic() - start < seconds:
        try:
            if ready():
                return time.monotonic() - start
        except (urllib.error.URLError, OSError):
            pass
        time.sleep(1)
    print(docker("logs", "--tail", "20", NAME, check=False))
    sys.exit(f"::error::{what}: not within {seconds} s")


def healthy() -> bool:
    return get("/healthz")[1] == "Healthy"


def status() -> dict:
    return json.loads(get("/ops/status")[1])


class Usage(threading.Thread):
    """The most memory the container held at one time. An import peaks for a fraction of a second."""

    def __init__(self) -> None:
        super().__init__(daemon=True)
        pid = docker("inspect", "--format", "{{.State.Pid}}", NAME)
        groups = dict(
            line.split(":", 2)[1:] for line in Path(f"/proc/{pid}/cgroup").read_text().splitlines()
        )
        # Version 2 has one group, version 1 one per resource.
        old = "memory" in groups
        folder = f"memory{groups['memory']}" if old else groups[""].lstrip("/")
        self.file = Path("/sys/fs/cgroup") / folder / "memory.stat"
        self.key = "total_rss " if old else "anon "
        self.peak = self.read()
        self.start()

    def read(self) -> int:
        for line in self.file.read_text().splitlines():
            if line.startswith(self.key):
                return int(line.split()[1]) // 2**20
        sys.exit(f"::error::{self.file} does not name {self.key.strip()}.")

    def run(self) -> None:
        with contextlib.suppress(OSError):  # the container is gone
            while True:
                self.peak = max(self.peak, self.read())
                time.sleep(0.02)


def token(page: str) -> str:
    found = re.search(r'name="__RequestVerificationToken" value="([^"]+)"', page)
    if not found:
        sys.exit("::error::The page has no form to post, the check needs an update.")
    return html.unescape(found[1])


def demo_household_ready() -> bool:
    """The app sets it up by itself soon after a start (AgentDemoHousehold); imports wait for it."""
    log = docker("logs", NAME)
    if failed := re.search(r"Agent demo household not set up: [^\n]*", log):
        sys.exit(f"::error::{failed[0]}")
    return "Agent demo household ready" in log


def save_recipe(number: int) -> None:
    """Writes a recipe by hand and saves it: Python and the scorer start next to the app."""
    _, page = get("/import")
    draft, page = get(
        "/import", {"_handler": "own-recipe", "__RequestVerificationToken": token(page)}
    )
    rows = re.split(r"[|\n]", INGREDIENTS)
    form = {f"Form.IngredientRows[{i}]": row for i, row in enumerate(rows)}
    form |= {
        "_handler": "draft-form",
        "__RequestVerificationToken": token(page),
        "Form.Title": f"Speicherprobe {number}",
        "Form.StepRows[0]": "Alles mischen und 30 Minuten backen.",
        "Form.Servings": "4",
        "Form.Action": "save",
    }
    get(draft, form)

    def saved() -> bool:
        ended = re.findall(r"\(SaveDraft\) finished: (\w+)", docker("logs", NAME))
        if ended.count("Succeeded") < len(ended):
            sys.exit("::error::Saving a recipe failed.")
        return len(ended) > number

    wait_for("Saving a recipe", 60, saved)


def freeze_and_wait() -> None:
    before = status()["startedAt"]
    app = docker(
        "exec", NAME, "sh", "-c", "grep -l '^dotnet' /proc/[0-9]*/comm | head -n 1 | cut -d/ -f3"
    )
    docker("exec", NAME, "kill", "-STOP", app)
    seconds = wait_for(
        "The frozen app did not come back",
        180,
        lambda: healthy() and status()["startedAt"] != before,
    )
    restarts = status()["restarts"]["last24Hours"]
    if restarts != 1:
        sys.exit(f"::error::The app reports {restarts} restarts instead of 1.")
    print(f"A frozen app answered again after {seconds:.0f} s.")


def main() -> None:
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument("image")
    parser.add_argument("--recovery", action="store_true")
    parser.add_argument(
        "--env", action="append", default=[], help="NAME=value for the app, to try a setting"
    )
    args = parser.parse_args()

    if HEAP_SETTING not in docker("inspect", "--format", "{{.Config.Env}}", args.image):
        args.env.insert(0, f"{HEAP_SETTING}={SERVER_HEAP}")
    limit = f"{SERVER_MB}m"
    docker("rm", "--force", NAME, check=False)
    docker(
        "run", "--detach", "--name", NAME, "--init", "--restart", "on-failure:3", "--publish", "8098:8080",
        "--cpus", "1", "--memory", limit, "--memory-swap", limit,
        *(part for setting in args.env for part in ("--env", setting)), args.image,
    )  # fmt: skip
    try:
        wait_for("Start", 120, healthy)
        usage = Usage()
        started = status()["startedAt"]
        with ThreadPoolExecutor(4) as people:
            list(people.map(get, PAGES * 6))
        idle = usage.read()
        wait_for("The demo household", 150, demo_household_ready)
        demo = usage.peak
        with ThreadPoolExecutor(1) as person:
            for number in range(3):
                reading = person.submit(lambda: [get(page) for page in PAGES])
                save_recipe(number)
                reading.result()

        print(
            f"The app holds {idle} MB after {len(PAGES) * 6} pages, {demo} MB at the worst moment "
            f"until the demo household is ready and {usage.peak} MB at the worst moment of the whole "
            f"check, imports included (allowed: {MAX_USED_MB} of {SERVER_MB})."
        )
        if status()["startedAt"] != started:
            sys.exit("::error::The app restarted during the check: out of memory.")
        if usage.peak > MAX_USED_MB:
            sys.exit(f"::error::{usage.peak} MB is too much for the server (ADR 0009).")
        if args.recovery:
            freeze_and_wait()
    finally:
        docker("rm", "--force", NAME, check=False)


if __name__ == "__main__":
    main()
