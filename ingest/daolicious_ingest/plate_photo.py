"""plate_photo.py -- Match a photo of a plate against the household's own recipes (wish 38b).

The diary's meal sheet offers "Foto vom Teller" (docs/features/plate-photo.md): the web app
stores the photo in a draft folder marked ``kind.txt`` = ``plate`` together with
``plate-candidates.json``, the household's recipes it may match (today's planned and cooked
dishes first, at most ``MAX_CANDIDATES``, each with its title and a few main ingredient names).
This module asks Claude once which of those recipes the photo shows, best first, and writes
their ids to ``candidates.json``. The person then picks one; nothing is logged here.

Design constraints (CLAUDE.md, ADR 0001, ADR 0011, docs/features/plate-photo.md):
  - Ingest only: runs as a background job in a draft folder, never at runtime.
  - The model may only answer with ids from the sent list (a JSON schema enum); any other id
    is dropped. It never names a dish, guesses ingredients or estimates amounts.
  - Without ``ANTHROPIC_API_KEY`` the code is ``llm_off`` (the web app hides the button).
  - Privacy: the photo is deleted in a ``finally``, on success and on failure; the request
    carries recipe titles and ingredient names only, nothing about people or ratings.

Contract v1::

    plate-candidates.json  {"v": 1, "recipes": [{"id": "...", "title": "...",
                                                  "ingredients": ["...", ...]}, ...]}
    candidates.json        {"v": 1, "recipes": ["<id>", ...]}   (at most MAX_PICKS, may be empty)

The CLI is ``extract_draft`` (it dispatches on ``kind.txt``).
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

from daolicious_ingest.extract_draft import DraftError, ask_claude, file_blocks
from daolicious_ingest.llm_role import DEFAULT_MODEL
from daolicious_ingest.logs import get_logger

_log = get_logger(__name__)

CONTRACT_VERSION = 1

# Same caps as the web app (PlateCandidates): recipes sent, ingredient names per recipe.
MAX_CANDIDATES = 150
MAX_INGREDIENTS = 8

# Candidates shown to the person.
MAX_PICKS = 3

_SYSTEM_PROMPT = """\
You look at a photo of a plate of food and decide which of a household's own recipes it
shows. You get the list of recipes with their id, title and main ingredients. Answer with
the ids of at most three recipes that could be on the plate, the most likely first, and
only ids from the list. If none of them fits, answer with an empty list. Do not describe
the photo, do not name other dishes, do not guess amounts or ingredients."""


def _schema(ids: list[str]) -> dict[str, Any]:
    """Answer schema: a list of ids from the sent recipes only."""
    return {
        "type": "object",
        "properties": {
            "recipe_ids": {"type": "array", "items": {"type": "string", "enum": ids}},
        },
        "required": ["recipe_ids"],
        "additionalProperties": False,
    }


def read_candidates(draft_dir: Path) -> list[dict[str, Any]]:
    """The recipes the web app sent, cleaned and capped (``[]`` when missing or broken)."""
    path = draft_dir / "plate-candidates.json"
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        return []
    if not isinstance(data, dict) or data.get("v") != CONTRACT_VERSION:
        return []
    recipes: list[dict[str, Any]] = []
    seen: set[str] = set()
    for item in data.get("recipes") or []:
        if not isinstance(item, dict):
            continue
        rid = str(item.get("id") or "").strip()
        title = str(item.get("title") or "").strip()
        if not rid or not title or rid in seen:
            continue
        seen.add(rid)
        names = [str(n).strip() for n in item.get("ingredients") or [] if str(n).strip()]
        recipes.append({"id": rid, "title": title, "ingredients": names[:MAX_INGREDIENTS]})
    return recipes[:MAX_CANDIDATES]


def picks(answer: dict[str, Any], ids: list[str]) -> list[str]:
    """Ids of the answer that were sent, in the answer's order, without repeats, capped."""
    allowed = set(ids)
    out: list[str] = []
    for value in answer.get("recipe_ids") or []:
        rid = str(value)
        if rid in allowed and rid not in out:
            out.append(rid)
    return out[:MAX_PICKS]


def _listing(recipes: list[dict[str, Any]]) -> str:
    lines = []
    for r in recipes:
        names = f" ({', '.join(r['ingredients'])})" if r["ingredients"] else ""
        lines.append(f"{r['id']}: {r['title']}{names}")
    return "Recipes:\n" + "\n".join(lines)


def _delete_photos(draft_dir: Path) -> None:
    folder = draft_dir / "input"
    if not folder.is_dir():
        return
    for path in folder.glob("*"):
        try:
            path.unlink()
        except OSError as exc:  # the web app deletes the inputs again after the job
            _log.warning("Plate photo not deleted: %s", exc)


def match_plate(
    draft_dir: Path,
    *,
    client: Any = None,  # noqa: ANN401 -- anthropic client or test double
    model: str = DEFAULT_MODEL,
) -> list[str]:
    """Match the photo in ``draft_dir/input`` and write ``candidates.json``; deletes the photo."""
    try:
        inputs = sorted((draft_dir / "input").glob("*")) if (draft_dir / "input").is_dir() else []
        if not inputs:
            raise DraftError("not_recipe", "no photo")
        recipes = read_candidates(draft_dir)
        found: list[str] = []
        if recipes:
            if client is None:
                raise DraftError("llm_off")
            ids = [r["id"] for r in recipes]
            content = [
                *file_blocks(inputs[:1]),
                {"type": "text", "text": _listing(recipes)},
            ]
            answer = ask_claude(
                client, model, content, system=_SYSTEM_PROMPT, schema=_schema(ids), max_tokens=400
            )
            found = picks(answer, ids)
        result = {"v": CONTRACT_VERSION, "recipes": found}
        (draft_dir / "candidates.json").write_text(json.dumps(result), encoding="utf-8")
        return found
    finally:
        _delete_photos(draft_dir)
