"""What a food is for, when more foods follow: "Pouletbrust zum Anbraten mit Speck".

The parser cuts a purpose off with all that stands behind it, so the bacon got lost without a
sign. Here only the purpose goes, and the rest is read like any other line: "Pouletbrust mit
Speck". ``TraitMatcher.Purposes.cs`` finds the end of a purpose by the same rules and the same
word lists (``purposes.json``).
"""

from __future__ import annotations

import json
import re
from pathlib import Path

from daolicious_ingest.prepared_states import HOW, minced_stays_the_same

_WORDS: dict[str, list[str]] = json.loads(
    Path(__file__).with_name("purposes.json").read_text(encoding="utf-8")
)
_END = r"(?![\w-])"
_SPELLINGS = {
    "ä": "(?:ä|ae)",
    "ö": "(?:ö|oe)",
    "ü": "(?:ü|ue)",
    "ø": "[øØ]",
    "ß": "(?:ß|ss)",
    " ": r"\s+",
    " ?": r"\s*",
}


def _any(*lists: str) -> str:
    words = "|".join(word for name in lists for word in _WORDS[name])
    return f"(?:{re.sub(' [?]|[äöüøß ]', lambda m: _SPELLINGS[m[0]], words)})"


def _regex(pattern: str) -> re.Pattern[str]:
    return re.compile(pattern, re.IGNORECASE)


_VERB = rf"(?:{_any('verb_adverbs')}\s+)*{_any('verb_prefixes')}?{_any('verbs')}{_END}"
# "Voressen" is a stew.
_PURPOSE = rf"(?!voressen)(?:{_VERB}|{_any('nouns')}{_END})"
_PLACE = rf"{_any('vessels', 'places')}{_END}"
_DISH = rf"(?:\w+en\s+)?{_any('dishes')}{_END}"
_AMOUNT = r"(?:ca\.?\s*)?[\d½¼¾⅓⅔⅛]"
_ARTICLE = r"(?:der|des|die|den|dem|das)"
_BRACKETS = r"(?:\s*\([^()]*\))*"
_BRACKETS_RE = re.compile(r"(?:\s*\([^()]*\))+")

_JOINER_RE = _regex(rf"\s(?:(?P<mit>mit)|(?P<or>{_any('or')})|{_any('and')})\s+(?=\S)")
_FIRST_JOINER_RE = _regex(rf"{_BRACKETS}\s+(?:mit|{_any('or', 'and')})\s")
_AMOUNT_RE = _regex(_AMOUNT)
# "zum Braten und Backen", "zum Einfetten und für die Form"
_NEW_PURPOSE_RE = _regex(rf"{_PURPOSE}|{_any('more')}{_END}")
# "und das Blech", "und des Blechs". A bare "Teig" is a food, only "den Teig" is a place.
_NEXT_PLACE_RE = _regex(rf"{_ARTICLE}\s+{_PLACE}|{_any('vessels')}{_END}|(?:der|des)\s+[\w-]+")
_NEXT_DISH_RE = _regex(_DISH)
_STATE_RE = _regex(rf"{HOW}{_any('states')}{_END}")
_MINCED_STATE_RE = _regex(rf"{HOW}{_any('minced_states')}{_END}")
_NOT_A_DISH_RE = _regex(rf"{_PURPOSE}|\w+(?:en|ern|eln|ung){_END}")
# "zum Bestreichen mit dem Pinsel", "zum Schlagen mit 35 % Fett". Never by the unit alone, "mit 5 cm
# Ingwer" and "mit 40 % Rum" are foods.
_TOOL_OR_MEASURE_RE = _regex(
    rf"(?:{_any('tool_adjectives')}\s+)*{_any('tools')}{_END}"
    r"|(?:(?:ca|mind|min|max)\.?\s*|(?:mindestens|h(?:ö|oe)chstens|etwa|rund)\s+)?\d[\d.,/-]*\s*"
    rf"{_any('measures')}"
)
_DESCRIBING_RE = _regex(rf"{_any('describing')}{_END}")
_REPLACED_RE = _regex(rf"(?<!\w){_any('replaced')}{_END}")
# "zum Beträufeln von Avocado und Lachs", "zum Bestreichen der Brötchen und Croissants": what follows
# a place or stands in it is no such list ("der Form und Mehl", "in der Pfanne und Speck").
_LISTED_RE = _regex(
    rf"(?<!\w){_any('listed')}(?!\w)"
    r"|(?<!\bin)(?<!\bauf)(?<!\baus)(?<!\ban)(?<!\bbei)(?<!\büber)(?<!\bvor)(?<!\bnach)(?<!\bunter)"
    rf"\s{_ARTICLE}\s+(?!(?:\w+en\s+)?{_PLACE})"
)
_SEGMENT_RE = re.compile(r"(?:[^,;()]|(?<=\d),(?=\d))*")

# "zum Beispiel", "zum Teil" and "zur Hälfte" say nothing of what the food is for.
_PURPOSE_START_RE = _regex(r"(?<=\S)\s+zu[mr]\s+(?!(?:beispiel|teil|h(?:ä|ae)lfte)\b)(?=\w)")
# Words without a verb: a food may stand right behind them ("Salz nach Belieben Pfeffer").
_SHORT_PURPOSE_START_RE = _regex(
    rf"(?<=\S)\s+(?:f(?:ü|ue)r\s+(?:die|das|den)\s+{_PLACE}|nach\s+(?:belieben|geschmack|bedarf|wunsch|gusto){_END})"
    rf"(?={_FIRST_JOINER_RE.pattern})"
)


def _segment_end(text: str, start: int) -> int:
    segment = _SEGMENT_RE.match(text, start)
    return segment.end() if segment else start


def _end_of_purpose(text: str, start: int, food: str, *, short: bool) -> int | None:
    """Where the purpose that goes on at *start* ends, None when no other food follows.

    *food* is what it stands behind. Behind a *short* one no word may be passed over.
    """
    end = _segment_end(text, start)
    for_a_dish = not short and _NOT_A_DISH_RE.match(text, start) is None
    context = position = start
    while True:
        joiner = _JOINER_RE.search(text, position)
        behind_brackets = False
        if joiner is None or joiner.start() >= end:
            brackets = _BRACKETS_RE.match(text, end)
            joiner = _JOINER_RE.match(text, brackets.end()) if brackets else None
            if joiner is None:
                return None
            behind_brackets = True
        if short and text[position : min(joiner.start(), end)].strip():
            return None
        rest = joiner.end()
        said = text[context : min(joiner.start(), end)]
        replaced = _REPLACED_RE.search(said) is not None
        listed = replaced or _LISTED_RE.search(said) is not None
        goes_on: int | None
        if joiner["mit"]:
            described = _TOOL_OR_MEASURE_RE.match(text, rest) or (
                listed and _DESCRIBING_RE.match(text, rest)
            )
            goes_on = described.end() if described else None
        elif new_purpose := _NEW_PURPOSE_RE.match(text, rest):
            goes_on = new_purpose.end()
            context, for_a_dish = rest, False
        else:
            goes_on = _goes_on(
                text, joiner, food, replaced=replaced, listed=listed, dish=for_a_dish
            )
        if goes_on is None:
            return end if behind_brackets else joiner.start()
        if behind_brackets:
            end = _segment_end(text, rest)
        position = goes_on


def _goes_on(
    text: str, joiner: re.Match[str], food: str, *, replaced: bool, listed: bool, dish: bool
) -> int | None:
    """Where the words behind an "und" or "oder" end that belong to the purpose, None for a food."""
    rest = joiner.end()
    if replaced and joiner["or"]:
        return rest
    if _AMOUNT_RE.match(text, rest):
        return None
    if listed:
        return rest
    more = (
        _NEXT_PLACE_RE.match(text, rest)
        or _STATE_RE.match(text, rest)
        or (dish and _NEXT_DISH_RE.match(text, rest))
        or (minced_stays_the_same(food) and _MINCED_STATE_RE.match(text, rest))
    )
    return more.end() if more else None


def _next_purpose(text: str) -> tuple[int, int] | None:
    """Start and end of the first purpose that another food follows."""
    found = []
    for starts, short in ((_PURPOSE_START_RE, False), (_SHORT_PURPOSE_START_RE, True)):
        for start in starts.finditer(text):
            if text.count("(", 0, start.start()) > text.count(")", 0, start.start()):
                continue
            end = _end_of_purpose(text, start.end(), text[: start.start()], short=short)
            if end is not None:
                found.append((start.start(), end))
                break
    return min(found, default=None)


# "Sojasauce ohne Weizen zum Würzen und Butter": behind an "ohne" the knowledge base takes "und"
# for more that is left out, "mit" for a food that is in it.
_LEFT_OUT_IN_FRONT_RE = _regex(r"\bohne\s[^,;()]*$")
_AND_RE = _regex(rf"\A({_BRACKETS})\s+(?:und|sowie|plus|u\.|&|\+)(?=\s)(?!\s+{_AMOUNT})")
_WITH_AMOUNT_RE = _regex(
    rf"\A({_BRACKETS})\s+mit(?=\s+{_AMOUNT})(?!\s+[\d.,]+\s*(?:%|prozent))"
)
# Written the way the rating splits a line into its foods.
_OR_RE = _regex(rf"\A({_BRACKETS})\s+(?:ersatzweise|alternativ|wahlweise)(?=\s)")
_INCLUDING_RE = _regex(rf"\A({_BRACKETS})\s+(?:inkl\.?|inklusive|samt)(?=\s)")


def without_purpose_in_front_of_food(text: str) -> str:
    """*text* without each purpose that another food follows.

    Only behind "und" does a food lose its own amount: "zum Braten mit 100 g Speck".
    """
    while purpose := _next_purpose(text):
        in_front, behind = text[: purpose[0]], text[purpose[1] :]
        behind = _OR_RE.sub(r"\1 oder", behind)
        behind = _WITH_AMOUNT_RE.sub(r"\1 und", _INCLUDING_RE.sub(r"\1 mit", behind))
        if _LEFT_OUT_IN_FRONT_RE.search(in_front):
            behind = _AND_RE.sub(r"\1 mit", behind)
        text = in_front + behind
    return text
