"""host_list.py -- Rate the ingredient list a host pasted, without storing a recipe.

Whoever cooks for the household checks an own plan on the host page
(docs/features/host-guide.md). The list runs through the same parse -> role -> score path as a
draft, but nothing reaches the database and no paid service is asked: the page is open without
sign-in. Who can eat it is compared at runtime from the flags, like for every recipe (ADR 0001).

CLI (web app)::

    python -m daolicious_ingest.host_list --dir <draft folder with text.txt>

Writes ``rated.json`` next to it:
``{"title": "...", "ingredients": [...], "headings": [0], "flags": [...], "flags_version": n}``.
``headings`` are the positions of lines that may be a name instead of a food ("Lasagne", "Für die
Sauce:"): rated like all others, but the app only shows them when a list knows a problem in them.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from collections.abc import Callable
from pathlib import Path
from typing import Any

from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.logs import get_logger
from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.score_bridge import ScoreBridgeError, score_recipe

_log = get_logger(__name__)

#: Lines rated at most. More is refused, never cut: a line left out would read as fine.
MAX_LINES = 60

_BULLET = re.compile(r"^\s*(?:[-*•\u2013·▪☐□]\s*)+")
#: Between the foods of a list typed in one line; a comma inside a number ("2,5 dl") is none.
_SEPARATOR = re.compile(r";|,(?!\d)")

Score = Callable[[dict[str, Any]], dict[str, Any]]


def lines_of(text: str) -> list[str]:
    """The lines of a pasted list; one typed in a single line is split at its commas."""
    lines = [_BULLET.sub("", line).strip() for line in text.splitlines()]
    lines = [line for line in lines if line]
    if len(lines) == 1:
        lines = [part.strip() for part in _SEPARATOR.split(lines[0]) if part.strip()]
    return lines


def title_of(text: str) -> str:
    """The dish's name, or nothing when the first line reads like one of the foods.

    It stands apart, has no amount, most lines below have one, and the text is not simply spaced
    out line by line.
    """
    head, _, rest = text.strip().partition("\n")
    lines = lines_of(rest)
    spaced_out = not re.search(r"\S[^\S\n]*\n[^\S\n]*\S", rest)
    with_amount = sum(1 for line in lines if re.search(r"\d", line))
    is_name = (
        not rest.partition("\n")[0].strip()
        and not re.search(r"\d", head)
        and not spaced_out
        and with_amount * 2 > len(lines)
    )
    return _BULLET.sub("", head).strip().rstrip(": ") if is_name else ""


def _is_heading(line: str) -> bool:
    """ "Für die Sauce:" heads a part of the list, but so may "Erdnüsse:"."""
    return line.endswith(":") and not re.search(r"\d", line)


def _positions(ingredients: list[dict[str, Any]], headings: list[str]) -> list[int]:
    """Where the headings ended up; none when nothing else is on the list."""
    raws = [line.get("raw") for line in ingredients]
    found = sorted({raws.index(heading) for heading in headings if heading in raws})
    return found if len(found) < len(raws) else []


def rate_list(folder: Path, *, score: Score = score_recipe) -> dict[str, Any]:
    """Rate ``text.txt`` in *folder* and write ``rated.json``."""
    path = folder / "text.txt"
    text = path.read_text(encoding="utf-8") if path.is_file() else ""
    title = title_of(text)
    typed = [line for line in lines_of(text) if line.strip(": ")]
    lines = [line.rstrip(": ") for line in typed]
    headings = [title] if title else []
    headings += [line.rstrip(": ") for line in typed if _is_heading(line)]
    if not lines:
        raise DraftError("not_recipe", "no lines")
    if len(lines) > MAX_LINES:
        raise DraftError("too_large", f"{len(lines)} lines")
    recipe = build_recipe_dict("host", "host-list", {"title": title, "ingredients": lines})
    try:
        rated = score(recipe)
    except (ScoreBridgeError, ValueError, OSError) as exc:  # OSError: no dotnet, no CLI build
        raise DraftError("rating_failed", str(exc)) from exc
    result = {
        "title": title,
        "headings": _positions(rated.get("ingredients") or [], headings),
        **{key: rated.get(key) for key in ("ingredients", "flags", "flags_version")},
    }
    (folder / "rated.json").write_text(json.dumps(result, ensure_ascii=False), encoding="utf-8")
    return result


def main(argv: list[str] | None = None) -> int:
    """CLI entry point; returns the exit code."""
    parser = argparse.ArgumentParser(prog="python -m daolicious_ingest.host_list")
    parser.add_argument("--dir", required=True, help="Draft folder with text.txt")
    args = parser.parse_args(argv)
    try:
        rate_list(Path(args.dir))
    except DraftError as exc:
        _log.error("%s", exc.code)  # never the text: a stranger wrote it
        print(f"Error-Code: {exc.code}", flush=True)
        return 1
    print("List: ok", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
