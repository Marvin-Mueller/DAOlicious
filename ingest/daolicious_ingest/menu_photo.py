"""menu_photo.py -- Read a photographed restaurant menu into a menu draft (wish 14c).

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
                                          "lines": ["funghi porcini", "..."]}]}
"""

from __future__ import annotations

import argparse
import json
import os
import sys
from pathlib import Path
from typing import Any

from daolicious_ingest.extract_draft import DraftError, ask_claude, default_client, file_blocks
from daolicious_ingest.llm_role import DEFAULT_MODEL
from daolicious_ingest.logs import get_logger

_log = get_logger(__name__)

CONTRACT_VERSION = 1
MAX_DISHES = 80
LANGUAGES = ("de", "en", "fr", "it", "es", "pt")

# Same names as the "type" entries of src/DAOlicious.Knowledge/data/hidden-ingredients.json
# (a test keeps both in step).
DISH_TYPES = (
    "risotto", "pasta", "cream-soup", "soup", "sauce-dish", "vegetables", "mashed", "gratin",
    "fried", "salad", "fish", "dessert", "asian-stir-fry", "pizza",
)  # fmt: skip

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
- lines: only the ingredients and preparations the menu itself names for this dish, \
one per entry, in the menu's wording ("funghi porcini", "Rahmsauce", "gebraten"). \
Never add ingredients the menu does not name.
- type: the kind of dish from the given list when it clearly is one, else null.
- If the material is not a menu, return no dishes."""

_OUTPUT_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "language": {"type": "string"},
        "dishes": {
            "type": "array",
            "items": {
                "type": "object",
                "properties": {
                    "name": {"type": "string"},
                    "type": {"type": ["string", "null"], "enum": [*DISH_TYPES, None]},
                    "lines": {"type": "array", "items": {"type": "string"}},
                },
                "required": ["name", "type", "lines"],
                "additionalProperties": False,
            },
        },
    },
    "required": ["language", "dishes"],
    "additionalProperties": False,
}


def _text(value: Any) -> str:  # noqa: ANN401 -- JSON value
    return " ".join(str(value).split()) if isinstance(value, str) else ""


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
        lines = [_text(v) for v in lines_raw] if isinstance(lines_raw, list) else []
        dishes.append({
            "name": name,
            "type": kind if kind in DISH_TYPES else None,
            "lines": [line for line in lines if line],
        })  # fmt: skip
    if not dishes:
        raise DraftError("not_menu")
    return {
        "v": CONTRACT_VERSION,
        "language": language if language in LANGUAGES else "de",
        "dishes": dishes[:MAX_DISHES],
    }


def read_menu(
    draft_dir: Path,
    *,
    client: Any = None,  # noqa: ANN401 -- anthropic client or test double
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
        {"type": "text", "text": f"Dish types: {types}.\n\nTranscribe this menu."},
    ]
    menu = to_menu(ask_claude(client, model, content, system=_SYSTEM_PROMPT, schema=_OUTPUT_SCHEMA))
    (draft_dir / "menu.json").write_text(
        json.dumps(menu, ensure_ascii=False, indent=2), encoding="utf-8"
    )
    return menu


def main(argv: list[str] | None = None) -> int:
    """CLI entry point; returns the exit code."""
    parser = argparse.ArgumentParser(prog="python -m daolicious_ingest.menu_photo")
    parser.add_argument("--dir", required=True, help="Draft folder (input/)")
    args = parser.parse_args(argv)
    model = os.environ.get("DAOLICIOUS_LLM_MODEL", "").strip() or DEFAULT_MODEL
    try:
        read_menu(Path(args.dir), client=default_client(), model=model)
    except DraftError as exc:
        _log.error("%s", exc)
        print(f"Error-Code: {exc.code}", flush=True)
        return 1
    except OSError as exc:  # unreadable files
        _log.error("%s", exc)
        print("Error-Code: unreadable", flush=True)
        return 1
    print("Menu: ok", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
