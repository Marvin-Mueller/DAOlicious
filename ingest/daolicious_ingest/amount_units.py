"""amount_units.py -- Rough grams of an ingredient line for the structural role.

The structural role compares a line's amount with the recipe's total amount
(``structural_role.build_ingredient_signals``). Raw numbers cannot be compared:
"7 dl Bouillon" would count 7 against "300 g Reis" (accuracy audit 2026-12-10). This
module turns an amount and its parsed unit into grams first.

Mass and volume units convert exactly (one millilitre counts as one gram; the role
needs proportions, not nutrition). Spoons, pinches and drops count as the small amounts
they are. Containers and pieces ("1 Dose", "2 Zwiebeln") get one typical weight per
unit, the same for every food except a few frequent count lines far from it (eggs,
garlic): rough, but on the right order of magnitude, which is all the relative amount
needs. Exact per-food weights live in the nutrition table on the C# side and are not
needed here. Water counts as nothing: it carries no load and would only dilute the
share of every real ingredient of a soup.

Pure: no I/O.
"""

from __future__ import annotations

from collections.abc import Iterable

from daolicious_ingest.parse_ingredients import ParsedIngredient

#: Grams per unit, keyed by the canonical unit of ``parse_ingredients._UNIT_PATTERNS``.
GRAMS_PER_UNIT: dict[str, float] = {
    # mass
    "g": 1.0,
    "kg": 1000.0,
    # volume (1 ml ~ 1 g)
    "ml": 1.0,
    "cl": 10.0,
    "dl": 100.0,
    "l": 1000.0,
    # spoons and the very small
    "el": 15.0,
    "tl": 5.0,
    "prise": 0.5,
    "msp": 0.3,
    "tropfen": 0.05,
    "schuss": 10.0,
    # containers and pieces: one typical weight per unit
    "dose": 400.0,
    "packung": 200.0,
    "becher": 180.0,
    "glas": 250.0,
    "flasche": 500.0,
    "tüte": 100.0,
    "beutel": 100.0,
    "tasse": 150.0,
    "rolle": 250.0,
    "kugel": 125.0,
    "kopf": 400.0,
    "knolle": 150.0,
    "stange": 50.0,
    "stück": 100.0,
    "scheibe": 25.0,
    "würfel": 10.0,
    "handvoll": 30.0,
    "bund": 30.0,
    "cm": 5.0,
    "zehe": 5.0,
    "zweig": 2.0,
    "stiel": 2.0,
    "blatt": 2.0,
}

#: A bare count without a unit ("2 Zwiebeln", "4 Eier").
PIECE_GRAMS = 100.0

#: Bare counts of a food far from ``PIECE_GRAMS``: eggs are the most frequent count line.
PIECE_GRAMS_BY_NAME: dict[str, float] = {
    "ei": 60.0,
    "eigelb": 20.0,
    "eiweiss": 35.0,
    "knoblauchzehe": 5.0,
    "knoblauchzehen": 5.0,
}

#: Lines that count as nothing: water carries no load and would only dilute the
#: share of every real ingredient of a soup or stew.
WEIGHTLESS_NAMES: frozenset[str] = frozenset(
    {"wasser", "kaltes wasser", "warmes wasser", "heisses wasser", "eiswasser", "salzwasser"}
)


def line_grams(ingredient: ParsedIngredient) -> float:
    """Rough grams of a parsed line; 0.0 without an amount ("Salz", "etwas Öl") and for water.

    An unknown unit counts like a piece, so a new unit pattern never makes a line
    vanish from the relative amount.
    """
    if not ingredient.amount or ingredient.amount <= 0 or ingredient.name in WEIGHTLESS_NAMES:
        return 0.0
    if ingredient.unit:
        per_unit = GRAMS_PER_UNIT.get(ingredient.unit, PIECE_GRAMS)
    else:
        per_unit = PIECE_GRAMS_BY_NAME.get(ingredient.name, PIECE_GRAMS)
    return ingredient.amount * per_unit


def total_grams(ingredients: Iterable[ParsedIngredient]) -> float:
    """Sum of ``line_grams`` over a recipe; 1.0 when nothing is measurable (no division by 0)."""
    return sum(line_grams(p) for p in ingredients) or 1.0
