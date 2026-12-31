"""recipe_sketch.py -- What a recipe holds, as far as it was read, for whoever waits for it.

The page of an import shows it while the recipe is still being rated (``ImportSketch.cs``): each
food as its small picture (``ingredient_icons``) with its name, or as its name alone when no
picture fits. Nothing here is stored or rated.
"""

from __future__ import annotations

import json
import re
from typing import Any

from daolicious_ingest.ingredient_icons import icon_of
from daolicious_ingest.parse_ingredients import parse_ingredient

_MAX_LINES = 60
_MAX_CHARS = 200
_MAX_STEP_CHARS = 400  # the page shows the first lines of a step


def sketch(recipe: dict[str, Any]) -> dict[str, Any]:
    """Title, ingredient lines, foods, minutes, servings and steps of a read page or draft."""
    lines = [str(line)[:_MAX_CHARS] for line in (recipe.get("ingredients") or [])[:_MAX_LINES]]
    steps = recipe.get("instructions") or []
    return {
        "title": str(recipe.get("title") or "")[:_MAX_CHARS],
        "ingredients": lines,
        "foods": [_food(line) for line in lines],
        "minutes": recipe.get("total_time_minutes"),
        "servings": recipe.get("servings"),
        "steps": [str(step)[:_MAX_STEP_CHARS] for step in steps[:_MAX_LINES]],
    }


def print_found(recipe: dict[str, Any]) -> None:
    """Print the recipe before it is rated, so whoever waits in the web app sees it already.

    Format: ``Found: {json of sketch}`` (``ImportSketch.cs``).
    """
    print("Found: " + json.dumps(sketch(recipe)), flush=True)


def _food(line: str) -> dict[str, str | None]:
    name = parse_ingredient(line).name
    # As the page writes it: the parser's own name is in lower case and singular.
    found = re.search(re.escape(name) + r"\w*", line, re.IGNORECASE) if name else None
    written = found[0] if found else name or line
    return {"name": written[:1].upper() + written[1:], "icon": icon_of(name, line)}
