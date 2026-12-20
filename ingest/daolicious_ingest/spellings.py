"""Spellings of one food folded onto the form the knowledge base knows."""

import re

# Every spelling shares its alias and swaps: "Nori-Blätter" and "Nori Blätter" are
# "noriblätter", the cabbage "Pack Choi" is "pak choi".
_SPELLINGS: list[tuple[re.Pattern[str], str]] = [
    (re.compile(r"^nori[-\s]*bl(?:ä|ae)tter\b"), "noriblätter"),
    (re.compile(r"^nori[-\s]*blatt\b"), "noriblatt"),
    (re.compile(r"^pa(?:c?ks?)[-\s]*cho[iy]\b"), "pak choi"),
]

# A colour written after a one-word noun, inflected to fit it: "Pfeffer, weißer". White and
# black pepper are different entries, so the colour moves in front instead of being dropped.
_COLOUR_AFTER_RE = re.compile(
    r"^([^\W\d_][\w-]*)\s*,\s*((?:wei(?:ß|ss)|schwarz|bunt|gr(?:ü|ue)n|rot)er)(?=\s*(?:,|$))",
    re.IGNORECASE,
)


def colour_in_front(text: str) -> str:
    """Move an inflected colour from after the noun in front of it ("weißer Pfeffer")."""
    return _COLOUR_AFTER_RE.sub(r"\2 \1", text)


def fold_spelling(name: str) -> str:
    """Fold a known spelling at the start of ``name``; the rest of the name stays.

    Prefix folds, so "nori blätter geröstet" keeps its tail and still meets the alias.
    """
    for pattern, canonical in _SPELLINGS:
        if pattern.match(name):
            return pattern.sub(canonical, name, count=1)
    return name
