"""amount_units.py -- Rough grams of an ingredient line for the structural role.

The structural role compares a line's amount with the recipe's total amount
(``structural_role.build_ingredient_signals``). Raw numbers cannot be compared:
"7 dl Bouillon" would count 7 against "300 g Reis" (accuracy audit). This
module turns an amount and its parsed unit into grams first.

Mass and volume units convert exactly (one millilitre counts as one gram; the role needs
proportions, not nutrition). Spoons, pinches and drops count as the small amounts they
are. Containers and pieces ("1 Dose", "2 Zwiebeln") get one typical weight per unit, the
same for every food except a few frequent lines far from it (eggs, garlic, whole spices,
sachets of baking powder or vanilla sugar) and counted sheets, slices and leaves
(``sheet_weights``): rough, but on the right order of magnitude,
which is all the relative amount needs. Exact per-food weights live in the nutrition
table on the C# side and are not needed here. Water counts as nothing: it carries no
load and would only dilute the share of every real ingredient of a soup.

Pure: no I/O.
"""

from __future__ import annotations

import re
from collections.abc import Iterable

from daolicious_ingest.either_or import is_joined, named_foods
from daolicious_ingest.parse_ingredients import ParsedIngredient
from daolicious_ingest.sheet_weights import (
    LEAF_GRAMS,
    SLICE_GRAMS,
    leaf_grams,
    shaped_piece_grams,
    slice_grams,
)

#: Grams per unit, keyed by the canonical unit of ``amount_and_unit.UNIT_PATTERNS``.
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
    "kistchen": 250.0,  # a punnet of berries or cherry tomatoes
    "schale": 250.0,  # "Schale"/"Schälchen": the same punnet in German wording
    "beutel": 100.0,
    "tasse": 150.0,
    "rolle": 250.0,
    "kugel": 125.0,
    "kopf": 400.0,
    "knolle": 150.0,
    "stange": 50.0,
    "stück": 100.0,
    "scheibe": SLICE_GRAMS,
    "würfel": 10.0,
    "handvoll": 30.0,
    "bund": 30.0,
    "cm": 5.0,
    "zehe": 5.0,
    "schnitz": 15.0,  # a wedge of citrus or apple
    "zweig": 2.0,
    "stiel": 2.0,
    "blatt": LEAF_GRAMS,
}

#: Units that weigh or measure the line itself; every other unit is a typical weight.
MEASURED_UNITS: frozenset[str] = frozenset({"g", "kg", "ml", "cl", "dl", "l"})

#: A bare count without a unit ("2 Zwiebeln", "4 Eier").
PIECE_GRAMS = 100.0

#: Counted foods far from ``PIECE_GRAMS``, keyed by the last word of the name after
#: ``_normalise`` (so "schwarze Pfefferkörner" and "Pfefferkörner" match alike). Eggs are
#: the most frequent count line; whole spices are counted in a braise or mulled wine and
#: must not weigh like a vegetable ("10 Pfefferkörner" is not a kilo).
PIECE_GRAMS_BY_NAME: dict[str, float] = {
    "ei": 60.0,
    "eier": 60.0,
    "eigelb": 20.0,
    "eigelbe": 20.0,
    "eiweiss": 35.0,
    "eiweisse": 35.0,
    "knoblauchzehe": 5.0,
    "knoblauchzehen": 5.0,
    # whole spices: a few grams at most
    "pfefferkorn": 0.1,
    "pfefferkörner": 0.1,
    "gewürznelke": 0.1,
    "gewürznelken": 0.1,
    "nelke": 0.1,
    "nelken": 0.1,
    "lorbeerblatt": 0.2,
    "lorbeerblätter": 0.2,
    "wacholderbeere": 0.2,
    "wacholderbeeren": 0.2,
    "pimentkorn": 0.2,
    "pimentkörner": 0.2,
    "piment": 0.2,
    "sternanis": 1.0,
    "kardamomkapsel": 0.3,
    "kardamomkapseln": 0.3,
    "zimtstange": 3.0,
    "zimtstangen": 3.0,
    "chilischote": 5.0,
    "chilischoten": 5.0,
}

#: A "Päckchen"/"Päckli" of a baking aid or spice is a sachet of a few grams, not a
#: 200 g pack: "1 Päckchen Backpulver" must not outweigh the flour. Matched on the end
#: of the name ("bourbon-vanillezucker").
SACHET_GRAMS = 10.0
SACHET_NAME_ENDINGS: tuple[str, ...] = (
    "backpulver",
    "vanillezucker",
    "vanillinzucker",
    "safran",
    "hefe",
    "natron",
    "gelatine",
    "sahnesteif",
    "rahmhalter",
    "puddingpulver",
    "zitronenschale",
)

#: Lines that count as nothing: water carries no load and would only dilute the
#: share of every real ingredient of a soup or stew. Temperature words in front of
#: it ("heißes Wasser") change nothing.
_WATER_NAMES: frozenset[str] = frozenset({"wasser", "eiswasser", "salzwasser", "mineralwasser"})
_WATER_ADJECTIVES: frozenset[str] = frozenset(
    {
        "kaltes",
        "kalt",
        "eiskaltes",
        "warmes",
        "warm",
        "lauwarmes",
        "lauwarm",
        "heisses",
        "heiss",
        "kochendes",
        "siedendes",
        "abgekochtes",
        "frisches",
    }
)


_SHARED_WATER = re.compile(r"wasser\s+(?:und|&)\s")


def _normalise(name: str) -> str:
    """Lowercase with ß as ss, so Swiss and German spellings look the same."""
    return name.lower().replace("ß", "ss")


def is_weightless(name: str) -> bool:
    """True for water, with or without a temperature word in front."""
    words = _normalise(name).split()
    return (
        bool(words)
        and words[-1] in _WATER_NAMES
        and all(w in _WATER_ADJECTIVES for w in words[:-1])
    )


def _piece_grams(name: str, count: float, default: float) -> float:
    words = _normalise(name).split()
    if not words:
        return default
    by_name = PIECE_GRAMS_BY_NAME.get(_normalise(name), PIECE_GRAMS_BY_NAME.get(words[-1]))
    return by_name or shaped_piece_grams(_normalise(name), count) or default


def _is_sachet(name: str) -> bool:
    words = _normalise(name).split()
    return bool(words) and words[-1].endswith(SACHET_NAME_ENDINGS)


def line_grams(ingredient: ParsedIngredient) -> float:
    """Rough grams of a parsed line; 0.0 without an amount ("Salz", "etwas Öl") and for water.

    An unknown unit counts like a piece, so a new unit pattern never makes a line
    vanish from the relative amount. A counted food with its own weight keeps it with
    or without "Stk." ("4 Eier" and "4 Stk. Eier" weigh the same). The amount in front of
    several foods belongs to the first one ("3 Eier, Salz", "1 l Wasser, Salz").
    """
    if not ingredient.amount or ingredient.amount <= 0:
        return 0.0
    name = ingredient.name
    # "2 dl Wasser und Milch" shares its amount, so there the water does not hide the milk.
    if is_joined(name) and not (_SHARED_WATER.search(ingredient.raw.lower())):
        name = named_foods(name)[0]
    if is_weightless(name):
        return 0.0
    if not ingredient.unit:
        per_unit = _piece_grams(name, ingredient.amount, PIECE_GRAMS)
    elif ingredient.unit == "stück":
        per_unit = _piece_grams(name, ingredient.amount, GRAMS_PER_UNIT["stück"])
    elif ingredient.unit == "packung" and _is_sachet(name):
        per_unit = SACHET_GRAMS
    elif ingredient.unit == "blatt":
        per_unit = leaf_grams(_normalise(name))
    elif ingredient.unit == "scheibe":
        per_unit = slice_grams(_normalise(name))
    else:
        per_unit = GRAMS_PER_UNIT.get(ingredient.unit, PIECE_GRAMS)
    return ingredient.amount * per_unit


def total_grams(ingredients: Iterable[ParsedIngredient]) -> float:
    """Sum of ``line_grams`` over a recipe; 1.0 when nothing is measurable (no division by 0)."""
    return sum(line_grams(p) for p in ingredients) or 1.0
