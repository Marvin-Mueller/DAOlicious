"""Beers that go by their colour alone: "1 Flasche Helles", "Zwiebeln, 5 dl Dunkles".

Without its noun such a beer reads like an adjective of the food next to it, and the line loses
its gluten, alcohol and histamine. So it is written out as "Helles Bier" before anything else
reads the line.
"""

from __future__ import annotations

import re

from daolicious_ingest.departments import OTHER, department_of
from daolicious_ingest.describing_words import only_describes

_COLOUR = r"(?:hell|dunkl)es"
_LETTER = r"[^\W\d_]"
_JOINER = r"(?:[,/+&]|(?:und|oder|sowie|plus|bis|bzw|beziehungsweise)\b\.?)"
# Behind these words no noun of the same phrase follows: "Helles zum Ablöschen".
_NO_NOUN = (
    r"(?:und|oder|sowie|plus|bis|bzw|beziehungsweise"
    r"|zu[mr]?|fürs?|mit|ohne|nach|à|aus|vo[nm]|in|im)\b"
)
_BEER_RE = re.compile(
    rf"(?<![\w-]){_COLOUR}"
    # A name goes on with a noun ("Helles Sesammus"), so only what cannot be one may follow.
    # A dash needs a space in front: "Helles- oder Dunkles Mehl" shares its noun.
    rf"(?=\s+[-\u2013]\s|\s*(?:$|[;:()!*]|{_JOINER}|{_NO_NOUN}))",
    re.IGNORECASE,
)
# What beer is measured in, right in front of it.
_MEASURE_RE = re.compile(
    r"(?<!\w)(?:flaschen?|fl\.?|dosen?|glas|gläser|büchsen?|krug|krüge|becher|schuss"
    r"|[mdc]?l|(?:milli|dezi|zenti)?liter)\s+$",
    re.IGNORECASE,
)
_NOTE = r"(?:\s*\([^()]*\))"
_NOUN_FOLLOWS = rf"\s*(?!{_NO_NOUN}){_LETTER}"
# As in "Helles (glutenfreies) Mehl".
_NOUN_BEHIND_NOTE_RE = re.compile(rf"{_NOTE}{_NOUN_FOLLOWS}", re.IGNORECASE)
_NEUTER = (
    r"(?:mehl|brot|brötchen|baguette|toast|mus|malz|tahini?|miso|karamell|fleisch|öl|bier|pils)"
)
_DEGREE = (
    r"(?:(?:nicht|zu|sehr|extra|besonders|leicht|eher|etwas|möglichst|ganz|recht|fein|grob)\s+)"
)
# "Helles - dunkles Mehl", "Helles - oder dunkles Mehl" as well.
_SHARED = rf"(?:[-\u2013]\s+{_JOINER}|[-\u2013]\s|{_JOINER})"
# "Helles, feines Mehl", "Helles / Dunkles Brot", "Helles oder Vollkornmehl": an adjective that
# shares its noun. "Helles oder Dunkles" has none, so those are two beers.
_SHARES_A_NOUN_RE = re.compile(
    rf"{_NOTE}?(?:\s*{_SHARED}\s*{_DEGREE}*{_LETTER}+es\b)+{_NOTE}?{_NOUN_FOLLOWS}"
    rf"|{_NOTE}?\s*(?!,){_SHARED}\s*{_LETTER}+-?{_NEUTER}(?!{_LETTER})",
    re.IGNORECASE,
)
# "1 Glas helles, Sesammus": typed small behind a measure it says which kind of the food behind it.
_KIND_OF_NEXT_RE = re.compile(
    rf"\s*,\s*(?:{_LETTER}+es\s+)*{_LETTER}*{_NEUTER}(?!{_LETTER})", re.IGNORECASE
)
# In front of a colour that says which kind of these it is: "Mehl Type 550, helles".
_NEUTER_FRONT_RE = re.compile(
    rf"(?:{_NEUTER}|kakaopulver|ciabatta|gebäck|müsli)(?!{_LETTER})", re.IGNORECASE
)
_COLOURS_BEFORE_RE = re.compile(rf"(?:{_COLOUR}\s*{_JOINER}\s*)+$", re.IGNORECASE)
# "Mehl, aus Dinkel, Dunkles": the food such a part names is no second one.
_SAYS_MORE_RE = re.compile(r"\s*(?:aus|vo[nm]|mit|ohne|für|zu[mr]|nach|à)\b", re.IGNORECASE)
_STARTS_ANEW_RE = re.compile(rf"(?:\d|(?<!{_LETTER}){_JOINER})\s*$", re.IGNORECASE)
_BEHIND_A_FOOD_RE = re.compile(rf"{_LETTER}.*(?:[;(]|{_JOINER})", re.IGNORECASE | re.DOTALL)


def _is_kind_of_front(front: str) -> bool:
    """Whether the food in front is one like flour, so that "helles" behind it says which kind.

    Any number of notes may stand between: "Mehl (Type 550), vom Bäcker, Helles". A word that is
    neither a note nor a known food counts as a note too: read as beer, flour would hold alcohol.
    """
    text = _COLOURS_BEFORE_RE.sub("", front).rpartition(":")[2]
    # The number of a flour is no amount: "Mehl, Type 550 Helles".
    without_brackets = re.sub(rf"{_NOTE}|\btype?\s*\d+", ",", text, flags=re.IGNORECASE)
    *parts, last = re.split(r"[,;(]", without_brackets)
    if last.strip():
        # "Mehl mit Körnern Helles"; never "Brot und Helles" or "Brot, 1 Helles".
        if _STARTS_ANEW_RE.search(last) or not (
            _NEUTER_FRONT_RE.search(last) or only_describes(last)
        ):
            return False
        parts.append(last)
    for part in reversed(parts):
        if _NEUTER_FRONT_RE.search(part):
            return True
        if not _SAYS_MORE_RE.match(part) and department_of(part) != OTHER:
            return False
    return False


def beer_written_out(line: str) -> str:
    """*line* with "Bier" behind each "Helles" and "Dunkles" that is one."""
    has_capitals = line != line.lower()

    def written(match: re.Match[str]) -> str:
        front, behind = line[: match.start()], line[match.end() :]
        is_noun = match[0][0].isupper()
        if _NOUN_BEHIND_NOTE_RE.match(behind):
            is_beer = False
        elif _MEASURE_RE.search(front):
            # "1 Glas helles, cremiges Sesammus". Without capitals "1 flasche helles, mehl" can be
            # a beer after all, and then the list keeps both.
            is_kind = has_capitals and _KIND_OF_NEXT_RE.match(behind)
            is_beer = is_noun or not (is_kind or _SHARES_A_NOUN_RE.match(behind))
        elif _SHARES_A_NOUN_RE.match(behind) or _is_kind_of_front(front):
            is_beer = False
        else:
            # Typed small behind a food ("gemüse, helles") it may as well say which kind.
            is_beer = is_noun or not (has_capitals or _BEHIND_A_FOOD_RE.search(front))
        if not is_beer:
            return match[0]
        # A capital would tell the parser that this line marks its foods with one.
        return f"{match[0]} {'Bier' if has_capitals else 'bier'}"

    return _BEER_RE.sub(written, line)
