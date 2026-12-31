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
    r"^(?P<of>\w*?)(?:(?:bruehen?|brueh|bouillon|suppen)(?:wuerfel|pulver|paste|konzentrat)"
    r"|bruehe|bouillon|fond)(?:n|s)?$"
)
#: The Austrian word for a broth. Only of these, and only in the list: other soups are dishes.
_SOUP_RE = re.compile(r"^(?P<of>rinds?|rinder|huehner|gemuese)suppen?$")
_HYPHENED_RE = re.compile(r"([^\W\d_]+)-(Bouillon|Brühe|Fond)\b", re.IGNORECASE)
_OF = (
    (re.compile(r"^(?:huehner|huhn|gefluegel|poulet|haehnchen)$"), "poultry"),
    (re.compile(r"^(?:rinds?|rinder|fleisch|kalbs?|ochsen)$"), "beef"),
    # Says how it is sold, not what it is cooked of.
    (re.compile(r"^(?:|instant|klar)$"), ""),
)
_PLANTS = "gemuese"
GENERAL_NOODLES = frozenset({"nudel", "nudeln", "pasta", "teigware", "teigwaren"})
_FREE_RE = re.compile(r"glutenfrei", re.IGNORECASE)
#: Last words that say what else an unknown line is.
_NO_NOODLES_RE = re.compile(
    r"(?:mischung|mix|wuerze|gewuerz|sauce|sosse|sose|binder|bindemittel|staerke|teig|boden|pulver)n?$"
)
#: Nobody measures noodles with these.
_SMALL_UNITS = frozenset({"el", "tl", "prise", "prisen", "msp", "messerspitze", "messerspitzen"})


def _broth_of(word: str) -> str | None:
    """What the broth *word* is cooked of, "" where it does not say; None for no broth."""
    broth = _BROTH_RE.match(word)
    if broth is None:
        return None
    return _cooked_of(broth["of"])


def _cooked_of(word: str) -> str:
    return next((of for names, of in _OF if names.match(word)), word)


def _listed_broth_of(word: str) -> str | None:
    soup = _SOUP_RE.match(word)
    return _cooked_of(soup["of"]) if soup else _broth_of(word)


def join_hyphened_broths(line: str) -> str:
    """ "Hühner-Bouillon" also as the one word it is, without its bare second half, which would
    read as any broth. The first half stays for a step that writes the hyphen too."""
    return _HYPHENED_RE.sub(lambda broth: f"{broth[1]} {broth[1]}{broth[2].lower()}", line)


def is_broth_of_list(word: str, listed: Set[str]) -> bool:
    """Whether a listed broth is the one a step calls *word*. One of another animal is not, and a
    list that names none covers the vegetables of the step but not its chicken."""
    of = _broth_of(word)
    if of is None:
        return False
    others = {_listed_broth_of(other) for other in listed} - {None}
    if not of:
        return bool(others)
    return of in others or (of == _PLANTS and "" in others)


def has_free_noodles(lines: Sequence[str]) -> bool:
    """Whether a line marked gluten-free names nothing the knowledge data has: with "glutenfreie
    Spirelli" in the list, the "Nudeln" of the steps are these. Unmarked, the same line leaves the
    warning to the step, because nothing else brings it. A mix, a sauce or a spoonful is no noodle,
    whatever it is: there the mention stays."""
    for line in lines:
        if not _FREE_RE.search(line):
            continue
        parsed = parse_ingredient(line)
        name = parsed.name
        words = [word for word in WORD_RE.findall(name) if not _FREE_RE.search(word)]
        if (
            words
            and (parsed.unit or "").rstrip(".").lower() not in _SMALL_UNITS
            and not _NO_NOODLES_RE.search(normalize(words[-1]))
            and department_of(name) == OTHER
            and not any(names_food(normalize(word)) for word in words)
        ):
            return True
    return False
