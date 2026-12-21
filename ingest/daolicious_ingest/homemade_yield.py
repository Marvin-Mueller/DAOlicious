"""homemade_yield.py -- How much a homemade recipe makes in g or ml, read from its own text.

A line "100 ml Gemüsebouillon" takes a share of the homemade batch (ADR 0073, point 3). The
share is known only when the recipe says what it makes: in its title ("Bouillon (1,5 Liter)")
or in a step ("Ergibt ca. 1,5 Liter."). Nothing is estimated from the ingredient lines, and a
text that names two different amounts gives none: the amount class then stays unknown, which
counts in full.
"""

from __future__ import annotations

import re
from collections.abc import Iterable, Sequence

_AMOUNT = (
    # A range counts by its first number: a smaller batch means a larger share, the safe side.
    r"(?P<n>\d+(?:[.,]\d+)?)(?:\s*(?:-|\u2013|bis|to)\s*\d+(?:[.,]\d+)?)?\s*"
    r"(?P<u>ml|cl|dl|l|liters?|litres?|litros?|g|gramm?|kg|kilo)\b"
    r"(?!\s*(?:pro|je|per|por)\b)"
)
_IN_TITLE = re.compile(_AMOUNT, re.IGNORECASE)
_IN_STEP = re.compile(
    r"\b(?:ergibt|ergeben|reicht für|makes|yields|rinde)\b[\s:]*"
    r"(?:(?:ca|etwa|rund|ungefähr|about|around|unos|aprox)\b\.?\s*)?" + _AMOUNT,
    re.IGNORECASE,
)

_UNITS = {"liter": "l", "litre": "l", "litro": "l", "gramm": "g", "gram": "g", "kilo": "kg"}

_BASE = {"ml": 1.0, "cl": 10.0, "dl": 100.0, "l": 1000.0, "g": 1.0, "kg": 1000.0}


def read_yield(title: str, steps: Sequence[str]) -> tuple[float, str] | None:
    """What the recipe makes as (amount, unit): the title's amount, else the steps' one."""
    return _only(_IN_TITLE.finditer(title)) or _only(
        match for step in steps for match in _IN_STEP.finditer(step)
    )


def _only(matches: Iterable[re.Match[str]]) -> tuple[float, str] | None:
    found: dict[tuple[float, bool], tuple[float, str]] = {}
    for match in matches:
        amount = float(match["n"].replace(",", "."))
        name = match["u"].lower()
        unit = _UNITS.get(name.removesuffix("s"), name)
        if amount > 0:
            found[(round(amount * _BASE[unit], 3), unit in {"g", "kg"})] = (amount, unit)
    return next(iter(found.values())) if len(found) == 1 else None
