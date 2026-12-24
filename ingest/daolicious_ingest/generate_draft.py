"""generate_draft.py -- Draft a recipe from ingredients someone still has (
docs/features/leftovers.md).

When no stored recipe uses what is left in the kitchen, the recipe list offers
"Rezept daraus entwerfen". The web app writes ``generate.json`` into a new draft
folder and queues the same reading job as a photo import; ``extract_draft`` hands
such a folder to this module. One Claude request writes a short home recipe, which
becomes an ordinary import draft marked ``generated``. The household checks it on
the draft page, and saving rates it with the normal pipeline like any recipe.

Design constraints (CLAUDE.md, ADR 0001, ADR 0011, docs/features/leftovers.md):
  - Ingest only: runs as a background job, never in the runtime read path.
  - The request carries only the typed words, the party's restriction keys (traits,
    diet, histamine, lactose) and the portions: never names or other personal data.
  - Nothing here is a tolerance claim: the draft is rated when it is saved.

``generate.json``::

    {"words": [str], "avoid": [str], "servings": int|null}

``avoid`` holds keys as the web app writes them: ``histamine``, ``lactose``,
``lactose-strict``, ``diet:<Diet>``, ``trait:<FoodTraits member>``.
"""

from __future__ import annotations

import json
import re
from pathlib import Path
from typing import Any

MAX_WORDS = 10
MAX_WORD_CHARS = 60
MAX_AVOID = 60
DEFAULT_SERVINGS = 2
MAX_SERVINGS = 12

_KEY_RE = re.compile(
    r"^(histamine|lactose|lactose-strict|diet:[A-Za-z]{1,40}|trait:[A-Za-z]{1,40})$"
)

SYSTEM_PROMPT = """\
You write short, practical home recipes in German for a household that manages food \
intolerances. A person checks your recipe before it is saved, and an \
allergy/intolerance filter then rates every ingredient line, so be concrete.

Rules:
- Build the recipe around the ingredients the person still has; use as many of them \
as make sense together. Common basics (salt, pepper, oil, water, dried herbs) may be added.
- Respect every restriction in the list strictly: leave such ingredients out entirely \
instead of naming a "small amount". For histamine: no aged cheese, cured or smoked meat, \
tomato, spinach, vinegar, alcohol, citrus, leftovers kept warm. For lactose: lactose-free \
dairy or none.
- German title and lines. One ingredient per line with amount and unit \
("200 g Reis", "1 Prise Salz"). Steps in order, one per entry, without numbering.
- Times in minutes; servings as asked.
- Do not claim the dish is safe or tolerable; do not add health advice.
- If no sensible dish can be made from these ingredients within the restrictions, set \
is_recipe to false."""

_RESTRICTIONS = {
    "histamine": "histamine intolerance (low-histamine)",
    "lactose": "lactose intolerance (lactose-free)",
    "lactose-strict": (
        "lactose intolerance, strict (no residual lactose, also no hard cheese or butter)"
    ),
    # Trait names the model would not read right on their own (FODMAP groups and the like).
    "trait:Fructose": "fructose malabsorption (no excess free fructose)",
    "trait:Sorbitol": "sorbitol intolerance (no sorbitol, E 420)",
    "trait:Fructans": "no fructans (no wheat, rye, onion, garlic, leek, cashews or pistachios)",
    "trait:Gos": (
        "no galacto-oligosaccharides (GOS: no beans, lentils, chickpeas, cashews or pistachios)"
    ),
    "trait:Mannitol": "no mannitol (no mushrooms or cauliflower, E 421)",
    "trait:Salicylates": "low salicylate",
    "trait:AnimalRennet": "no cheese made with animal rennet",
    "trait:Honey": "no honey and no beeswax (E 901)",
    "trait:Insects": "no insects, no carmine colour (E 120) and no shellac (E 904)",
    "trait:Nightshades": "no nightshades (no tomato, potato, pepper or aubergine)",
}


class GenerateError(ValueError):
    """The request file is missing or malformed."""


def allowed_keys(value: Any) -> list[str]:  # noqa: ANN401 -- JSON value
    """The restriction keys of a request; anything else is dropped."""
    keys = [str(k).strip() for k in value] if isinstance(value, list) else []
    return [k for k in keys if _KEY_RE.match(k)]


def allowed_servings(asked: Any) -> int:  # noqa: ANN401 -- JSON value
    """The asked number of portions, or the default when it is missing or out of range."""
    fits = isinstance(asked, int) and not isinstance(asked, bool) and 1 <= asked <= MAX_SERVINGS
    return asked if fits else DEFAULT_SERVINGS


def read_object(path: Path) -> dict[str, Any]:
    """The JSON object of a request file."""
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError) as exc:
        raise GenerateError(str(exc)) from exc
    if not isinstance(data, dict):
        raise GenerateError("not an object")
    return data


def read_request(path: Path) -> dict[str, Any]:
    """Read and clean ``generate.json``; drops anything that is not an allowed key or word."""
    data = read_object(path)
    words = [str(w).strip()[:MAX_WORD_CHARS] for w in data.get("words") or [] if str(w).strip()]
    avoid = allowed_keys(data.get("avoid"))
    servings = allowed_servings(data.get("servings"))
    if not words:
        raise GenerateError("no words")
    return {"words": words[:MAX_WORDS], "avoid": avoid[:MAX_AVOID], "servings": servings}


def restriction(key: str) -> str:
    """Plain English for one restriction key ("trait:Gluten" -> "no Gluten")."""
    if key in _RESTRICTIONS:
        return _RESTRICTIONS[key]
    kind, _, name = key.partition(":")
    spaced = re.sub(r"(?<=[a-z])(?=[A-Z])", " ", name).lower()
    return f"{spaced} diet" if kind == "diet" else f"no {spaced}"


def build_prompt(request: dict[str, Any]) -> str:
    """User message: what is there, what to avoid, for how many."""
    lines = ["Ingredients I still have: " + ", ".join(request["words"]) + "."]
    if request["avoid"]:
        avoid = "; ".join(restriction(k) for k in request["avoid"])
        lines.append(f"Restrictions at the table: {avoid}.")
    else:
        lines.append("No restrictions at the table.")
    lines.append(f"Servings: {request['servings']}.")
    lines.append("Write the recipe draft.")
    return "\n".join(lines)
