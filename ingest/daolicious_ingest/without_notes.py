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
# These describe a food, but in front of "ohne" they can also mean "nearly": "halb ohne Butter".
_NEARLY_RE = re.compile(r"(?:halb|knapp|vorwiegend|beliebig|gut)\w*")
_NUMBER_AT_END_RE = re.compile(r"[\d½¼¾]\s*$")
# "ohne weitere Butter" says that some may be in it.
_MORE_OF_IT_RE = re.compile(r"(?:zusätzlich|weiter|extra|übrig|restlich|ander|beliebig|halb)\w*")
# What a food is for and how it comes says nothing about the food "ohne" names. Not "nach": "nach
# Belieben" is doubt.
_WHAT_FOR_OR_HOW_RE = re.compile(
    r"\b(?:für|fürs|zum|zur|aus|in|im|am)\s+(?:(?:der|die|das|den|dem)\s+)?\w[\w-]*", re.IGNORECASE
)
_OR = frozenset({"oder", "od", "bzw", "beziehungsweise"})
_AMOUNT_WORDS = frozenset({"ein", "eine", "einen", "einem", "einer", "ca"})


def is_left_out_for_sure(
    front: str,
    behind: str,
    *,
    is_in: Callable[[str], bool],
    is_dropped: Callable[[str], bool],
    doubtful: frozenset[str],
) -> bool:
    """Whether "ohne" between *front* and *behind* takes its food out of the line.

    *is_in* tells whether a word is part of the line's name, *is_dropped* whether it goes without
    a gap because it names no food. Of those, the *doubtful* ones do not say how a food is, so
    none of them may stand next to "ohne X".
    """
    words = behind.split()
    has_article = words[:1] != [] and words[0].lower() in ARTICLES
    while len(words) > 1 and (words[0].lower() in ARTICLES or only_describes(words[0])):
        # "ohne ganze Nüsse" may well have ground ones, "ohne die ganzen Nüsse" has none.
        is_article = words[0].lower() in ARTICLES
        if not is_article and (not has_article or _MORE_OF_IT_RE.fullmatch(words[0].lower())):
            return False
        del words[0]
    if re.search(r"[(\s]/\s*$", front) or _NUMBER_AT_END_RE.search(front):
        return False
    is_in_bracket = front.count("(") > front.count(")")
    food = re.match(r"[\w-]*", " ".join(words))
    rest = " ".join(words)[food.end() if food else 0 :]
    return not _leaves_open(front, is_in, doubtful) and not _is_doubted_behind(
        rest, is_in_bracket=is_in_bracket, is_dropped=is_dropped, doubtful=doubtful
    )


def _is_doubted_behind(
    rest: str,
    *,
    is_in_bracket: bool,
    is_dropped: Callable[[str], bool],
    doubtful: frozenset[str],
) -> bool:
    """Whether *rest* takes "ohne X" back: "(optional)", "oder wenig", ", bei Bedarf mit".

    It counts up to the next food, or up to the end of the bracket "ohne" stands in. Behind that
    bracket only a "mit" or "oder" that goes on with no food does: "(ohne Butter) oder mit".
    """
    in_doubt = False
    is_open_ended = False  # "mit" or "oder" that no food has followed yet
    is_closed = False
    depth = 0
    for token in _TOKEN_RE.findall(_WHAT_FOR_OR_HOW_RE.sub(" , ", rest)):
        word = token.lower().strip(".-")
        if not word or not word[0].isalpha():
            in_doubt = in_doubt or (is_open_ended and token in ",;)")  # "oder mit) sowie Mais"
            depth += {"(": 1, ")": -1}.get(token, 0)
            is_closed = is_closed or (is_in_bracket and depth < 0)
            in_doubt = in_doubt or (token == "?" and not is_closed)
        elif word in _WITH | _OR:
            is_open_ended = True
        elif word in ARTICLES | _AMOUNT_WORDS or (word in _NO_DOUBT and word != "extra"):
            continue
        elif word in ADVERBS | _NEVER | doubtful or _MORE_OF_IT_RE.fullmatch(word):
            in_doubt = in_doubt or not is_closed
        elif not is_dropped(token):
            is_open_ended = False
            if is_closed or not is_in_bracket:
                break
    return in_doubt or is_open_ended


def _says_how(word: str) -> bool:
    return word not in ADVERBS and only_describes(word) and not _NEARLY_RE.fullmatch(word)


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
        elif word in _NO_DOUBT or _says_how(word):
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
