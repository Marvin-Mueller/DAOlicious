"""Which word joins a food behind an "ohne X": "Brot ohne Hefe + Lachs" holds the salmon.

The knowledge base reads an exclusion on through every "und", so "ohne Hefe und Lachs" leaves
the salmon out too, while a "mit" ends it. A plus, a "sowie" or an amount of its own names one
more food, so there the joining word is written as "mit".
"""

from __future__ import annotations

import re

AND = " und "
COMMA = ", "
_WITH = " mit "
_ONE_MORE = frozenset({"+", "plus", "sowie", ","})
_BRACKET_RE = re.compile(r"\([^()]*\)")
_OPEN_RE = re.compile(r"\bohne\s+(?:(?!\bmit\b)[^,;])+$", re.IGNORECASE)


def is_and(joiner: str) -> bool:
    """Whether *joiner* is a written "und" or "&"."""
    return joiner.strip().lower() in {"und", "&"}


def join_word(front: str, joiner: str, *, has_amount: bool) -> str:
    """The word between *front* and the next food, which had an amount of its own or not.

    A short "u." may go on with the exclusion ("ohne Ei u. Milch"), so it stays as written there,
    where the knowledge base neither adds the food nor calls the line milder.
    """
    while (plain := _BRACKET_RE.sub("", front)) != front:  # brackets inside brackets too
        front = plain
    is_open = _OPEN_RE.search(front) is not None
    if is_open and (has_amount or joiner.strip().lower() in _ONE_MORE):
        return _WITH
    return joiner if is_open or is_and(joiner) else AND
