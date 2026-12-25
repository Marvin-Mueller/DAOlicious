"""plate_photo.py -- Read a photo of a plate: an own recipe, or a guess of the dish.

"Foto vom Teller" in the diary and "Gericht fotografieren" under eating out
(docs/features/plate-photo.md): the web app stores the photo in a draft folder marked
``kind.txt`` = ``plate`` together with ``plate-candidates.json``, the household's recipes it may
match (today's planned and cooked dishes first, at most ``MAX_CANDIDATES``; none for a dish in a
restaurant). This module asks Claude once which of those recipes the photo shows and, for
everything else, which dish it probably is. The guess is rated like a menu dish
(``rate-dishes``). The person picks or corrects; nothing is logged here.

Design constraints (CLAUDE.md, ADR 0001, ADR 0011, ADR 0033, docs/features/plate-photo.md):
  - Ingest only: runs as a background job in a draft folder, never at runtime.
  - Recipe ids only from the sent list (a JSON schema enum); any other id is dropped.
  - A guess is a proposal: what is not to be seen is marked ``likely``, grams are a span, and
    nutrients come from the food table, never from the model.
  - Without ``ANTHROPIC_API_KEY`` the code is ``llm_off`` (the web app hides the button).
  - Privacy: the photo is deleted in a ``finally``, on success and on failure; the request
    carries recipe titles and ingredient names only, nothing about people or ratings.

Contract v1::

    plate-candidates.json  {"v": 1, "language": "de", "recipes": [{"id": "...", "title": "...",
                                                  "ingredients": ["...", ...]}, ...]}
    candidates.json        {"v": 1, "recipes": ["<id>", ...]}   (at most MAX_PICKS, may be empty)
    guess.json             {"v": 1, "name": "...", "type": "pasta" | null, "lines": [{"text": "...",
                               "de": "...", "main": true, "likely": false, "grams": [90, 130]}]}
                           (missing when the photo shows no food)
    plate-added.json       {"v": 1, "lines": ["Erbsen", ...]}   (foods the person added)
    dish.json              the rated guess, contract v1 of ``rate-dishes`` with one dish

A folder without a photo but with ``guess.json`` is rated again with the added foods, without a
request. The CLI is ``extract_draft`` (it dispatches on ``kind.txt``).
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.extract_draft import file_blocks
from daolicious_ingest.found_so_far import FoundSoFar
from daolicious_ingest.llm_answer import ask_claude
from daolicious_ingest.llm_role import DEFAULT_MODEL
from daolicious_ingest.logs import get_logger
from daolicious_ingest.menu_photo import DISH_TYPES, dish_schema, rate_dishes
from daolicious_ingest.parse_ingredients import parse_ingredient

_log = get_logger(__name__)

CONTRACT_VERSION = 1

# Same caps as the web app (PlateCandidates): recipes sent, ingredient names per recipe.
MAX_CANDIDATES = 150
MAX_INGREDIENTS = 8

# Candidates shown to the person.
MAX_PICKS = 3

# Foods of a guessed dish, and the most one of them can weigh on a plate.
MAX_LINES = 20
MAX_GRAMS = 1500

# Up to 15 lines of a dish with their spans (a list of ids alone needs 400).
ANSWER_MAX_TOKENS = 3000

# Names of the guess in the language the app is shown in.
_LANGUAGES = {"de": "German", "en": "English", "es": "Spanish"}

_SYSTEM_PROMPT = """\
You look at a photo of a meal for the food diary of a person with food intolerances. The \
person checks and corrects your answer before it counts.

recipe_ids: if a list of the household's own recipes comes with the photo, the ids of at \
most three recipes that could be on the plate, the most likely first, only ids from the \
list. Empty when none fits or no list was sent.

dish: which dish the photo shows, for one serving. null when the photo shows no food.
- name: a short, common name of the dish in the asked language.
- type: the kind of dish from the given list when it clearly is one, else null.
- lines: its foods, one per entry, the main ones first, at most 15. Single foods \
("spaghetti", "bacon", "cream"), never a compound such as "carbonara sauce". Per line:
  - text: the plain name of the food in the asked language.
  - de: the plain German name of the food, singular, without preparation.
  - main: true when the dish is built on it.
  - seen: true only when the food itself can be recognised in the photo. false for what \
such a dish usually contains but the photo cannot show: the cream, wine, flour or stock \
of a sauce, cooking fat, spices, sugar. Never mark a guess as seen.
  - grams_low, grams_high: the span of this food in the serving on the plate, as a recipe \
would list it (pasta, rice and pulses dry, meat raw). Make the span as wide as your doubt.
Never say whether the meal is suitable, safe or free from anything. Do not mention people \
or places in the photo."""

_LINE_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "text": {"type": "string"},
        "de": {"type": "string"},
        "main": {"type": "boolean"},
        "seen": {"type": "boolean"},
        "grams_low": {"type": "number"},
        "grams_high": {"type": "number"},
    },
    "required": ["text", "de", "main", "seen", "grams_low", "grams_high"],
    "additionalProperties": False,
}

_DISH_SCHEMA = dish_schema(_LINE_SCHEMA)


def _schema(ids: list[str]) -> dict[str, Any]:
    """Answer schema: ids from the sent recipes only (none sent: no such field), and the dish."""
    properties: dict[str, Any] = {"dish": {"anyOf": [_DISH_SCHEMA, {"type": "null"}]}}
    if ids:
        properties["recipe_ids"] = {"type": "array", "items": {"type": "string", "enum": ids}}
    return {
        "type": "object",
        "properties": properties,
        "required": list(properties),
        "additionalProperties": False,
    }


def _named(answer: dict[str, Any]) -> tuple[str, list[Any]]:
    """Name and ingredients of a dish that is still being looked at."""
    dish = answer.get("dish") or {}
    return str(dish.get("name") or ""), [line.get("text") for line in dish.get("lines") or []]


def _read_json(path: Path) -> dict[str, Any]:
    """A contract file as an object, ``{}`` when missing, broken or of another version."""
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        return {}
    return data if isinstance(data, dict) and data.get("v") == CONTRACT_VERSION else {}


def _language(draft_dir: Path) -> str:
    """The language the app was shown in at the upload, German when it is none of the known."""
    language = str(_read_json(draft_dir / "plate-candidates.json").get("language"))
    return language if language in _LANGUAGES else "de"


def read_candidates(draft_dir: Path) -> list[dict[str, Any]]:
    """The recipes the web app sent, cleaned and capped (``[]`` when missing or broken)."""
    data = _read_json(draft_dir / "plate-candidates.json")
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


def _text(value: Any) -> str:  # noqa: ANN401 -- JSON value
    return " ".join(value.split()) if isinstance(value, str) else ""


def _grams(line: dict[str, Any]) -> list[float] | None:
    """The span of a line in ascending order, or None when it is no usable number."""
    ends = [line.get("grams_low"), line.get("grams_high")]
    numbers = [float(v) for v in ends if isinstance(v, int | float) and not isinstance(v, bool)]
    if len(numbers) != len(ends):
        return None
    low, high = sorted(min(max(v, 0.0), float(MAX_GRAMS)) for v in numbers)
    return [low, high] if high > 0 else None


def to_guess(answer: dict[str, Any]) -> dict[str, Any] | None:
    """The guessed dish as contract v1, or None when the photo shows no food.

    One line per food: a food named twice keeps its first line, unless only the second was seen.
    """
    dish = answer.get("dish")
    if not isinstance(dish, dict) or not _text(dish.get("name")):
        return None
    lines: dict[str, dict[str, Any]] = {}
    raw = dish.get("lines")
    for value in raw if isinstance(raw, list) else []:
        if not isinstance(value, dict) or not _text(value.get("text")):
            continue
        german = _text(value.get("de")) or _text(value.get("text"))
        likely = value.get("seen") is not True
        known = lines.get(german.casefold())
        if known is not None and (likely or not known["likely"]):
            continue
        lines[german.casefold()] = {
            "text": _text(value.get("text")),
            "de": german,
            "main": value.get("main") is True and not likely,
            "likely": likely,
            "grams": _grams(value),
        }
    if not lines:
        return None
    kind = dish.get("type")
    return {
        "v": CONTRACT_VERSION,
        "name": _text(dish.get("name")),
        "type": kind if kind in DISH_TYPES else None,
        "lines": list(lines.values())[:MAX_LINES],
    }


def rating_request(guess: dict[str, Any], added: list[str], language: str = "de") -> dict[str, Any]:
    """The guess and the foods the person added as input of ``rate-dishes``.

    One line per canonical name: the person's answers go by it. The added foods are marked
    ``typed``: they come in the language of the app, and the rating finds their German name or the
    line of the dish they mean.
    """
    lines: dict[str, dict[str, Any]] = {}
    for line in guess["lines"]:
        name = parse_ingredient(str(line["de"])).name or str(line["de"]).lower()
        known = lines.get(name.casefold())
        if known is None:
            lines[name.casefold()] = {**line, "canonical_name": name}
        elif known["likely"] and not line["likely"]:
            # What the photo shows counts more than what is usual, except for grams it lacks.
            grams = line["grams"] or known["grams"]
            lines[name.casefold()] = {**line, "canonical_name": name, "grams": grams}
    typed = [
        {
            "text": name,
            "de": name,
            "canonical_name": parse_ingredient(name).name or name.lower(),
            "main": False,
            "typed": True,
        }
        for name in added
    ]
    dish = {
        "name": guess["name"],
        "type": guess["type"],
        "language": language,
        "lines": [*lines.values(), *typed],
    }
    return {"v": CONTRACT_VERSION, "dishes": [dish]}


def rate_guess(draft_dir: Path, *, cli_cmd: list[str] | None = None) -> None:
    """Rate ``guess.json`` with the added foods like a menu dish and write ``dish.json``."""
    guess = _read_json(draft_dir / "guess.json")
    if not guess:
        return
    added = _read_json(draft_dir / "plate-added.json").get("lines") or []
    request = rating_request(guess, [_text(v) for v in added if _text(v)], _language(draft_dir))
    rated = rate_dishes(request, cli_cmd=cli_cmd)
    (draft_dir / "dish.json").write_text(json.dumps(rated, ensure_ascii=False), encoding="utf-8")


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
    cli_cmd: list[str] | None = None,
) -> list[str]:
    """Read the photo in ``draft_dir/input``, write the matches and the guess, delete the photo.

    Returns the matched recipe ids. Without a photo an earlier guess is only rated again.
    """
    try:
        inputs = sorted((draft_dir / "input").glob("*")) if (draft_dir / "input").is_dir() else []
        if not inputs:
            if not (draft_dir / "guess.json").is_file():
                raise DraftError("not_recipe", "no photo")
            rate_guess(draft_dir, cli_cmd=cli_cmd)
            return []
        if client is None:
            raise DraftError("llm_off")
        recipes = read_candidates(draft_dir)
        ids = [r["id"] for r in recipes]
        request = [
            f"Language of the names: {_LANGUAGES[_language(draft_dir)]}.",
            f"Dish types: {', '.join(DISH_TYPES)}.",
            *([_listing(recipes)] if recipes else []),
        ]
        answer = ask_claude(
            client,
            model,
            [*file_blocks(inputs[:1]), {"type": "text", "text": "\n\n".join(request)}],
            system=_SYSTEM_PROMPT,
            schema=_schema(ids),
            max_tokens=ANSWER_MAX_TOKENS,
            so_far=FoundSoFar(draft_dir, _named),
        )
        found = picks(answer, ids)
        guess = to_guess(answer)
        if guess is not None:
            (draft_dir / "guess.json").write_text(
                json.dumps(guess, ensure_ascii=False), encoding="utf-8"
            )
            try:
                rate_guess(draft_dir, cli_cmd=cli_cmd)
            except DraftError as exc:
                if not found:
                    raise
                # The own recipes are the better answer; without a rating the guess is not offered.
                _log.warning("Guessed dish not rated: %s", exc)
        # Last: the web app takes this file as "done".
        (draft_dir / "candidates.json").write_text(
            json.dumps({"v": CONTRACT_VERSION, "recipes": found}), encoding="utf-8"
        )
        return found
    finally:
        _delete_photos(draft_dir)
