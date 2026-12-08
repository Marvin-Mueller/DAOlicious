"""product_doses.py -- Grams per serving of a product's label lines, pure (wish 13d, ADR 0032).

A product line has no amount like a recipe line. What the label does give is enough for an
upper bound (ADR 0032, item 5):

  - EU labels list ingredients in descending order of weight, so an ingredient without a
    printed share has at most the smallest share printed before it ("Haferflocken 70 %,
    Honig 3 %, Salz": salt is at most 3 %). Ingredients under 2 % may follow in any order
    (Reg. (EU) 1169/2011, Annex VII Part A, point 2), so the bound is never below 2 %
    ("Haferflocken 70 %, Salz 0,5 %, Honig": honey is at most 2 %, not 0.5 %).
  - An ingredient inside a compound's brackets has at most the compound's share; its own
    printed percentage may be a share of the compound, so it is not used.
  - With the serving size in grams, the bound gives grams of the ingredient per serving.

The scorer then classes these grams with the same dose rule as recipe lines
(``TraitDoseRule``), with one serving. Nothing turns small by guessing: a line before the
first printed share, or a product without a serving size in grams, has no amount and stays
``unknown``. Open Food Facts' estimated percentages are never used.
"""

from __future__ import annotations

import math
import re
from collections.abc import Sequence
from typing import TYPE_CHECKING, Any

if TYPE_CHECKING:
    from daolicious_ingest.products import ProductLine

# "30 g", "1 Riegel (25 g)", "2,5 g": the grams in the serving text. Millilitres are not
# grams, so a drink without a weight stays unknown.
_SERVING_GRAMS = re.compile(r"(\d+(?:[.,]\d+)?)\s*g\b", re.IGNORECASE)
# The total in brackets: "2 Riegel à 12,5 g (25 g)".
_BRACKET_GRAMS = re.compile(r"\(\s*(\d+(?:[.,]\d+)?)\s*g\s*\)", re.IGNORECASE)
# A weight per piece: "3 Scheiben à 10 g", "2 x 15 g", "je 20 g". Its grams are not the serving.
_PER_PIECE = re.compile(r"(?:\bà\b|\ba\s+\d|\bje\b|\bpro\s+st|\d\s*[x\u00d7]\s*\d)", re.IGNORECASE)

#: EU labels may list ingredients under 2 % in any order (Reg. 1169/2011, Annex VII A.2).
ANY_ORDER_BELOW = 2.0


def serving_grams(product: dict[str, Any]) -> float | None:
    """Grams of one serving as the producer gives it, or None when it is not in grams.

    ``serving_quantity`` counts only with the unit ``g`` (Open Food Facts also stores ml
    there); otherwise the grams are read from the printed ``serving_size`` text. A text with a
    weight per piece ("3 Scheiben à 10 g") counts only with its total in brackets ("(30 g)");
    without one the serving is unknown, also when ``serving_quantity`` was read from it.
    Otherwise the largest gram value of the text is the serving: a bound too high is safe, one
    too low is not.
    """
    text = product.get("serving_size")
    text = text if isinstance(text, str) else ""
    if _PER_PIECE.search(text):
        totals = [_positive(m.replace(",", ".")) for m in _BRACKET_GRAMS.findall(text)]
        return max((t for t in totals if t is not None), default=None)
    quantity = product.get("serving_quantity")
    unit = str(product.get("serving_quantity_unit") or "").strip().lower()
    if unit == "g":
        grams = _positive(quantity)
        if grams is not None:
            return grams
    values = [_positive(m.replace(",", ".")) for m in _SERVING_GRAMS.findall(text)]
    return max((v for v in values if v is not None), default=None)


def share_bounds(lines: Sequence[ProductLine]) -> list[float | None]:
    """Upper bound of each line's share of the product in percent, in label order.

    None where the label gives no bound (a top-level line before the first printed share).
    An unprinted line is bounded by the smallest printed share before it, but never below 2 %
    (lines under 2 % may come in any order).
    """
    bounds: list[float | None] = []
    smallest: float | None = None
    parent: float | None = None
    for line in lines:
        if line.nested:
            bounds.append(parent)
            continue
        if line.percent is not None:
            smallest = line.percent if smallest is None else min(smallest, line.percent)
            parent = line.percent
        else:
            parent = None if smallest is None else max(smallest, ANY_ORDER_BELOW)
        bounds.append(parent)
    return bounds


def grams_per_serving(lines: Sequence[ProductLine], serving: float | None) -> list[float | None]:
    """Grams of each line per serving (upper bound), or None where it cannot be known."""
    if serving is None:
        return [None] * len(lines)
    return [
        None if bound is None else round(serving * bound / 100, 3) for bound in share_bounds(lines)
    ]


def _positive(value: object) -> float | None:
    try:
        number = float(value)  # type: ignore[arg-type]
    except (TypeError, ValueError):
        return None
    return number if math.isfinite(number) and number > 0 else None
