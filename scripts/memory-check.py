#!/usr/bin/env python3
"""Runs the production image with as little memory as the server has, uses it, and fails when
an import leaves too little (ADR 0009). The outage of 2026-12-23 was such an import: every
test passed, the machine ran out of memory.

    sudo apt-get install lxcfs        # once: shows the limit as /proc/meminfo inside the container
    scripts/memory-check.py IMAGE               the memory check
    scripts/memory-check.py IMAGE --recovery    also: a frozen app comes back by itself

Needs Docker and a kernel that enforces memory limits (GitHub's runners do; the cloud
sessions' containers do not, there it stops with a message).
"""

from __future__ import annotations

import argparse
import html
import http.cookiejar
import json
import re
import subprocess
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from collections.abc import Callable
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

# The machine has 461 MB; its kernel and Fly's own processes take about 100 of them.
LIMIT_MB = 360
# A few minutes with demo data need far less than days with a real household: where this check
# leaves 151 to 184 MB (the app before the fix), production had 21 MB left and hung. ADR 0009.
MIN_FREE_MB = 190

NAME = "dao-memory-check"
URL = "http://localhost:8098"
MEMINFO = "/var/lib/lxcfs/proc/meminfo"
PAGES = ["/", "/week", "/shopping", "/profile", "/diary", "/eating-out", "/help", "/import"]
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


def token(page: str) -> str:
    found = re.search(r'name="__RequestVerificationToken" value="([^"]+)"', page)
    if not found:
        sys.exit("::error::The page has no form to post, the check needs an update.")
    return html.unescape(found[1])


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
            sys.exit(
                "::error::Saving a recipe failed. "
                f"Lowest free memory: {status()['memory']['lowestLast24Hours'] // 2**20} MB."
            )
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

    for _ in range(20):
        if Path(MEMINFO).exists():
            break
        time.sleep(1)  # lxcfs starts right after its installation
    else:
        sys.exit(f"::error::{MEMINFO} is missing: is lxcfs running? (systemctl status lxcfs)")

    limit = f"{LIMIT_MB}m"
    docker("rm", "--force", NAME, check=False)
    docker(
        "run", "--detach", "--name", NAME, "--init", "--restart", "on-failure:3", "--publish", "8098:8080",
        "--cpus", "1", "--memory", limit, "--memory-swap", limit, "--volume", f"{MEMINFO}:/proc/meminfo:ro",
        *(part for setting in args.env for part in ("--env", setting)), args.image,
    )  # fmt: skip
    try:
        wait_for("Start", 120, healthy)
        total = int(docker("exec", NAME, "awk", "/^MemTotal/ {print $2}", "/proc/meminfo")) // 1024
        if total > LIMIT_MB:
            sys.exit(
                f"::error::The container sees {total} MB: no limit in effect, the check would prove nothing."
            )

        started = status()["startedAt"]
        with ThreadPoolExecutor(4) as people:
            list(people.map(get, PAGES * 6))
        idle = status()["memory"]["availableBytes"] // 2**20
        with ThreadPoolExecutor(1) as person:
            for number in range(3):
                reading = person.submit(lambda: [get(page) for page in PAGES])
                save_recipe(number)
                reading.result()

        now = status()
        lowest = now["memory"]["lowestLast24Hours"] // 2**20
        print(
            f"Of {total} MB, {idle} MB were free after {len(PAGES) * 6} pages and {lowest} MB at the worst moment (needed: {MIN_FREE_MB})."
        )
        if now["startedAt"] != started:
            sys.exit("::error::The app restarted during the check: out of memory.")
        if lowest < MIN_FREE_MB:
            sys.exit(
                f"::error::Only {lowest} MB stayed free while a recipe was saved, {MIN_FREE_MB} MB are needed (ADR 0009)."
            )
        if args.recovery:
            freeze_and_wait()
    finally:
        docker("rm", "--force", NAME, check=False)


if __name__ == "__main__":
    main()
