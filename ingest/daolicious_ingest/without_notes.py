"""Whether "ohne X" on a joined line has the last word on X: "Kekse (ohne Nüsse)".

"mit oder ohne", "evtl. ohne" and "nicht ohne" leave X open. Listing such wordings never ends, so
it is read the other way round: every word between the food and "ohne" has to be one that leaves
no doubt. A word that names no food would vanish from the line without a gap, and X with it.
"""

from __future__ import annotations

import re
from collections.abc import Callable

from daolicious_ingest.describing_words import ADVERBS, only_describes
from daolicious_ingest.joining_words import keeps_the_food

ARTICLES = frozenset({"die", "der", "das", "den", "dem"})
# "gekocht und", "sehr fein", "längs halbiert": no doubt in any of them.
_NO_DOUBT = frozenset(
    {"und", "sehr", "extra", "leicht", "besonders", "völlig", "längs", "quer", "sorte"}
)
_NEVER = frozenset({"nie", "niemals", "kaum"})  # "nicht" is an adverb
# These name another food or a detail next: "mit Salz, ohne Butter", "aus der Dose, ohne Zucker".
_WITH = frozenset({"mit", "ohne"})
_PREPOSITIONS = frozenset(
    {"aus", "in", "im", "am", "an", "auf", "bei", "beim", "von", "vom", "für", "zum", "zur"}
)
_FREE_FROM_RE = re.compile(r"\bfrei\s+von\b", re.IGNORECASE)
_TOKEN_RE = re.compile(r"[^\W\d_][\w.-]*|[^\w\s.%½¼¾&+]")
# "ohne Butter (optional)", "ohne Butter oder mit": doubt that comes behind the food.
_DOUBT_BEHIND_RE = re.compile(
    r"[\w-]+\s*(?:\?|[-\u2013,;(/]?\s*(?:(?:oder|und|auch|je|nach|wer|bei|wenn)\s+)*"
    r"(?:mit|auch|nicht|optional|evtl\.?|eventuell|ggf\.?|alternativ|wahlweise|belieben|bedarf"
    r"|wunsch|geschmack|mag|möchte|möglich)\s*(?:$|[),;?!.]))",
    re.IGNORECASE,
)


def is_left_out_for_sure(
    front: str,
    behind: str,
    *,
    is_in: Callable[[str], bool],
    doubtful: frozenset[str],
) -> bool:
    """Whether "ohne" between *front* and *behind* takes its food out of the line.

    *is_in* tells whether a word is part of the line's name. *doubtful* are the words that name no
    food: they are dropped without a gap, so none of them may stand in between.
    """
    words = behind.split()
    while len(words) > 1 and (words[0].lower() in ARTICLES or only_describes(words[0])):
        del words[0]
    if _DOUBT_BEHIND_RE.match(" ".join(words)):
        return False
    return not re.search(r"[(\s]/\s*$", front) and not _leaves_open(front, is_in, doubtful)


def _leaves_open(front: str, is_in: Callable[[str], bool], doubtful: frozenset[str]) -> bool:
    in_doubt = False
    # An unknown word leaves a gap of its own, so it only counts right in front of "ohne".
    is_unknown = False
    waits_behind = ""  # "mit" or a preposition whose noun has not come yet
    just_doubted = False
    for token in _TOKEN_RE.findall(_FREE_FROM_RE.sub("ohne", front)):
        word = token.lower().strip(".-")
        if not word or not word[0].isalpha():
            if waits_behind:
                in_doubt, just_doubted = True, True
            if token == "(" and not just_doubted:
                in_doubt = False  # a new note, about the food in front of it
            is_unknown, waits_behind = False, ""
            continue
        just_doubted = False
        if waits_behind and word in ARTICLES:
            continue
        if word in _WITH | _PREPOSITIONS:
            in_doubt = in_doubt or bool(waits_behind)
            waits_behind = word
        elif word in _NO_DOUBT or (word not in ADVERBS and only_describes(word)):
            continue
        elif word in ADVERBS | _NEVER | doubtful:
            in_doubt, just_doubted, waits_behind = True, True, ""
        elif keeps_the_food(token):
            continue
        elif waits_behind:
            is_unknown, waits_behind = waits_behind not in _WITH, ""
        elif is_in(token):
            in_doubt, is_unknown = False, False
        else:
            is_unknown = True
    return in_doubt or is_unknown or bool(waits_behind)
