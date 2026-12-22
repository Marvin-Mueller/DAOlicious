#!/usr/bin/env python3
"""The demo household's data as the ingest rates it today (e2e/fixtures/demo-data.json).

  scripts/demo-data.py            write the file (after a change that rates a demo recipe anew)
  scripts/demo-data.py --check    fail and show the difference when the file is out of date

The browser tests see the knowledge base through this data and through what they save or scan
themselves. So a change to the knowledge base that leaves this file as it is needs only the
tests that do the latter (scripts/ci-scope.sh); a changed file starts all of them.

Expects a built src/DAOlicious.Ingest.Cli and the ingest package. Always rated with the demo
excerpts, so the result is the same with and without the private lists.
"""

from __future__ import annotations

import contextlib
import difflib
import io
import json
import os
import sqlite3
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
TARGET = ROOT / "e2e/fixtures/demo-data.json"
# Says which rules rated a row, so it differs after every change to the knowledge base.
STAMP = "rules_stamp"

os.environ["DAOLICIOUS_NUTRITION_TABLE"] = str(ROOT / "data/nutrition-demo.json")
os.environ["DAOLICIOUS_SIGHI_CACHE"] = str(ROOT / "data/sighi-demo.json")
sys.path.insert(0, str(ROOT / "ingest"))

import seed_demo  # noqa: E402


def value(column: str, raw: object) -> object:
    return json.loads(raw) if column.endswith("_json") and isinstance(raw, str) else raw


def demo_data() -> str:
    seed_demo.SIGHI_CACHE = seed_demo.SIGHI_DEMO
    with tempfile.TemporaryDirectory() as folder:
        db = Path(folder) / "recipes.db"
        sys.argv = ["seed_demo.py", "--db", str(db)]
        with contextlib.redirect_stdout(io.StringIO()):
            seed_demo.main()
        with contextlib.closing(sqlite3.connect(db)) as conn:
            conn.row_factory = sqlite3.Row
            tables = conn.execute("SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name")
            data = {}
            for (table,) in tables.fetchall():
                rows = [
                    {c: value(c, row[c]) for c in row.keys() if c != STAMP}
                    for row in conn.execute(f'SELECT * FROM "{table}"')
                ]
                data[table] = sorted(rows, key=lambda row: json.dumps(row, sort_keys=True))
    return json.dumps(data, ensure_ascii=False, indent=1) + "\n"


def main() -> int:
    check = "--check" in sys.argv[1:]
    data = demo_data()
    if not check:
        TARGET.write_text(data, encoding="utf-8")
        return 0
    stored = TARGET.read_text(encoding="utf-8") if TARGET.exists() else ""
    if data == stored:
        return 0
    diff = difflib.unified_diff(stored.splitlines(), data.splitlines(), "stored", "rated now", lineterm="", n=2)
    print("\n".join(list(diff)[:80]))
    print("::error::The demo data is rated differently now. If that is intended, run scripts/demo-data.py and commit the file.")
    return 1


if __name__ == "__main__":
    sys.exit(main())
