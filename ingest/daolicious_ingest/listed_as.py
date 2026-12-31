"""listed_as.py -- Lines that stand for a food a step calls by another word of its family.

"Gemüsebouillon" in the list is the "Gemüsebrühe" of the step, and gluten-free noodles of a shape
nobody listed here are its "Nudeln". Without these the step would bring a second food that a
person cannot leave out (ADR 0097).
"""

from __future__ import annotations

import re
from collections.abc import Sequence, Set

from daolicious_ingest.departments import OTHER, department_of, normalize
from daolicious_ingest.mentioned_words import WORD_RE
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.step_foods import names_food

#: Broth, stock, cube and powder are one food; what it is cooked of stands in front.
_BROTH_RE = re.compile(
    r"^(?P<of>\w*?)(?:(?:brueh|bouillon|suppen)(?:wuerfel|pulver|paste|konzentrat)|bruehe|bouillon|fond)"
    r"(?:n|s)?$"
)
_OF = (
    (re.compile(r"^(?:huehner|huhn|gefluegel|poulet|haehnchen)$"), "poultry"),
    (re.compile(r"^(?:rinds?|rinder|fleisch|kalbs?|ochsen)$"), "beef"),
    # Says how it is sold, not what it is cooked of.
    (re.compile(r"^(?:|instant|klar)$"), ""),
)
_PLANTS = "gemuese"
GENERAL_NOODLES = frozenset({"nudel", "nudeln", "pasta", "teigware", "teigwaren"})
_FREE_RE = re.compile(r"glutenfrei", re.IGNORECASE)


def _broth_of(word: str) -> str | None:
    """What the broth *word* is cooked of, "" where it does not say; None for no broth."""
    broth = _BROTH_RE.match(word)
    if broth is None:
        return None
    return next((of for names, of in _OF if names.match(broth["of"])), broth["of"])


def is_broth_of_list(word: str, listed: Set[str]) -> bool:
    """Whether a listed broth is the one a step calls *word*. One of another animal is not, and a
    list that names none covers the vegetables of the step but not its chicken."""
    of = _broth_of(word)
    if of is None:
        return False
    others = {_broth_of(other) for other in listed} - {None}
    if not of:
        return bool(others)
    return of in others or (of == _PLANTS and "" in others)


def has_free_noodles(lines: Sequence[str]) -> bool:
    """Whether a line marked gluten-free names nothing the knowledge data has: with "glutenfreie
    Spirelli" in the list, the "Nudeln" of the steps are these. Unmarked, the same line leaves the
    warning to the step, because nothing else brings it."""
    for line in lines:
        if not _FREE_RE.search(line):
            continue
        name = parse_ingredient(line).name
        words = [word for word in WORD_RE.findall(name) if not _FREE_RE.search(word)]
        if (
            words
            and department_of(name) == OTHER
            and not any(names_food(normalize(word)) for word in words)
        ):
            return True
    return False
