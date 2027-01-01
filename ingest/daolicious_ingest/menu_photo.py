"""menu_photo.py -- Read a photographed restaurant menu into a menu draft.

The draft (menu language, dishes with the ingredients the menu describes) is shown to the
household on a review page before any dish is rated (ADR 0033, point 2). Rating then runs in
``DAOlicious.Ingest.Cli`` like a recipe, with likely hidden ingredients per dish type from
``hidden-ingredients.json``; nothing here rates or judges a dish.

Design constraints (CLAUDE.md, ADR 0001/0011/0033):
  - Ingest only: runs as a background job, never in the runtime read path.
  - One Claude request per menu, photos shrunk and capped like the photo import
    (``extract_draft``). Without ``ANTHROPIC_API_KEY`` it reports ``llm_off``.
  - The answer never contains a verdict: the model only transcribes.
  - The client is injectable; tests never call the API.

CLI (used by the web app)::

    python -m daolicious_ingest.menu_photo --dir <draft folder>

The folder holds ``input/`` (uploaded photos or a PDF). On success ``menu.json`` is written
(contract v1 below) and ``Menu: ok`` printed; on failure ``Error-Code: <code>`` and exit 1.

Contract v1 (``menu.json``)::

    {"v": 1, "language": "it", "dishes": [{"name": "...", "type": "risotto" | null,
        "lines": [{"text": "funghi porcini", "de": "Steinpilz", "main": true}, ...]}]}

``text`` is the menu's own wording (shown to the household), ``de`` the plain German food
name the knowledge base matches (its canonical names are German), ``main`` marks what the
dish is built on (the structural role of a recipe line).

After the household has reviewed the draft, ``--rate`` turns ``menu.json`` into
``dishes.json`` through ``DAOlicious.Ingest.Cli rate-dishes`` (see :func:`rate_menu`).
"""

from __future__ import annotations

import argparse
import json
import os
import sys
from pathlib import Path
from typing import Any

from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.draft_media import beside_blocks, file_blocks
from daolicious_ingest.extract_draft import default_client
from daolicious_ingest.found_so_far import FoundSoFar
from daolicious_ingest.llm_answer import ask_claude
from daolicious_ingest.llm_role import DEFAULT_MODEL
from daolicious_ingest.logs import get_logger
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.score_bridge import ScoreBridgeError, default_cli_cmd, score_recipe

_log = get_logger(__name__)

CONTRACT_VERSION = 1
MAX_DISHES = 80
# Room for MAX_DISHES transcribed dishes (one recipe needs 8000); still a plain, non-streamed call.
MENU_MAX_TOKENS = 20000
# 20k output tokens take minutes, not the 90 s of one recipe. The app's job timeout
# (RecipeImportOptions.MenuReadTimeoutSeconds) covers this request plus its one retry.
MENU_REQUEST_TIMEOUT_S = 300.0
LANGUAGES = ("de", "en", "fr", "it", "es", "pt")

# Same names as the "type" entries of src/DAOlicious.Knowledge/data/hidden-ingredients.json
# (a test keeps both in step).
DISH_TYPES = (
    "risotto", "pasta", "cream-soup", "soup", "sauce-dish", "vegetables", "mashed", "gratin",
    "fried", "salad", "fish", "dessert", "asian-stir-fry", "pizza",
)  # fmt: skip
NO_TYPE = "none"

_SYSTEM_PROMPT = """\
You transcribe restaurant menus from photos into a structured list of dishes. A household \
with food intolerances checks the list before anything else happens, and a filter reads \
every ingredient you list, so accuracy matters more than completeness.

Rules:
- Only transcribe. Never judge whether a dish is suitable, safe or free from anything.
- language: the main language of the menu as an ISO code (de, en, fr, it, es, pt); \
another language -> the closest of these.
- One entry per dish or drink that names food. Skip prices, section headings, opening \
hours, allergen footnote codes and marketing text.
- name: the dish name as printed, in the menu's language. Do not translate.
- lines: only the ingredients the menu itself names for this dish, one per entry. \
Never add ingredients the menu does not name. Per line:
  - text: the menu's wording ("funghi porcini", "Rahmsauce").
  - de: the plain German name of the food, singular, without preparation \
("Steinpilz", "Rahm"); for a German menu the same food without adjectives.
  - main: true when the dish is built on it (the tomato of a tomato soup, the porcini of \
a porcini risotto), else false.
- type: the kind of dish from the given list when it clearly is one, else "none".
- If the material is not a menu, return no dishes."""


def dish_schema(line: dict[str, Any]) -> dict[str, Any]:
    """Answer schema of one dish whose lines follow ``line`` (also used by ``plate_photo``)."""
    return {
        "type": "object",
        "properties": {
            "name": {"type": "string"},
            # A word for "none of them": the API refuses an enum beside a list of types.
            "type": {"type": "string", "enum": [*DISH_TYPES, NO_TYPE]},
            "lines": {"type": "array", "items": line},
        },
        "required": ["name", "type", "lines"],
        "additionalProperties": False,
    }


_LINE_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "text": {"type": "string"},
        "de": {"type": "string"},
        "main": {"type": "boolean"},
    },
    "required": ["text", "de", "main"],
    "additionalProperties": False,
}

_OUTPUT_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "language": {"type": "string"},
        "dishes": {
            "type": "array",
            "items": dish_schema(_LINE_SCHEMA),
        },
    },
    "required": ["language", "dishes"],
    "additionalProperties": False,
}


def _text(value: Any) -> str:  # noqa: ANN401 -- JSON value
    return " ".join(str(value).split()) if isinstance(value, str) else ""


def _line(value: Any) -> dict[str, Any] | None:  # noqa: ANN401 -- JSON value
    """One ingredient line of contract v1, or None when it names nothing."""
    if not isinstance(value, dict):
        return None
    text = _text(value.get("text"))
    german = _text(value.get("de")) or text
    if not text:
        return None
    return {"text": text, "de": german, "main": value.get("main") is True}


def to_menu(answer: dict[str, Any]) -> dict[str, Any]:
    """Normalise the answer into contract v1; ``DraftError("not_menu")`` without dishes."""
    language = _text(answer.get("language")).lower()[:2]
    dishes: list[dict[str, Any]] = []
    seen: set[str] = set()
    raw = answer.get("dishes")
    for dish in raw if isinstance(raw, list) else []:
        if not isinstance(dish, dict):
            continue
        name = _text(dish.get("name"))
        if not name or name.casefold() in seen:
            continue
        seen.add(name.casefold())
        kind = dish.get("type")
        lines_raw = dish.get("lines")
        lines = [_line(v) for v in lines_raw] if isinstance(lines_raw, list) else []
        dishes.append({
            "name": name,
            "type": kind if kind in DISH_TYPES else None,
            "lines": [line for line in lines if line is not None],
        })  # fmt: skip
    if not dishes:
        raise DraftError("not_menu")
    return {
        "v": CONTRACT_VERSION,
        "language": language if language in LANGUAGES else "de",
        "dishes": dishes[:MAX_DISHES],
    }


def _named(answer: dict[str, Any]) -> tuple[str, list[Any]]:
    """The dishes of a menu that is still being read."""
    return "", [dish.get("name") for dish in answer.get("dishes") or []]


def read_menu(
    draft_dir: Path,
    *,
    client: Any = None,  # noqa: ANN401 -- Claude client or test double
    model: str = DEFAULT_MODEL,
) -> dict[str, Any]:
    """Read the photos in *draft_dir*, ask Claude once and write ``menu.json``."""
    inputs = sorted((draft_dir / "input").glob("*")) if (draft_dir / "input").is_dir() else []
    if not inputs:
        raise DraftError("not_menu", "no photo")
    if client is None:
        raise DraftError("llm_off")
    types = ", ".join(DISH_TYPES)
    content = [
        *file_blocks(inputs),
        *beside_blocks(draft_dir),
        {"type": "text", "text": f"Dish types: {types}.\n\nTranscribe this menu."},
    ]
    menu = to_menu(
        ask_claude(
            client,
            model,
            content,
            system=_SYSTEM_PROMPT,
            schema=_OUTPUT_SCHEMA,
            max_tokens=MENU_MAX_TOKENS,
            so_far=FoundSoFar(draft_dir, _named),
            fast=True,
        )
    )
    (draft_dir / "menu.json").write_text(
        json.dumps(menu, ensure_ascii=False, indent=2), encoding="utf-8"
    )
    return menu


def rating_request(menu: dict[str, Any]) -> dict[str, Any]:
    """The reviewed menu as input of ``rate-dishes``: German lines parsed to canonical names."""
    dishes = menu.get("dishes")
    return {
        "v": CONTRACT_VERSION,
        "dishes": [
            {
                "name": _text(dish.get("name")),
                "type": dish.get("type") if dish.get("type") in DISH_TYPES else None,
                "lines": [
                    {
                        "text": line["text"],
                        "de": line["de"],
                        "canonical_name": parse_ingredient(line["de"]).name or line["de"].lower(),
                        "main": line["main"],
                    }
                    for line in (_line(v) for v in dish.get("lines") or [])
                    if line is not None
                ],
            }
            for dish in (dishes if isinstance(dishes, list) else [])
            if isinstance(dish, dict) and _text(dish.get("name"))
        ][:MAX_DISHES],
    }


def rate_dishes(request: dict[str, Any], *, cli_cmd: list[str] | None = None) -> dict[str, Any]:
    """Run ``DAOlicious.Ingest.Cli rate-dishes``; ``DraftError("rating_failed")`` when it cannot."""
    try:
        cmd = [*(cli_cmd if cli_cmd is not None else default_cli_cmd()), "rate-dishes"]
        return score_recipe(request, cli_cmd=cmd)
    except (ScoreBridgeError, ValueError, OSError) as exc:  # OSError: no dotnet, no CLI build
        raise DraftError("rating_failed", str(exc)) from exc


def rate_menu(draft_dir: Path, *, cli_cmd: list[str] | None = None) -> dict[str, Any]:
    """Rate the reviewed ``menu.json`` like recipes and write ``dishes.json`` (contract v1).

    ``DAOlicious.Ingest.Cli rate-dishes`` adds the likely hidden ingredients per dish type and
    stores every potentially problematic ingredient as a flag; the verdict per person is
    computed at runtime (``VerdictRule``, then ``DishEstimate``).
    """
    path = draft_dir / "menu.json"
    if not path.is_file():
        raise DraftError("not_menu", "no menu.json")
    try:
        request = rating_request(json.loads(path.read_text(encoding="utf-8")))
    except ValueError as exc:  # a broken menu.json is our own file, not the person's upload
        raise DraftError("rating_failed", str(exc)) from exc
    if not request["dishes"]:
        raise DraftError("not_menu")
    rated = rate_dishes(request, cli_cmd=cli_cmd)
    (draft_dir / "dishes.json").write_text(
        json.dumps(rated, ensure_ascii=False, indent=2), encoding="utf-8"
    )
    return rated


def main(argv: list[str] | None = None) -> int:
    """CLI entry point; returns the exit code."""
    parser = argparse.ArgumentParser(prog="python -m daolicious_ingest.menu_photo")
    parser.add_argument("--dir", required=True, help="Draft folder (input/ or menu.json)")
    parser.add_argument("--rate", action="store_true", help="Rate the reviewed menu.json")
    args = parser.parse_args(argv)
    model = os.environ.get("DAOLICIOUS_LLM_MODEL", "").strip() or DEFAULT_MODEL
    try:
        if args.rate:
            rate_menu(Path(args.dir))
            print("Dishes: ok", flush=True)
            return 0
        read_menu(Path(args.dir), client=default_client(MENU_REQUEST_TIMEOUT_S), model=model)
    except DraftError as exc:
        _log.error("%s", exc)
        print(f"Error-Code: {exc.code}", flush=True)
        return 1
    except OSError as exc:  # unreadable photos; when rating, a file that cannot be read or written
        _log.error("%s", exc)
        print(f"Error-Code: {'rating_failed' if args.rate else 'unreadable'}", flush=True)
        return 1
    print("Menu: ok", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
