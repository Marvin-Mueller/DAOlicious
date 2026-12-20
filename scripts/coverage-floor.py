#!/usr/bin/env python3
"""Coverage floor for the core (Marvin's 10-target, 2026-12-19, audit chapter 7).

Reads the Cobertura files that `dotnet test --collect:"XPlat Code Coverage"` writes under
`tests/*/TestResults/`, takes the best line and branch rate per core assembly and fails when
one is below `tests/coverage-floor.json`. The floor is a ratchet: raise it when coverage
grows, never lower it without a reason in the PR.

  scripts/coverage-floor.py            check against the floor
  scripts/coverage-floor.py --print    only print the measured rates
"""

from __future__ import annotations

import json
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
FLOOR = ROOT / "tests/coverage-floor.json"


def measured() -> dict[str, dict[str, float]]:
    rates: dict[str, dict[str, float]] = {}
    for report in ROOT.glob("tests/*/TestResults/*/coverage.cobertura.xml"):
        for package in ET.parse(report).getroot().iter("package"):  # noqa: S314 - own CI output
            name = package.get("name", "")
            line = float(package.get("line-rate", 0)) * 100
            branch = float(package.get("branch-rate", 0)) * 100
            best = rates.setdefault(name, {"line": 0.0, "branch": 0.0})
            best["line"], best["branch"] = max(best["line"], line), max(best["branch"], branch)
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
