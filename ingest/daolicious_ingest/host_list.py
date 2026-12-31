"""host_list.py -- Rate what a host plans to cook, without storing a recipe.

Whoever cooks for the household checks an own plan on the host page
(docs/features/host-guide.md). It runs through the same parse -> role -> score path as a
draft, but nothing reaches the database: the page is open without sign-in. Who can eat it is
compared at runtime from the flags, like for every recipe (ADR 0001).

The folder holds one of these:

- ``text.txt``: an ingredient list, rated as typed, no paid service;
- ``url.txt``: a recipe page, read with the scraper of the import and, when it is in another
  language, translated like there;
- ``input/`` (photos, PDF), ``text.txt`` with an empty file ``whole`` beside it (a recipe with its
  steps) or a post in ``url.txt``: read by Claude first. The app counts these per link.

CLI (web app)::

    python -m daolicious_ingest.host_list --dir <draft folder>

Writes ``rated.json`` next to it:
``{"title": "...", "ingredients": [...], "headings": [0], "flags": [...], "flags_version": n,
"uncertain": ["..."]}``. ``uncertain`` are lines that were hard to read. What was read is also left
as ``recipe.json`` (draft contract, ``import_draft``) and, for the page's field, as ``text.txt``.
``headings`` are the positions of lines that may be a name instead of a food ("Lasagne", "Für die
Sauce:"): rated like all others, but the app only shows them when a list knows a problem in them.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
from collections.abc import Callable
from functools import partial
from pathlib import Path
from typing import Any

from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.extract_draft import default_client, read_inputs
from daolicious_ingest.importer import error_code
from daolicious_ingest.llm_role import DEFAULT_MODEL
from daolicious_ingest.llm_translate import SOURCE_LANGUAGE, default_translator, language_code
from daolicious_ingest.logs import get_logger
from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.score_bridge import ScoreBridgeError, score_recipe
from daolicious_ingest.scrape_web import is_social_url, scrape_any
from daolicious_ingest.translate_recipes import to_german

_log = get_logger(__name__)

#: Lines rated at most. More is refused, never cut: a line left out would read as fine.
MAX_LINES = 60

_BULLET = re.compile(r"^\s*(?:[-*•\u2013·▪☐□]\s*)+")
#: Between the foods of a list typed in one line; a comma inside a number ("2,5 dl") is none.
_SEPARATOR = re.compile(r";|,(?!\d)")

_SENTENCE_END = re.compile(r"(?<=[.!?])\s+|\n")

#: A host also photographs a shopping list or the back of a package.
_ALSO = """
- Here a list of ingredients alone counts as a recipe too: a shopping list, a note or the \
ingredients on a package. Then "instructions" is empty and "title" is what stands there."""

Score = Callable[[dict[str, Any]], dict[str, Any]]
Scrape = Callable[[str], dict[str, Any]]
Translate = Callable[[dict[str, Any]], dict[str, Any]]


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


def _unsure_lines(recipe: dict[str, Any], typed: list[str]) -> list[str]:
    """What was hard to read, without the steps: only the ingredients are checked here.

    Only a whole step or sentence is left out. A word out of one stays, it may be a misread food:
    better one line too many than that unnoticed.
    """
    unsure = [str(line).strip().rstrip(": ") for line in recipe.get("uncertain") or []]
    foods = "\n".join(typed).casefold()
    steps = [str(step) for step in recipe.get("instructions") or []]
    sentences = {_plain(s) for step in steps for s in (step, *_SENTENCE_END.split(step))}
    return [
        line
        for line in unsure
        if line and (line.casefold() in foods or _plain(line) not in sentences)
    ]


def _plain(sentence: str) -> str:
    return " ".join(sentence.casefold().split()).strip(" .:!?")


def _translate(page: dict[str, Any], folder: Path) -> dict[str, Any]:
    """Keeps the answer only in *folder*: what a host checks is deleted with it."""
    env = {**os.environ, "DAOLICIOUS_TRANSLATE_CACHE": str(folder / "translation.sqlite")}
    return to_german(page, default_translator(None, env))


def _read_page(url: str, scrape: Scrape, translate: Translate) -> dict[str, Any]:
    page = translate({**scrape(url), "source_kind": "web", "source_url": url})
    language = language_code(page.get("language"))
    if language and language != SOURCE_LANGUAGE and not page.get("translated_from"):
        # Our lists know German names: nobody checked what stands there.
        return {**page, "uncertain": page["ingredients"]}
    return page


def read_recipe(
    folder: Path,
    *,
    client: Any = None,  # noqa: ANN401 -- anthropic client or test double
    scrape: Scrape = scrape_any,
    translate: Translate | None = None,
) -> dict[str, Any] | None:
    """What *folder* holds as a recipe (like a draft), or None for a plain list."""
    link = folder / "url.txt"
    url = link.read_text(encoding="utf-8").strip() if link.is_file() else ""
    if url and not is_social_url(url):
        return _read_page(url, scrape, translate or partial(_translate, folder=folder))
    if not url and not (folder / "input").is_dir() and not (folder / "whole").is_file():
        return None
    model = os.environ.get("DAOLICIOUS_LLM_MODEL", "").strip() or DEFAULT_MODEL
    return read_inputs(folder, client=client or default_client(), model=model, also=_ALSO)


def rate_list(
    folder: Path,
    *,
    score: Score = score_recipe,
    client: Any = None,  # noqa: ANN401 -- anthropic client or test double
    scrape: Scrape = scrape_any,
    translate: Translate | None = None,
) -> dict[str, Any]:
    """Rate what is in *folder* and write ``rated.json``."""
    recipe = read_recipe(folder, client=client, scrape=scrape, translate=translate)
    if recipe is None:
        path = folder / "text.txt"
        text = path.read_text(encoding="utf-8") if path.is_file() else ""
        title = title_of(text)
        typed = [line for line in lines_of(text) if line.strip(": ")]
        headings = [title] if title else []
        raw: dict[str, Any] = {"title": title, "ingredients": [line.rstrip(": ") for line in typed]}
    else:
        title = str(recipe.get("title") or "").strip()
        typed = [str(line).strip() for line in recipe["ingredients"] if str(line).strip(": ")]
        headings = []
        raw = {**recipe, "title": title, "ingredients": [line.rstrip(": ") for line in typed]}
    headings += [line.rstrip(": ") for line in typed if _is_heading(line)]
    if not typed:
        raise DraftError("not_recipe", "no lines")
    if len(typed) > MAX_LINES:
        raise DraftError("too_long", f"{len(typed)} lines")
    try:
        rated = score(build_recipe_dict("host", "host-list", raw))
    except (ScoreBridgeError, ValueError, OSError) as exc:  # OSError: no dotnet, no CLI build
        raise DraftError("rating_failed", str(exc)) from exc
    result = {
        "title": title,
        "headings": _positions(rated.get("ingredients") or [], headings),
        "uncertain": _unsure_lines(recipe or {}, typed),
        **{key: rated.get(key) for key in ("ingredients", "flags", "flags_version")},
    }
    if recipe is not None:
        read = "\n".join([*([title, ""] if title else []), *typed])
        (folder / "text.txt").write_text(read, encoding="utf-8")
        _write_json(folder / "recipe.json", recipe)
    _write_json(folder / "rated.json", result)
    return result


def _write_json(path: Path, value: dict[str, Any]) -> None:
    path.write_text(json.dumps(value, ensure_ascii=False), encoding="utf-8")


def main(argv: list[str] | None = None) -> int:
    """CLI entry point; returns the exit code."""
    parser = argparse.ArgumentParser(prog="python -m daolicious_ingest.host_list")
    parser.add_argument("--dir", required=True, help="Draft folder")
    args = parser.parse_args(argv)
    try:
        rate_list(Path(args.dir))
    except DraftError as exc:
        _log.error("%s", exc.code)  # never the text: a stranger wrote it
        print(f"Error-Code: {exc.code}", flush=True)
        return 1
    except Exception as exc:  # any scraper failure ends in a reason, never in a stack trace
        _log.error("%s", type(exc).__name__)
        print(f"Error-Code: {error_code(exc)}", flush=True)
        return 1
    print("List: ok", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
