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
WEAKER also names traits that are forgiven now (small dose, cooked away) and substitutes that
carry less.
Without the full histamine list (data/sighi-cache.json) lost histamine ratings mostly stay
unseen; the last line then says so.
"histamine milder" is all the output says about the private list, whatever changed (class,
freshness, a substitute); do not add the details by hand in public texts (ADR 0016).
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
    "Sauerkraut Rotwein Spinat Joghurt Erdnüsse Sesam Schmand Lachs Gerste Mandeln Schinken Essiggurken "
    # Count only by their whole name.
    "Teig Wild"
).split()
# {a} is the food under test, {b} another food with a load. Each also runs in small letters.
WORDINGS = (
    "{a} zum Braten vegane {b}",
    "{a} zum Braten: glutenfrei",
    "{a} zum Servieren laktosefreie {a}",
    "{a}, zur Not ohne {b}",
    "{b}, z. B. ohne Salz inkl. {a}",
    "{b}, zur Not ohne Salz dazu {a}",
    "{a}, z. B. ohne Salz in veganer {b}",
    "Brot ohne Hefe, zur Not ohne Salz in {a}",
    "{b}, zum Teil geschmolzen, glutenfrei",
    "vegane {b}, z. B. ohne Salz, laktosefreie {a}",
    "{b}, z. B. ohne Salz, glutenfrei und {a}",
    "Reis, zum grössten Teil {a} und {b}",
    "glutenfreie {b} zur Hälfte {a} und 20 g Zucker",
    "Brot ohne Hefe, zum Teil ohne Salz; {a}, Pfeffer",
    "{b} ohne Salz zum Beispiel {a}",
    "frische statt getrocknete {a}",
    "200 g statt 100 g {a}",
    "Reis statt sahne ersatzweise {a}",
    "200 g {a}",
    "{a}, {b}",
    "{a}, {b}, Salz",
    "{a} und {b}",
    "{a} und 100 g {b}, abgetropft",
    "{a} + {b}",
    "{a} mit {b}",
    "{a} samt {b}",
    "{a} inkl. 100 g {b}",
    "{a} ersatzweise {b}",
    "{a}, gehackt nebst {b}",
    "{a}/{b}/Lachs ersatzweise Sellerie",
    "{a} ersatzweise {b}/Lachs/Butter",
    "{a}/{b} ersatzweise 2 % Milch",
    "{a} ersatzweise rote/gelbe Paprika",
    "200 g wahlweise {a} oder {b}",
    "1 Dose wahlweise {a} oder {b}",
    "{a} wahlweise aus glutenfreiem Mehl",
    "{a} wahlweise aus laktosefreier Milch",
    "{a} wahlweise gekocht oder {b}",
    "{a} wahlweise glutenfrei und {b}",
    "{a} in {b}",
    "{a}/{b}",
    "{a} - {b}",
    "{a} oder {b}",
    "{a} und / oder {b}",
    "{a} oder {b}, gerne auch beides",
    "{a} oder {b} (50:50)",
    "Nudeln auf {a} oder {b}",
    "{a} oder {b} samt Nudeln",
    "{a} (oder {b})",
    "(oder {b}) {a}",
    "{a} (bzw. {b})",
    "Reis (oder 1 Dose {a} (400 g))",
    "Reis (oder {a} aus der Dose)",
    "Reis (alternativ: {a})",
    "Reis (oder auch {a})",
    "Reis (oder ein paar Tropfen {a})",
    "Reis (oder 1 / 2 dl {a})",
    "Reis (alternativ: Weglassen), {a}",
    "Reis (oder Hirse oder {a}) und Zucchini",
    "Reis oder 100 g {a}, getrocknet",
    "Reis oder etwa 100 g {a}, getrocknet",
    "Reis oder zwei Dosen {a} und {b}",
    "Reis oder eine Dose {a} + {b}",
    "Reis oder eine Dose {a} + eine Dose {b}",
    "Reis oder zwei Dosen à 150 g {a}",
    "Reis oder 1 Dose/150 g {a}",
    "Reis oder 1-2 Dosen/150 g {a}",
    "Etwa 1 Dose {a}",
    "Etwa 1 Dose (150 g, abgetropft) {a}",
    "Reis oder 1 Dose {a} statt {b}",
    "Reis bzw. 1 Dose {a} mit {b}",
    "Reis / 100 g {a}, {b}",
    "Reis oder Hirse, oder {a}",
    "Reis, oder {a} (oder {b}), gewürfelt, Zucchini",
    "Zucchini (oder Reis) und {a}, mit {b}",
    "Zucchini (wahlweise 1 Dose {a})",
    "Reis + Zucchini (wahlweise {a})",
    "Reis (oder im Winter {a})",
    "Reis (oder am besten {a})",
    "Reis (oder etwas {a})",
    "Reis (oder vom {a})",
    "Reis (oder auf {a})",
    "Reis (oder für {a} Tatar)",
    "{a} (mit {b}) oder Zucchini",
    "Zucchini oder (mit {b}) {a}",
    "1/2 Glas {a}, mit {b}, oder Zucchini",
    "2 Äpfel, geschält, oder {a}",
    "Reis und 100 g {a} (mit oder ohne {b})",
    "Reis und 100 g {a} (evtl. ohne {b})",
    "Reis und 100 g {a} (ohne {b} oder wenig)",
    "Reis (auch ohne {a})",
    "{a} (am besten ohne {b})",
    "{a} (glutenfrei, evtl. ohne {b})",
    "{a}, evtl. ohne {b}, glutenfrei",
    "Reis und 100 g {a} (dafür {b})",
    "Brot ohne Hefe + {a}",
    "Milch ohne Laktose sowie {a}",
    "Brot ohne Hefe plus 100 g {a}",
    "Kekse ohne Zucker u. {a}",
    "Reis und 100 g {a} (je 2 {b})",
    "Zucker und 100 g {a} (Sorte {b} oder Vanille)",
    "{a} ({b})",
    "1 Dose {a} (400 g), {b}",
    "1 Dose {a}, abgetropft",
    "Salz, {a}",
    "Reis und (400 g) {a}",
    "Reis, evtl. {a}",
    "{a} ca. 500 g, {b}",
    "{a} zum Braten und {b}",
    "{a} zum Braten mit {b}",
    "{a} zum Braten in {b} und 100 g Mehl",
    "{a} zum Braten/{b} und Mehl",
    "{a} zum Braten und Backen oder 100 g {b}",
    "{a} zum Servieren mit und ohne {b}",
    "{a} zum Braten von Hand und {b} und 20 g Zucker",
    "{a} zum Braten bzw. {b} oder Reis",
    "{a} zum Braten oder Zubereiten von {b}",
    "{a} zum Braten als Vorspeise oder Hauptgang mit {b}",
    "{a} oder Saft von 1 Zitrone",
    "{a} oder Haxe vom Kalb",
    "2 EL {b} zum Bestreichen, {a}",
    "{a}, fein gehackt",
    "{a} (20 % Fett)",
    "{a}, 3,5 % Fett",
    "{a} für 1 Kuchen",
    "{a}; dazu {b}",
    "Käse: {a} und {b}",
    "{a} – {b}",
    "{a} - dazu {b}",
    "{a} +50 g {b}",
    "{a}, geriebener Käse",
    "Bergkäse, {a}",
    "{a}, laktosefrei, {b}",
    "{a} ohne Zucker mit {b}",
    "{a} mit oder ohne Salz mit {b}",
    "{a} mit {b} mit oder ohne Salz",
    "{a} mit oder ohne Salz mit {b} belegt",
    "{a} gekocht mit oder ohne {b}",
    "{a} aus der Dose mit oder ohne Salz",
    "{a} mit Reis und Mais mit oder ohne Salz",
    "{b} mit oder ohne {a} pur",
    "{b} auf Reis mit oder ohne {a}",
    "Reis mit oder ohne {a}, mit {b}",
    "Reis ohne Salz mit {a} plus Mais",
    "Suppe ohne Fleisch mit oder ohne {a}",
    "Suppe mit oder ohne {a}, mit veganem Käse",
    "{a} in Scheiben ohne Schale mit {b}",
    "{a} mit oder ohne Salz mit veganem Käse ohne Zucker",
    "{a} oder Margarine ohne Salz, mit {b} aus der Dose",
    "{a} aus Norwegen ohne Haut mit Reis",
    "{a} aus dem Rauch mit oder ohne Salz",
    "Reis mit oder ohne Salz mit {a} aus dem Rauch",
    "{a} aus Italien aus der Dose ohne Haut mit Reis",
    "vegane Suppe mit oder ohne Speck mit {a}",
    "frische {a} für die Form",
    "eingelegte {a}",
    "{a}, eingelegt in {b}",
    "vegane {a}",
    "{a}, milchfrei oder normal",
    "milchfreie (oder normale) {a}",
    "{a}-Kuchen",
    "{a}-Sauce",
    "Rapsöl + 2 EL zum Braten + {a}",
    "Reis und 1 Dose (400 g, abgetropft) {a}",
    "Zwiebeln und 100 ml (oder {a}) Wasser",
    "Zucchini (oder {a}), Zwiebeln",
    "{a}, laktosefrei, Salz",
    "{a}- und {b}-Sauce",
    "{a}, bei Bedarf ohne Salz plus {b}",
    "{a}, bei Bedarf ohne Salz, mit {b}",
    "{a} / ggf. glutenfreie {a} ohne Salz, mit {b}",
    "{a} evtl. ohne Salz in {b}",
    "{a}, gerne ohne Salz, {b}",
    "{a}, nicht ohne Salz + {b}",
    "{a} oder wahlweise vegane {a} und {b}",
    "{a} oder je nach Wunsch glutenfreie {a} mit {b}",
    "{a} oder je nach Bedarf ohne Salz und {b}",
    "Nudeln ohne Ei, mit Butter zu {a} gegeben",
    "Nudeln, mit {a} zu Zucchini gegeben",
    "Reis ohne Salz, mit {a} im Rauch gegart",
    "Reis ohne Salz, mit {a} in Salz eingelegt",
    "Reis ohne Salz, mit der Gabel unter {a} gehoben",
    "Reis, mit {a} bei 180 Grad im Ofen 10 Minuten gebacken",
    "Reis ohne Salz, mit Zwiebeln zu {a}reduktion 10 Minuten verkocht",
    "Reis ohne Salz, mit {a} in Weinreduktion gekocht",
    "Reis ohne Salz, mit {a} in geräucherten Scheiben serviert",
    "Reis ohne Salz, mit {a} zu einer fermentierten Paste verarbeitet",
    "Reis ohne Salz, mit {a} zu Blubber Sauce verkocht",
    "Reis ohne Salz, mit {a} zu Rotweinjus im Topf zu Brei verkocht",
    "Reis ohne Salz, mit {a} 4 Wochen gelagert",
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


def histamine_list() -> str:
    given = os.environ.get("DAOLICIOUS_SIGHI_CACHE")
    return given or str(shared("data/sighi-cache.json") or ROOT / "data/sighi-demo.json")


def rate(tree: Path, lines: list[str]) -> list[dict[str, Any]]:
    env = {**os.environ, "PYTHONPATH": str(tree / "ingest")}
    env.pop("DAOLICIOUS_CLI_DIR", None)
    env["DAOLICIOUS_SIGHI_CACHE"] = histamine_list()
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
            s["to_display"]: swap_load(s) for f in flags for s in f.get("alternatives") or []
        },
        "forgiven": forgiven(flags),
    }


def forgiven(flags: list[dict[str, Any]]) -> dict[str, set[str]]:
    """Loads of a line the runtime forgives for some people (VerdictRule), with the reason.

    Only when every food with that load has the reason: one that has not keeps the line strict.
    """

    def reasons(flag: dict[str, Any]) -> dict[str, set[str]]:
        small = {t for t, dose in (flag.get("doses") or {}).items() if dose == "small"}
        cooked = set(flag.get("heat_labile") or []) if flag.get("heat") == "heated" else set()
        # Freshness never forgives the strictest class (VerdictRule).
        fresh = flag.get("freshness_dependent") and flag["histamine_class"] != HISTAMINE[-1]
        return {
            "small dose": small,
            "cooked away": cooked,
            "fresh": {"histamine"} if fresh else set(),
        }

    def loads(flag: dict[str, Any]) -> set[str]:
        histamine = {"histamine"} if flag["histamine_class"] != HISTAMINE[0] else set()
        return {*(flag.get("contains") or []), *(flag.get("may_contain") or []), *histamine}

    found: dict[str, set[str]] = {}
    for load in {load for f in flags for load in loads(f)}:
        carrying = [reasons(f) for f in flags if load in loads(f)]
        for reason in carrying[0]:
            if all(load in r[reason] for r in carrying):
                found.setdefault(reason, set()).add(load)
    return found


def swap_load(swap: dict[str, Any]) -> dict[str, Any]:
    """What a substitute still carries; nothing when it solves everything."""
    left = swap.get("remaining") or {}
    return {
        "histamine": left.get("histamine_class", HISTAMINE[0]),
        "fresh": bool(left.get("freshness_dependent")),
        "lactose": left.get("lactose", LACTOSE[0]),
        "contains": set(left.get("contains") or []),
        "may": set(left.get("may_contain") or []),
        "cooked": set(swap.get("cooked_away") or []),
    }


def milder_swap(old: dict[str, Any], new: dict[str, Any]) -> list[str]:
    """What a substitute lost of its load; histamine comes as the bare word (see compare)."""
    carried = old["contains"] | old["may"]
    fresh = (
        old["histamine"] != HISTAMINE[0]
        and new["fresh"]
        and not old["fresh"]
        and new["histamine"] != HISTAMINE[-1]
    )
    return [
        *(["histamine"] if fresh or milder(old["histamine"], new["histamine"], HISTAMINE) else []),
        *(["less lactose"] if milder(old["lactose"], new["lactose"], LACTOSE) else []),
        *(f"no {t}" for t in sorted(carried - new["contains"] - new["may"])),
        *(f"{t} only may" for t in sorted(old["contains"] & new["may"] - new["contains"])),
        *(f"{t} cooked away" for t in sorted((new["cooked"] - old["cooked"]) & carried)),
    ]


def milder(old: str, new: str, order: list[str]) -> bool:
    return old != new and (
        new in order and (old not in order or order.index(new) < order.index(old))
    )


def compare(old: dict[str, Any], new: dict[str, Any]) -> tuple[str, str] | None:
    """The group a line belongs to and what changed; None when nothing got milder.

    Everything the histamine list says about a food is private (ADR 0016), and this output ends up
    in pull requests. So a class, the freshness mark and what a substitute carries all read
    "histamine milder", without saying which of them changed.
    """
    kept = sorted(old["swaps"].keys() & new["swaps"].keys())
    swaps = {s: milder_swap(old["swaps"][s], new["swaps"][s]) for s in kept}
    now = {
        reason: (loads - old["forgiven"].get(reason, set()))
        & (old["contains"] | old["may"] | {"histamine"})
        for reason, loads in new["forgiven"].items()
    }
    histamine = (
        milder(old["histamine"], new["histamine"], HISTAMINE)
        or (old["histamine"] != HISTAMINE[0] and bool(now.get("fresh")))
        or any("histamine" in changes for changes in swaps.values())
    )
    lost = [f"-{t}" for t in sorted(old["contains"] - new["contains"] - new["may"])]
    if histamine:
        lost.append("histamine milder")
    if milder(old["lactose"], new["lactose"], LACTOSE):
        lost.append(f"lactose {old['lactose']} > {new['lactose']}")
    if lost:
        return "LOST", ", ".join(lost) + (f" (gap: {', '.join(new['gap'])})" if new["gap"] else "")
    if gone := set(old["gap"]) - set(new["gap"]):
        return "GAP GONE", ", ".join(sorted(gone))
    weaker = [f"{t} only may" for t in sorted(old["contains"] & new["may"] - new["contains"])]
    weaker += [f"-may {t}" for t in sorted(old["may"] - new["may"] - new["contains"])]
    weaker += [f"{t} now {r}" for r, loads in now.items() if r != "fresh" for t in sorted(loads)]
    weaker += [f"{s}: {', '.join(changes)}" for s, changes in swaps.items() if changes]
    if weaker:
        return "WEAKER", ", ".join(weaker)
    if gone := old["swaps"].keys() - new["swaps"].keys():
        return "SWAP LOST", ", ".join(sorted(gone))
    # Another food on the line with the same load hides a lost one from the checks above.
    if words := lost_words(old["name"], new["name"]):
        return "NAME LOST", ", ".join(words)
    return None


def lost_words(old: str, new: str) -> list[str]:
    """Words of the old name without a match in the new one; only a plural ending may differ ("tomate(n)")."""

    def words(name: str) -> list[str]:
        return [w for w in re.findall(r"[^\W\d_]{2,}", name.lower()) if w not in SMALL_WORDS]

    def same(a: str, b: str) -> bool:
        short, long = sorted((a, b), key=len)
        return a == b or (len(short) > 2 and long in {short + end for end in ("n", "e", "er", "s")})

    return [w for w in words(old) if not any(same(w, n) for n in words(new))]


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
    if Path(histamine_list()).name == "sighi-demo.json":
        print("demo list used: lost histamine ratings are NOT covered")
    return 0


if __name__ == "__main__":
    sys.exit(main())
