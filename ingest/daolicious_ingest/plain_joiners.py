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
_WRITTEN_CHOICE_RE = re.compile(
    r"[^\W\d]\s*/\s*(?=[^\W\d])|\s(?:bzw\.?|beziehungsweise)\s", re.IGNORECASE
)
_SHARE_RE = re.compile(r"\s*(?:%|prozent)", re.IGNORECASE)
_NOTE_BEHIND_RE = re.compile(r"[,;(]")


def with_plain_joiners(text: str) -> str:
    """*text* with "mit" for "samt" and its like, and "oder" for "ersatzweise" and its like."""
    return _rewritten(_CHOICE_RE, _rewritten(_INCLUDING_RE, text, _including), _choice)


def _rewritten(
    joiner: re.Pattern[str], text: str, word_for: Callable[[str, str], str | None]
) -> str:
    written, start = "", 0
    for match in joiner.finditer(text):
        front = written + text[start : match.start()]
        in_bracket = front.count("(") > front.count(")")
        if in_bracket or _JOINED_ALREADY_RE.search(front):
            continue
        word = word_for(front, text[match.end() :])
        if word is not None:
            written, start = f"{front} {word}".rstrip() + " ", match.end()
    return written + text[start:]


def _including(front: str, behind: str) -> str | None:
    in_list = COMMA_RE.search(front) is not None
    if is_open(front):  # an "und" would go on with what "ohne X" leaves out
        return None if in_list else "mit"
    # Only behind "und" does a food lose an amount of its own ("40 % Rum" has a strength and no
    # amount), and "Zitrone, gehackt mit Sahne" is read as a note on the lemon alone.
    amount, _, rest = take_amount(behind)
    has_amount = amount is not None and not _SHARE_RE.match(rest)
    return "und" if in_list or has_amount else "mit"


def _choice(front: str, behind: str) -> str | None:
    if _SAID_OF_THE_FOOD_RE.match(behind):
        # "Tomaten wahlweise mit Butter", "Thunfisch wahlweise in Öl": rated as if it is done.
        return None if COMMA_RE.search(front) else ""
    # "Butter wahlweise vegan" is one food, and what it may be is read from the line as written.
    other = _NOTE_BEHIND_RE.split(behind)[0].strip()
    names_no_food = only_describes(other) or is_size(other) or other.lower() in STATE_WORDS
    if names_no_food or _NO_CHOICE_OF_FOOD_RE.match(behind):
        return None
    # "Tomaten/Rahm ersatzweise Milch": a slash is only read together with others of its kind.
    return "bzw." if _WRITTEN_CHOICE_RE.search(f"{front} , {other}") else "oder"
