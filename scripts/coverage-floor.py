#!/usr/bin/env python3
"""Coverage floor for the core (quality audit, chapter 7).

Reads the Cobertura files that `dotnet test --collect:"XPlat Code Coverage"` writes under
`tests/*/TestResults/`, takes the best line and branch rate per core assembly (generated
code left out) and fails when one is below `tests/coverage-floor.json`. The floor is a
ratchet: raise it when coverage grows, never lower it without a reason in the PR.

  scripts/coverage-floor.py            check against the floor
  scripts/coverage-floor.py --print    only print the measured rates
"""

from __future__ import annotations

import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
FLOOR = ROOT / "tests/coverage-floor.json"


def covered(package: ET.Element) -> dict[str, float]:
    """Line and branch rate of the hand-written files, in percent.

    The report's own rates also count what source generators emit under `obj/`: one more
    `[GeneratedRegex]` adds hundreds of matcher lines that no test aims at and would push
    an unrelated change below the floor.
    """
    lines: dict[tuple[str, str], int] = {}
    branches: dict[tuple[str, str], tuple[int, int]] = {}
    for cls in package.iter("class"):
        file = cls.get("filename", "").replace("\\", "/")
        if "/obj/" in f"/{file}":
            continue
        for line in cls.iterfind("lines/line"):
            key = (file, line.get("number", ""))
            lines[key] = max(lines.get(key, 0), int(line.get("hits", 0)))
            if counts := re.search(r"\((\d+)/(\d+)\)", line.get("condition-coverage", "")):
                branches[key] = max(branches.get(key, (0, 0)), (int(counts[1]), int(counts[2])))
    return {
        "line": 100 * sum(hits > 0 for hits in lines.values()) / max(len(lines), 1),
        "branch": 100 * sum(hit for hit, _ in branches.values()) / max(sum(n for _, n in branches.values()), 1),
    }


def measured() -> dict[str, dict[str, float]]:
    rates: dict[str, dict[str, float]] = {}
    for report in ROOT.glob("tests/*/TestResults/*/coverage.cobertura.xml"):
        for package in ET.parse(report).getroot().iter("package"):  # noqa: S314 - own CI output
            got = covered(package)
            best = rates.setdefault(package.get("name", ""), {"line": 0.0, "branch": 0.0})
            for kind, rate in got.items():
                best[kind] = max(best[kind], rate)
    return rates


def main() -> int:
    rates = measured()
    if not rates:
        print("::error::no coverage reports found (dotnet test --collect:\"XPlat Code Coverage\")")
        return 1
    floor = {k: v for k, v in json.loads(FLOOR.read_text(encoding="utf-8")).items() if not k.startswith("_")}
    failed = False
    for assembly in sorted(set(floor) | {a for a in rates if a in floor}):
        got = rates.get(assembly, {"line": 0.0, "branch": 0.0})
        need = floor[assembly]
        print(f"{assembly}: line {got['line']:.1f} % (floor {need['line']}), "
              f"branch {got['branch']:.1f} % (floor {need['branch']})")
        if "--print" in sys.argv:
            continue
        for kind in ("line", "branch"):
            if got[kind] + 0.05 < need[kind]:
                print(f"::error::{assembly} {kind} coverage {got[kind]:.1f} % is below the floor {need[kind]} %")
                failed = True
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
