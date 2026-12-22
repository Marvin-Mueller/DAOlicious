"""homemade_yield.py -- How much a homemade recipe makes in g or ml, read from its own text.

A line "100 ml Gemüsebouillon" takes a share of the homemade batch (ADR 0073, point 3). The
share is known only when the recipe says what it makes: in its title ("Bouillon (1,5 Liter)")
or in a step ("Ergibt ca. 1,5 Liter."). Nothing is estimated from the ingredient lines, and a
text that names two different amounts gives none: the amount class then stays unknown, which
counts in full.

A batch read too large makes a dose look smaller than it is, so every doubt means "none": an
amount of something else ("aus 5 kg Tomaten", "500 g Pasta"), or a number that is only part of
one ("1/2 Liter").
"""

from __future__ import annotations

import re
from collections.abc import Iterator, Sequence

_AMOUNT = (
    # A range counts by its first number: a smaller batch means a larger share, the safe side.
    r"(?P<n>\d+(?:[.,]\d+)?)(?:\s*(?:-|\u2013|bis|to)\s*\d+(?:[.,]\d+)?)?\s*"
    r"(?P<u>ml|cl|dl|l|liters?|litres?|litros?|g|gramm?|kg|kilo)\b"
    r"(?!\s*\(?\s*(?:pro|je|per|por)\b)"
    # What the amount is of. Missing before a dash or a sign: not the batch, but still an amount
    # that :func:`_only` weighs against the others.
    r"(?=(?P<rest>\s*(?:$|[.,;:!()\n]|[^\W\d_][\w-]*))?)"
)
_IN_TITLE = re.compile(_AMOUNT, re.IGNORECASE)
_IN_STEP = re.compile(
    r"\b(?:ergibt|ergeben|makes|yields|rinde)\b[\s:]*"
    r"(?:(?:ca|etwa|rund|ungefähr|about|around|unos|aprox)\b\.?\s*)?" + _AMOUNT,
    re.IGNORECASE,
)
_NOT_THE_BATCH = re.compile(
    # An amount of what goes in or what it is for, or the rest of a number, fraction or range,
    # also one with a unit on both sides ("500 Milliliter bis 1 Liter").
    r"\b(?:aus|mit|für|von|zu|from|with|for|of|con|para|de)\b"
    r"|[\d½¼¾⅓⅔]\s*(?:[-\u2013/.,'\u2019]|bis|to)?\s*$|/\s*$"
    r"|\d\s*[^\W\d_]+\.?\s*(?:[-\u2013\u2014]|bis|to|oder|or)\s*$",
    re.IGNORECASE,
)
_THOUSANDS = re.compile(r"[1-9]\d*[.,]\d{3}")
""" "1.500 ml" is 1500 ml or 1.5 ml, depending on who wrote it."""

_UNITS = {"liter": "l", "litre": "l", "litro": "l", "gramm": "g", "gram": "g", "kilo": "kg"}

_BASE = {"ml": 1.0, "cl": 10.0, "dl": 100.0, "l": 1000.0, "g": 1.0, "kg": 1000.0}

_Found = Iterator[tuple[re.Match[str], bool]]
"""Amounts of a text, each with whether it is clearly the batch."""


def read_yield(title: str, steps: Sequence[str]) -> tuple[float, str] | None:
    """What the recipe makes as (amount, unit): the title's amount, else the steps' one."""
    return _only(_title_amounts(title)) or _only(_step_amounts(title, steps))


def _title_amounts(title: str) -> _Found:
    for match in _IN_TITLE.finditer(title):
        yield match, _word(match) == "" and not _NOT_THE_BATCH.search(title[: match.start()])


def _step_amounts(title: str, steps: Sequence[str]) -> _Found:
    named = set(re.findall(r"\w+", title.casefold()))
    for step in steps:
        for match in _IN_STEP.finditer(step):
            yield match, (word := _word(match)) == "" or word in named


def _word(match: re.Match[str]) -> str | None:
    """The word right after the amount ("500 g Pasta"), empty when it stands alone, else None."""
    if match["rest"] is None:
        return None
    rest: str = match["rest"].strip().casefold()
    return rest if rest[:1].isalpha() else ""


def _only(amounts: _Found) -> tuple[float, str] | None:
    """The batch, when one amount clearly is it and the text names no other."""
    batch: tuple[float, str] | None = None
    different: set[tuple[float, bool]] = set()
    for match, is_batch in amounts:
        if _THOUSANDS.fullmatch(match["n"]):
            return None
        amount = float(match["n"].replace(",", "."))
        name = match["u"].lower()
        unit = _UNITS.get(name.removesuffix("s"), name)
        different.add((round(amount * _BASE[unit], 3), unit in {"g", "kg"}))
        if is_batch and amount > 0:
            batch = (amount, unit)
    return batch if len(different) == 1 else None
