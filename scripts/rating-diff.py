#!/usr/bin/env python3
"""What a change to the ingredient detection does to real lines, compared with master.

Most correction rounds of detection PRs are about one thing: a line that master rated right
loses an allergen, a histamine class or its "not checked" gap. This rates the same lines with
the merge base and with the working tree (uncommitted changes included) and lists every line
that got milder, so it is found before the review and not in it.

  scripts/rating-diff.py                          the built-in lines (about 1 min)
  scripts/rating-diff.py --foods "buchweizen,fischsauce"
                                                  these foods in every wording as well; name the
                                                  words the change touches and their neighbours
  scripts/rating-diff.py --lines more.txt         more lines, one per row
  scripts/rating-diff.py --base <ref>             compare with this commit instead
  scripts/rating-diff.py --all                    print every line, not only the first 40 per group

The lines: the golden set of the traits plus foods with a load in the wordings that broke in past
reviews (lists, brackets, choices, amounts in the middle, "in", "mit", small letters). Add a
wording to WORDINGS when a review finds one that is missing.

Groups: LOST and GAP GONE are almost always bugs; in the others look at the names in brackets
(old > new) for a food that is missing or misread. A line is compared as a whole: when a food
disappears next to another one with the same load, only NAME LOST shows it.
WEAKER also names new reasons to forgive a load (fresh, small dose, cooked away).
Without the full histamine list (data/sighi-cache.json) lost histamine ratings mostly stay
unseen; the last line then says so.
Histamine classes are never printed; do not add them by hand in public texts (ADR 0016).
"""

from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from typing import Any

ROOT = Path(__file__).resolve().parent.parent
GOLDEN = "tests/DAOlicious.Knowledge.Tests/Golden/traits-golden.txt"
CLI = "src/DAOlicious.Ingest.Cli"
SHARDS = 2  # per version; both run at once and every shard starts two processes

FOODS = (
    "Tomaten Thunfisch Parmesan Mehl Butter Sahne Eier Walnüsse Sellerie Senf Sojasauce Garnelen Salami "
    "Sauerkraut Rotwein Spinat Joghurt Erdnüsse Sesam Schmand Lachs Gerste Mandeln Schinken Essiggurken"
).split()
# {a} is the food under test, {b} another food with a load. Each also runs in small letters.
WORDINGS = (
    "200 g {a}",
    "{a}, {b}",
    "{a}, {b}, Salz",
    "{a} und {b}",
    "{a} und 100 g {b}, abgetropft",
    "{a} + {b}",
    "{a} mit {b}",
    "{a} in {b}",
    "{a}/{b}",
    "{a} - {b}",
    "{a} oder {b}",
    "{a} (oder {b})",
    "(oder {b}) {a}",
    "{a} (bzw. {b})",
    "{a} ({b})",
    "1 Dose {a} (400 g), {b}",
    "1 Dose {a}, abgetropft",
    "Salz, {a}",
    "Reis und (400 g) {a}",
    "Reis, evtl. {a}",
    "{a} ca. 500 g, {b}",
    "{a} zum Braten und {b}",
    "2 EL {b} zum Bestreichen, {a}",
    "{a}, fein gehackt",
    "{a}, laktosefrei, {b}",
    "{a} ohne Zucker mit {b}",
    "frische {a} für die Form",
    "eingelegte {a}",
    "{a}, eingelegt in {b}",
    "vegane {a}",
    "{a}-Kuchen",
    "{a}-Sauce",
    "Rapsöl + 2 EL zum Braten + {a}",
    "Reis und 1 Dose (400 g, abgetropft) {a}",
    "Zwiebeln und 100 ml (oder {a}) Wasser",
    "Zucchini (oder {a}), Zwiebeln",
    "{a}, laktosefrei, Salz",
    "{a}- und {b}-Sauce",
)
HISTAMINE = ["WellTolerated", "Uncertain", "Avoid"]
LACTOSE = ["None", "Low", "High"]
SMALL_WORDS = {"und", "oder", "mit", "in", "im", "ohne", "zum", "zur", "für", "aus", "von", "vom"}

# Runs inside each version with that version's ingest package.
RATE = """
import json, sys
from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.score_bridge import score_recipes
lines = json.load(sys.stdin)
raw = lambda line: {"title": "Probe", "ingredients": [line], "instructions": []}
built = [build_recipe_dict("https://example.org/x", str(i), raw(line)) for i, line in enumerate(lines)]
json.dump([(b["ingredients"], r["flags"]) for b, r in zip(built, score_recipes(built))], sys.stdout)
"""


def run(*cmd: str, cwd: Path = ROOT) -> str:
    done = subprocess.run(cmd, cwd=cwd, capture_output=True, text=True)
    if done.returncode != 0:
        sys.exit(f"{' '.join(cmd)}\n{done.stdout[-3000:]}{done.stderr[-3000:]}")
    return done.stdout.strip()


def corpus(foods: list[str], extra: list[str]) -> list[str]:
    golden = (ROOT / GOLDEN).read_text(encoding="utf-8").splitlines()
    lines = [
        row.split("=>")[0].strip() for row in golden if "=>" in row and not row.startswith("#")
    ]
    tested = foods + FOODS
    for i, a in enumerate(tested):
        b = (
            FOODS[(i + 7) % len(FOODS)]
            if a != FOODS[(i + 7) % len(FOODS)]
            else FOODS[i % len(FOODS)]
        )
        for wording in WORDINGS:
            line = wording.format(a=a, b=b)
            lines += [line, line.lower()]
    return list(dict.fromkeys(lines + extra))


def shared(path: str) -> Path | None:
    """A file git ignores: from this tree, or from the main checkout when this is a worktree of it."""
    main = Path(run("git", "rev-parse", "--path-format=absolute", "--git-common-dir")).parent
    return next((tree / path for tree in (ROOT, main) if (tree / path).is_file()), None)


def rate(tree: Path, lines: list[str]) -> list[dict[str, Any]]:
    env = {**os.environ, "PYTHONPATH": str(tree / "ingest")}
    env.pop("DAOLICIOUS_CLI_DIR", None)
    env.setdefault(
        "DAOLICIOUS_SIGHI_CACHE",
        str(shared("data/sighi-cache.json") or ROOT / "data/sighi-demo.json"),
    )
    python = shared("ingest/.venv/bin/python")
    done = subprocess.run(
        [str(python or sys.executable), "-c", RATE],
        input=json.dumps(lines),
        capture_output=True,
        text=True,
        env=env,
        cwd=tree,
    )
    if done.returncode != 0:
        sys.exit(f"rating failed in {tree}:\n{done.stderr[-3000:]}")
    return [summary(*result) for result in json.loads(done.stdout)]


def summary(ingredients: list[dict[str, Any]], flags: list[dict[str, Any]]) -> dict[str, Any]:
    """The strictest reading of a line over all its flags."""

    def worst(key: str, order: list[str]) -> str:
        # A value this script does not know counts as the strictest, so it is never hidden.
        return max(
            (f[key] for f in flags),
            key=lambda v: order.index(v) if v in order else 99,
            default=order[0],
        )

    def union(key: str) -> set[str]:
        return {trait for f in flags for trait in f.get(key) or []}

    return {
        "name": " | ".join(i["canonical_name"] for i in ingredients),
        "histamine": worst("histamine_class", HISTAMINE),
        "lactose": worst("lactose", LACTOSE),
        "contains": union("contains"),
        "may": union("may_contain"),
        "gap": sorted({f["gap"] for f in flags if f.get("gap")}),
        "swaps": {
            s["to_display"]: swap_loads(s) for f in flags for s in f.get("alternatives") or []
        },
        "relaxes": {reason for f in flags for reason in relaxing(f)},
    }


def relaxing(flag: dict[str, Any]) -> list[str]:
    """What lets the runtime forgive a load of this line for some people (VerdictRule)."""
    return [
        *(["fine when fresh"] if flag.get("freshness_dependent") else []),
        *(f"small dose of {t}" for t, dose in (flag.get("doses") or {}).items() if dose == "small"),
        *(
            f"{t} cooked away"
            for t in flag.get("heat_labile") or []
            if flag.get("heat") == "heated"
        ),
    ]


def swap_loads(swap: dict[str, Any]) -> set[str]:
    """What a substitute still carries; empty when it solves everything."""
    left = swap.get("remaining") or {}
    return {
        *(left.get("contains") or []),
        *(f"may {t}" for t in left.get("may_contain") or []),
        *(["histamine"] if left.get("histamine_class", HISTAMINE[0]) != HISTAMINE[0] else []),
        *(["lactose"] if left.get("lactose", "None") != "None" else []),
    }


def milder(old: str, new: str, order: list[str]) -> bool:
    return old != new and (
        new in order and (old not in order or order.index(new) < order.index(old))
    )


def compare(old: dict[str, Any], new: dict[str, Any]) -> tuple[str, str] | None:
    """The group a line belongs to and what changed; None when nothing got milder.

    Histamine classes are left out on purpose: with the full list they are private (ADR 0016),
    and this output ends up in pull requests.
    """
    lost = [f"-{t}" for t in sorted(old["contains"] - new["contains"] - new["may"])]
    if milder(old["histamine"], new["histamine"], HISTAMINE):
        lost.append("histamine milder")
    if milder(old["lactose"], new["lactose"], LACTOSE):
        lost.append(f"lactose {old['lactose']} > {new['lactose']}")
    if lost:
        return "LOST", ", ".join(lost) + (f" (gap: {', '.join(new['gap'])})" if new["gap"] else "")
    if gone := set(old["gap"]) - set(new["gap"]):
        return "GAP GONE", ", ".join(sorted(gone))
    weaker = [f"{t} only may" for t in sorted(old["contains"] & new["may"] - new["contains"])]
    weaker += [f"-may {t}" for t in sorted(old["may"] - new["may"] - new["contains"])]
    weaker += [f"now {r}" for r in sorted(new["relaxes"] - old["relaxes"])]
    kept = {s: loads for s, loads in old["swaps"].items() if s in new["swaps"]}
    weaker += [f"no longer: {s}" for s in sorted(remaining(kept) - remaining(new["swaps"]))]
    if weaker:
        return "WEAKER", ", ".join(weaker)
    if swaps := old["swaps"].keys() - new["swaps"].keys():
        return "SWAP LOST", ", ".join(sorted(swaps))
    # Another food on the line with the same load hides a lost one from the checks above.
    if words := lost_words(old["name"], new["name"]):
        return "NAME LOST", ", ".join(words)
    return None


def lost_words(old: str, new: str) -> list[str]:
    """Words of the old name without a match in the new one; an ending may differ ("tomate(n)")."""

    def words(name: str) -> list[str]:
        return [w for w in re.findall(r"[^\W\d_]{2,}", name.lower()) if w not in SMALL_WORDS]

    def same(a: str, b: str) -> bool:
        return abs(len(a) - len(b)) <= 2 and (a.startswith(b) or b.startswith(a))

    return [w for w in words(old) if not any(same(w, n) for n in words(new))]


def remaining(swaps: dict[str, set[str]]) -> set[str]:
    return {f"{swap} with {load}" for swap, loads in swaps.items() for load in loads}


def main() -> int:
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument(
        "--foods", default="", help="comma-separated foods to run through every wording"
    )
    parser.add_argument("--lines", type=Path, help="file with more lines")
    parser.add_argument(
        "--base", help="commit to compare with (default: merge base with origin/master)"
    )
    parser.add_argument("--all", action="store_true", help="print every line")
    args = parser.parse_args()

    extra = args.lines.read_text(encoding="utf-8").splitlines() if args.lines else []
    lines = corpus(
        [f.strip() for f in args.foods.split(",") if f.strip()],
        [x.strip() for x in extra if x.strip()],
    )
    base = (
        run("git", "rev-parse", args.base)
        if args.base
        else run("git", "merge-base", "origin/master", "HEAD")
    )

    with tempfile.TemporaryDirectory() as folder:
        tree = Path(folder) / "base"
        run("git", "worktree", "add", "-q", "--detach", str(tree), base)
        try:
            build = (
                "dotnet",
                "build",
                CLI,
                "-v",
                "q",
                "-p:RunAnalyzers=false",
                "-p:EnforceCodeStyleInBuild=false",
            )
            run(*build, cwd=tree)
            run(*build)
            parts = [lines[i::SHARDS] for i in range(SHARDS)]
            with ThreadPoolExecutor() as pool:
                jobs = {
                    (t, i): pool.submit(rate, t, part)
                    for t in (tree, ROOT)
                    for i, part in enumerate(parts)
                }
                pairs = [
                    (line, old, new)
                    for i, part in enumerate(parts)
                    for line, old, new in zip(
                        part, jobs[tree, i].result(), jobs[ROOT, i].result(), strict=True
                    )
                ]
        finally:
            run("git", "worktree", "remove", "--force", str(tree))

    groups: dict[str, list[str]] = {
        "LOST": [],
        "GAP GONE": [],
        "WEAKER": [],
        "SWAP LOST": [],
        "NAME LOST": [],
    }
    for line, old, new in pairs:
        if found := compare(old, new):
            groups[found[0]].append(f"  {line}\n      {found[1]}   [{old['name']} > {new['name']}]")
    changed = sum(old != new for _, old, new in pairs)
    for group, rows in groups.items():
        if rows:
            print(f"\n{group}: {len(rows)}")
            print("\n".join(rows if args.all else rows[:40]))
    counts = ", ".join(f"{group.lower()} {len(rows)}" for group, rows in groups.items())
    print(f"\n{len(pairs)} lines against {base[:9]}: {changed} read or rated differently; {counts}")
    if not shared("data/sighi-cache.json") and "DAOLICIOUS_SIGHI_CACHE" not in os.environ:
        print("demo list used: lost histamine ratings are NOT covered")
    return 0


if __name__ == "__main__":
    sys.exit(main())
