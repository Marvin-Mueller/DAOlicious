"""Rarer joining words in the words the rating splits at: "samt" is "mit", "ersatzweise" is "oder".

The knowledge base takes a name apart at "und", "mit" and "oder". Joined by any other word the
line was one unknown name, rated by its last food alone: "Tomaten samt Butter" was butter.
"""

from __future__ import annotations

import re
from collections.abc import Callable

from daolicious_ingest.amount_and_unit import take_amount
from daolicious_ingest.describing_words import only_describes
from daolicious_ingest.either_or import STATE_WORDS
from daolicious_ingest.joining_patterns import COMMA_RE
from daolicious_ingest.joining_words import is_size
from daolicious_ingest.open_exclusions import is_open

# Behind a food or its bracket only: behind a comma the list reading knows these words, and at
# the start of a line they join nothing.
_BEHIND_FOOD = r"(?<=[^\s,;:/+&(-])\s+"
_INCLUDING_RE = re.compile(
    rf"{_BEHIND_FOOD}(?:(?:mit)?samt|nebst|in[kc]l\.?|in[kc]lusive|einschl\.?|einschlie(?:ß|ss)lich"
    r"|zzgl\.?|zuz(?:ü|ue)glich)\s+(?=\S)",
    re.IGNORECASE,
)
_CHOICE = r"(?:ersatzweise|alternativ|wahlweise|notfalls|stattdessen|respektive|resp\.?)"
_CHOICE_RE = re.compile(rf"{_BEHIND_FOOD}{_CHOICE}(?:\s*:)?\s+(?:auch\s+)?(?=\S)", re.IGNORECASE)
# "oder alternativ Butter" and "und wahlweise Butter" are joined already.
_JOINED_ALREADY_RE = re.compile(
    r"(?:^|\s)(?:und|oder|u\.|od\.|bzw\.?|beziehungsweise|mit|ohne|sowie|plus|auch)$", re.IGNORECASE
)
# "Käse wahlweise ohne Speck" says of the cheese what the line as written is read for.
_NO_CHOICE_OF_FOOD_RE = re.compile(r"(?:ohne|nach)\s", re.IGNORECASE)
_SAID_OF_THE_FOOD_RE = re.compile(r"(?:mit|in|im|aus|vo[nm]|am)\s", re.IGNORECASE)
# "Nudeln wahlweise aus Reismehl" offers another food. Without the word that says so the line would
# hold that one for sure, so only what cannot make it milder is read as done.
_MADE_OF_RE = re.compile(r"(?:aus|vo[nm]|am)\s", re.IGNORECASE)
_PACK_RE = re.compile(
    r"\b(?:dosen?|b(?:ü|ue)chsen?|konserven?|gl(?:a|ä|ae)s(?:er|ern|chen)?|tuben?)\b", re.IGNORECASE
)
_FREE_FROM_RE = re.compile(
    r"frei(?:e[mnrs]?)?\b|\bohne\b|vegan|vegetari|veggie|pflanzlich", re.IGNORECASE
)
_WRITTEN_CHOICE_RE = re.compile(
    r"(?<=[^\W\d])\s*/\s*(?=[^\W\d])|\s+(?:bzw\.?|beziehungsweise)\s+", re.IGNORECASE
)
_SHARE_RE = re.compile(r"\s*(?:%|prozent)", re.IGNORECASE)
_NOTE_BEHIND_RE = re.compile(r"[,;(]")
_BRACKET_RE = re.compile(r"\([^()]*\)")
_SEGMENT_RE = re.compile(rf"({COMMA_RE.pattern}|[()])")
# Where the food in front of the word can start: "Reis und 100 g wahlweise Butter" has none there.
_PIECE_START_RE = re.compile(
    r"[+&/]|\b(?:und|oder|u\.|od\.|bzw\.?|mit|ohne|sowie|plus)\s"
    r"|\b(?:in|im|aus|auf|für)\s+(?=\d)",
    re.IGNORECASE,
)
_NEXT_FOOD_RE = re.compile(r"\s+(?:und|oder|mit)\s+|/", re.IGNORECASE)
_BENT_RE = re.compile(r"e[mnrs]?$", re.IGNORECASE)


def with_plain_joiners(text: str, read_choice: Callable[[str], str | None]) -> str:
    """*text* with "mit" for "samt" and its like, and "oder" for "ersatzweise" and its like.

    *read_choice* names a choice written "A/B" or "A bzw. B", or gives None when it reads none.
    """
    return _joined(_choices(_with_included(text)), read_choice)


def _with_included(text: str) -> str:
    written, start = "", 0
    for match in _INCLUDING_RE.finditer(text):
        front = written + text[start : match.start()]
        if _joins(front):
            word = _including(front, text[match.end() :])
            written, start = f"{front} {word} ", match.end()
    return written + text[start:]


def _including(front: str, behind: str) -> str:
    in_list = COMMA_RE.search(front) is not None
    if is_open(front):  # an "und" would go on with what "ohne X" leaves out
        return "samt" if in_list else "mit"
    # Only behind "und" does a food lose an amount of its own ("40 % Rum" has a strength and no
    # amount), and "Zitrone, gehackt mit Sahne" is read as a note on the lemon alone.
    amount, _, rest = take_amount(behind)
    has_amount = amount is not None and not _SHARE_RE.match(rest)
    return "und" if in_list or has_amount else "mit"


def _choices(text: str) -> list[str]:
    """The sides of *text* around each word that offers another food; one side when none does."""
    sides, start = [""], 0
    for match in _CHOICE_RE.finditer(text):
        sides[-1] += text[start : match.start()]
        start = match.end()
        behind = text[start:]
        if not _joins(" oder ".join(sides)) or _says_how(behind):
            sides[-1] += match.group(0)
        elif not _SAID_OF_THE_FOOD_RE.match(behind):
            sides.append("")
        elif _is_done(sides[-1], behind):
            sides[-1] += " "
        else:
            sides[-1] += match.group(0)
    sides[-1] += text[start:]
    return sides


def _joins(front: str) -> bool:
    """Whether a food stands right in front of the word, outside a bracket and not joined yet."""
    if front.count("(") > front.count(")") or _JOINED_ALREADY_RE.search(front):
        return False
    piece = _PIECE_START_RE.split(_BRACKET_RE.sub("", front))[-1]
    amount, _, food = take_amount(piece.strip())
    # In a line typed without capitals "1 dose" is a unit all the same.
    is_unit = amount is not None and not take_amount(f"1 {food.capitalize()}")[2]
    return bool(food) and not is_unit


def _is_done(front: str, behind: str) -> bool:
    """Whether "wahlweise mit Butter", "wahlweise aus der Dose" can be rated as if it is done."""
    made_of = _MADE_OF_RE.match(behind) and not _PACK_RE.search(behind)
    offers_more = _FREE_FROM_RE.search(behind) or _WRITTEN_CHOICE_RE.search(behind)
    return not (made_of or offers_more or COMMA_RE.search(front))


def _says_how(behind: str) -> bool:
    """Whether *behind* starts with what the food in front may be, not with another food.

    "Butter wahlweise vegan" is one food, and what it may be is read from the line as written.
    """
    if _NO_CHOICE_OF_FOOD_RE.match(behind):
        return True
    other = _NOTE_BEHIND_RE.split(behind)[0].strip()
    first = _NEXT_FOOD_RE.split(other)[0]
    # "gekocht oder Tofu" describes the food in front, "rote oder gelbe Paprika" the one behind.
    return _names_no_food(other) or (_names_no_food(first) and not _BENT_RE.search(first))


def _names_no_food(text: str) -> bool:
    return only_describes(text) or is_size(text) or text.lower() in STATE_WORDS


def _joined(sides: list[str], read_choice: Callable[[str], str | None]) -> str:
    """The *sides* as one choice, together with those written "A/B" or "A bzw. B" inside them."""
    as_oder = " oder ".join(sides)
    if len(sides) == 1 or not _WRITTEN_CHOICE_RE.search(as_oder):
        return as_oder
    # A slash is only read together with others of its kind, and only in some choices.
    as_written = " bzw. ".join(sides)
    if not _SEGMENT_RE.search(as_written) and read_choice(take_amount(as_written)[2]):
        return as_written
    return " oder ".join(_slashes_as_oder(side, read_choice) for side in sides)


def _slashes_as_oder(side: str, read_choice: Callable[[str], str | None]) -> str:
    """ "Tomaten/Butter" as "Tomaten oder Butter"; "rote/gelbe Paprika" is one food and stays."""

    def written_out(segment: str) -> str:
        foods = take_amount(segment)[2]
        # A choice is known by its nouns, which a line typed without capitals does not show.
        parts = _WRITTEN_CHOICE_RE.split(foods)
        typed_small = foods.islower() and not any(only_describes(part) for part in parts)
        name = read_choice(foods.title() if typed_small else foods)
        if name is None:
            return segment
        return _WRITTEN_CHOICE_RE.sub(" oder " if " oder " in name else " und ", segment)

    return "".join(written_out(segment) for segment in _SEGMENT_RE.split(side))
