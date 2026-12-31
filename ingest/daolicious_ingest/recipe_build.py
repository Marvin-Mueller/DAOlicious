"""recipe_build.py -- Turn raw recipe lines into the scorer-ready dict (roles, contexts).

Shared by every path that rates a recipe: link import, batch pipeline, drafts and edits,
re-rating and written variants. Ingest only (ADR 0011); nothing here runs at request time.

Kept roles (``kept_roles``): when a stored recipe is edited, the lines the person did not
touch keep the structural role they were stored with. Otherwise an unrelated edit (title,
times, one other line) would run role detection again and could flip a role set by hand or
by the LLM tie-breaker, and with it Red to Yellow (finding of #405).
"""

from __future__ import annotations

import json
from collections import defaultdict
from collections.abc import Mapping, Sequence, Set
from typing import Any

from daolicious_ingest.amount_units import line_grams, total_grams
from daolicious_ingest.cooking_context import detect_context, eggs_cooked_in_base
from daolicious_ingest.crescents import settle as settle_crescent
from daolicious_ingest.dish_carrier import DishLine, carriers
from daolicious_ingest.heat_state import detect_heat
from daolicious_ingest.llm_role import RecipeContext, RoleClassifier
from daolicious_ingest.mentioned_foods import OWN, mentioned_foods
from daolicious_ingest.parse_ingredients import ParsedIngredient, parse_ingredient
from daolicious_ingest.structural_role import (
    IngredientSignals,
    assign_role,
    build_ingredient_signals,
    clamp_role,
    is_borderline,
    is_optional,
)

WHOLE_EGG = "ei"
"""Canonical name of whole eggs (the parser's name for "Ei", "Eier")."""

KeptRoles = Mapping[str, Sequence[str]]
"""Stored role per exact ingredient line text; a line that occurs twice has two entries."""


def stored_roles(ingredients_json: str | None) -> dict[str, list[str]]:
    """Roles of a stored recipe's lines, keyed by the line text as stored (``raw``).

    Lines without text or role are left out; broken JSON gives no kept roles at all.
    """
    try:
        items = json.loads(ingredients_json or "[]")
    except json.JSONDecodeError:
        return {}
    kept: defaultdict[str, list[str]] = defaultdict(list)
    for item in items if isinstance(items, list) else []:
        if not isinstance(item, dict):
            continue
        raw = str(item.get("raw") or "").strip()
        role = item.get("role")
        if raw and isinstance(role, str) and role:
            kept[raw].append(role)
    return dict(kept)


def _is_defining(line: dict[str, Any]) -> bool:
    return str(line["role"]).lower() == "defining"


def _lift_carriers(
    parsed: Sequence[ParsedIngredient],
    lines: list[dict[str, Any]],
    kept: Set[int],
    judged: Set[int],
) -> None:
    """Make the lines that carry the dish 'defining' (in place).

    ``kept`` lines are weighed but stay as stored; ``judged`` ones, a food the tie-breaker
    settled, are passed over, so that another food can carry the dish.
    """
    candidates = [
        DishLine(
            p.name, line_grams(p), _is_defining(line), is_optional(p.raw) or idx in judged, p.raw
        )
        for idx, (p, line) in enumerate(zip(parsed, lines, strict=True))
    ]
    for idx in carriers(candidates) - kept:
        lines[idx]["role"] = "defining"


def build_recipe_dict(  # noqa: PLR0913 -- what an own recipe or a version keeps
    url: str,
    recipe_id: str,
    raw_recipe: dict[str, Any],
    role_classifier: RoleClassifier | None = None,
    kept_roles: KeptRoles | None = None,
    *,
    title_names_foods: bool = True,
) -> dict[str, Any]:
    """Parse ingredients, assign roles + cooking contexts, build the scorer-ready dict.

    Parameters
    ----------
    url:
        The original recipe URL (used as fallback for source_url).
    recipe_id:
        Pre-computed stable ID (e.g. ``chefkoch-<digits>``).
    raw_recipe:
        Dict as returned by the scrape function (title, source_url,
        ingredients, instructions keys).
    role_classifier:
        Optional LLM tie-breaker (see ``llm_role``). Asked once, only about
        ingredients whose heuristic score is borderline; ``None`` keeps the
        pure heuristic.
    kept_roles:
        Roles of the stored version (``stored_roles``). A line whose text is unchanged
        takes its stored role, in order for repeated lines, and is never sent to the
        tie-breaker. ``None`` (import, re-rating) detects every role afresh.
    title_names_foods:
        False for a text whose title is another's: the version of "Erdnuss-Poulet"
        without peanuts keeps the name (``mentioned_foods``).

    Returns
    -------
    dict[str, Any]
        Recipe dict suitable for passing to the score function.
    """
    raw_ingredient_lines: list[str] = raw_recipe.get("ingredients", [])
    parsed = [parse_ingredient(line) for line in raw_ingredient_lines]
    recipe_title: str = raw_recipe.get("title", "")

    total_amount = total_grams(parsed)
    total_ingredients = len(parsed)

    instructions: list[str] = raw_recipe.get("instructions", [])
    instructions_text = " ".join(instructions).lower() if instructions else ""

    remaining = {raw: list(roles) for raw, roles in (kept_roles or {}).items()}
    # Eggs cooked in the base ("Mulden formen, Eier hineinschlagen") are the dish, however
    # few steps name them: shakshuka without eggs is another dish.
    eggs_are_the_dish = eggs_cooked_in_base(instructions)
    ingredient_dicts: list[dict[str, Any]] = []
    kept_indices: set[int] = set()
    borderline_names: list[str] = []
    borderline_indices: list[int] = []
    borderline_signals: dict[int, IngredientSignals] = {}
    for idx, p in enumerate(parsed):
        cooking_context = detect_context(p.raw, p.name, instructions)
        kept = remaining.get(p.raw.strip())
        if kept:
            role = kept.pop(0)
            kept_indices.add(idx)
        else:
            signals = build_ingredient_signals(
                p,
                idx,
                total_ingredients,
                total_amount,
                recipe_title,
                instructions_text,
                [q.name for q in parsed if q.name],
            )
            role = assign_role(signals)
            if eggs_are_the_dish and p.name == WHOLE_EGG and not signals.optional:
                role = "defining"
            elif p.name and is_borderline(signals):
                borderline_indices.append(idx)
                borderline_signals[idx] = signals
                if p.name not in borderline_names:
                    borderline_names.append(p.name)
        # The name stays as the recipe says it, or its steps and links no longer find the line.
        settled = settle_crescent(p, recipe_title, instructions)
        ingredient_dicts.append(
            {
                "raw": p.raw,
                "canonical_name": p.name,
                "amount": p.amount,
                "unit": p.unit,
                "role": role,
                "context": cooking_context,
                "heat": detect_heat(p.raw, p.name, cooking_context, instructions),
            }
            | ({"rated_as": settled} if settled else {})
        )

    # The food the dish is built on carries it even when title and steps do not name it. Kept
    # roles stand; a borderline line stays borderline, so the tie-breaker may still disagree.
    _lift_carriers(parsed, ingredient_dicts, kept_indices, frozenset())

    if role_classifier is not None and borderline_names:
        context = RecipeContext(
            title=recipe_title,
            ingredient_lines=raw_ingredient_lines,
            instructions=instructions,
        )
        llm_roles = role_classifier.classify(context, borderline_names)
        # Only the borderline lines change; a second, clear-cut line with the
        # same ingredient (e.g. butter for the pan) keeps its heuristic role.
        judged = [idx for idx in borderline_indices if llm_roles.get(parsed[idx].name) is not None]
        for idx in judged:
            role = clamp_role(llm_roles[parsed[idx].name], borderline_signals[idx])
            ingredient_dicts[idx]["role"] = role
        # Its answers may leave the dish without any 'defining' line; then the next food counts.
        if not any(_is_defining(line) for line in ingredient_dicts):
            # An answer is about the food, so its other lines are passed over as well.
            names = {parsed[idx].name for idx in judged}
            same_food = frozenset(idx for idx, p in enumerate(parsed) if p.name in names)
            _lift_carriers(parsed, ingredient_dicts, kept_indices, same_food)

    return {
        "id": recipe_id,
        "title": recipe_title,
        "source_url": raw_recipe.get("source_url", url),
        "ingredients": ingredient_dicts,
        "instructions": instructions,
        "mentions": mentioned_foods(
            recipe_title,
            raw_ingredient_lines,
            instructions,
            with_title=title_names_foods,
            own=raw_recipe.get("source_url", url) == OWN,
        ),
        # Preparation times (minutes) carried through from the scraper; absent
        # values stay None.  See scrape_chefkoch.extract_preparation_times.
        "prep_time_minutes": raw_recipe.get("prep_time_minutes"),
        "cook_time_minutes": raw_recipe.get("cook_time_minutes"),
        "rest_time_minutes": raw_recipe.get("rest_time_minutes"),
        "total_time_minutes": raw_recipe.get("total_time_minutes"),
        # Portions the amounts are for (servings.py); None = unknown, no scaling.
        "servings": raw_recipe.get("servings"),
        # Source image URL; the actual download happens in import_url.
        "image_url": raw_recipe.get("image_url"),
        # The portal's own categories ("Geflügel"): the scorer settles a generic cut's
        # species from them when the title names none (TraitMatcher.SpeciesOfRecipe).
        "source_categories": [str(c) for c in raw_recipe.get("source_categories") or []],
    }
