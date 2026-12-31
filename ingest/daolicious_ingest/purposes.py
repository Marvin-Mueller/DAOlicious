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
_PLACE = rf"{_any('vessels', 'surfaces', 'parts_of_a_dish', 'dishes_as_place')}{_END}"
# Behind a bare article only these are places: "zum Servieren die Rahmsauce" names a food.
_BARE_PLACE = rf"{_any('vessels', 'surfaces', 'parts_of_a_dish')}{_END}"
# "2 Stunden", "für ca. 10 Min.", "über Nacht", "bei 180 °C"
_A_TIME = _any("times")
# An adjective, but no verb: "zum gegrillten Fleisch", not "zum Confieren Fleisch".
_ADJECTIVE = r"(?!\w+ieren)\w+en\s+"
_DISH = rf"(?:{_ADJECTIVE})?{_any('dishes')}{_END}"
_AMOUNT = r"(?:ca\.?\s*)?[\d½¼¾⅓⅔⅛]"
_ARTICLE = r"(?:der|des|die|den|dem|das|ein(?:e[mnrs]?)?)"
_TOOL = rf"(?:{_any('tool_adjectives')}\s+)*{_any('tools')}{_END}"
# "Streifen", "Scheiben von 2 cm". Behind "Scheiben vom Speck" the bacon is a food.
_SHAPE = rf"{_any('shapes')}{_END}(?:\s+{_any('sizes')})?(?!\s+vo[nm]\s+(?!hand\b))"
# "in der Pfanne", "bei starker Hitze", "in Streifen von 2 cm". Never "in der Sauce", a food.
_IN_A_PLACE = (
    r"(?:in|im|ins|auf|aus|an|am|bei|über|vor|unter)\s+"
    rf"(?:{_TOOL}|(?:{_ARTICLE}\s+)?(?:\w+en\s+)?"
    rf"(?:{_any('vessels', 'surfaces', 'served_in')}{_END}|{_SHAPE}))"
)
# "für 4 Personen", "je 100 g", "als Beilage"
_SERVED = rf"(?:{_any('servings')}|als\s+(?:{_ARTICLE}\s+)?(?:\w+en?r?\s+)?{_any('roles')}{_END})"
_SERVED_RE = _regex(_SERVED)
_ENDS_WITH_COUNT_RE = _regex(r"(?<!\w)(?P<for>f(?:ü|ue)r\s+)\d+\s*\Z")
_BRACKETS = r"(?:\s*\([^()]*\))*"
_BRACKETS_RE = re.compile(r"(?:\s*\([^()]*\))+")

# "ohne Fett und mit Butter": the "mit" says what the butter is.
_JOINING_WITH = rf"(?:{_any('or', 'and')}\s+)?{_any('with')}"
_JOINER_RE = _regex(
    rf"\s(?:(?P<with>{_JOINING_WITH})|(?P<or>{_any('or')})"
    rf"|(?P<plus>{_any('plus')})|{_any('and')})\s+(?=\S)"
)
_FIRST_JOINER_RE = _regex(rf"{_BRACKETS}\s+{_any('with', 'or', 'and', 'plus')}\s")
_AMOUNT_RE = _regex(_AMOUNT)
# "zum Braten und Backen", "und etwas mehr"
_NEW_PURPOSE_RE = _regex(rf"{_PURPOSE}|{_any('more')}{_END}")
# "zum Einfetten und für die Form"
_PURPOSE_WORD_RE = _regex(rf"{_any('purpose_words')}{_END}")
# "und das Blech", "und des Blechs", "und in die Pfanne". A bare "Teig" and "die Sojasauce" are
# foods, "den Teig" and "die Sauce" are places.
_NEXT_PLACE_RE = _regex(
    rf"{_ARTICLE}\s+{_BARE_PLACE}"
    rf"|{_any('vessels')}{_END}|{_SHAPE}|{_IN_A_PLACE}"
)
# "im Glas oder Becher und Butter". "und ein Glas Oliven" goes on with a food.
_ENDS_IN_A_PLACE_RE = _regex(rf"\s{_IN_A_PLACE}\s*\Z")
_NEXT_SERVED_IN_RE = _regex(rf"{_any('served_in')}{_END}(?=\s*(?:\Z|[,;()])|{_JOINER_RE.pattern})")
# "zum Einfetten der Form und der Brötchen"
_GENITIVE_RE = _regex(r"(?<!\w)(?:der|des|eine[rs])\s+[\w-]+")
_NEXT_DISH_RE = _regex(_DISH)
_STATE_RE = _regex(rf"{HOW}{_any('states')}{_END}|{_any('free_words')}{_END}")
# "zum Braten und Backen gut geeignet", "und Garnieren grob gehackt": nothing but a state is left.
# Asked word by word: in one repeated group a word like "kräftig" fits twice, and each more of them
# doubles the time.
_WORD_OF_A_STATE_RE = _regex(
    rf"{_any('verb_adverbs', 'states', 'free_words', 'minced_states', 'left_at_the_end')}"
    r"|(?-i:[a-zäöü])\w*(?:ge\w+t|iert|ig|lich)|und|oder"
)
_MINCED_STATE_RE = _regex(rf"{HOW}{_any('minced_states')}{_END}")
# "zum Hähnchen" is a dish, though it ends like a verb.
_NOT_A_DISH_RE = _regex(rf"{_PURPOSE}|(?!{_DISH})\w+(?:en|ern|eln|ung){_END}")
# "zum Bestreichen mit dem Pinsel", "zum Schlagen mit 35 % Fett". Never by the unit alone, "mit 5 cm
# Ingwer" and "mit 40 % Rum" are foods.
_TOOL_OR_MEASURE_RE = _regex(
    rf"{_TOOL}|(?:(?:ca|mind|min|max)\.?\s*|(?:mindestens|h(?:ö|oe)chstens|etwa|rund)\s+)?\d[\d.,/-]*\s*"
    rf"{_any('measures')}"
)
# "mit Haut", "mit und ohne Haut". Fat or herbs may be a food, so they only describe within a list.
_DESCRIBING = rf"(?:{_any('or', 'and')}\s+ohne\s+)?{_any('describing')}{_END}"
_DESCRIBING_RE = _regex(_DESCRIBING)
_DESCRIBING_IN_A_LIST_RE = _regex(rf"{_any('describing', 'describing_in_a_list')}{_END}")
_DESCRIBED_RE = _regex(rf"\smit\s+{_DESCRIBING}(?:\s+(?:und|oder)\s+{_DESCRIBING})*\s*$")
# "mit und ohne Nüsse", "und ohne Butter" name what may be missing, no food that joins.
_WITHOUT = rf"(?:(?:auch|ganz)\s+)?ohne{_END}"
_OR_WITHOUT_RE = _regex(rf"{_any('or', 'and')}\s+{_WITHOUT}")
_WITHOUT_RE = _regex(_WITHOUT)
_REPLACED = rf"{_any('replaced')}{_END}"
_REPLACED_RE = _regex(rf"(?<!\w){_REPLACED}")
# "von Avocado und Lachs", "der Brötchen und Croissants", "für Fleisch und Fisch": what follows a
# place or stands in it is no such list ("der Form und Mehl", "in der Pfanne und Speck"), nor what
# follows a size ("in Streifen von 2 cm und Butter").
_LIST = (
    rf"(?:(?!{_any('sizes')}){_any('listed')}{_END}"
    rf"|(?:(?:der(?!\s+reihe\s+nach{_END})|des|eine[rs])|(?!{_any('servings')})f(?:ü|ue)r(?!\s+\d)(?:\s+{_ARTICLE})?)\s+(?!(?:{_ARTICLE}\s+)?(?:\w+en\s+)?{_PLACE}))"
)
_LISTED_RE = _regex(
    rf"(?<!\w){_any('examples')}(?!\w)"
    r"|(?<!\bin)(?<!\bauf)(?<!\baus)(?<!\ban)(?<!\bbei)(?<!\büber)(?<!\bvor)(?<!\bnach)(?<!\bunter)"
    rf"(?:^|\s){_LIST}"
)
# The words of a purpose in front of a joiner. Anything else may be a food and stays in the line:
# "zum Marinieren in Sojasauce und 2 EL Honig", "zum Braten z.B. Erdnussöl und 20 g Butter".
_LISTED_WORDS = r"\s*(?:(?-i:[a-zäöü])\w*e[nrs]\s+)*[\w-]+"
_MORE_OF_IT = (
    rf"(?:\s+(?:{_REPLACED}.*|der\s+reihe\s+nach{_END}|{_LIST}{_LISTED_WORDS}|{_IN_A_PLACE}|{HOW}{_any('states')}{_END}"
    rf"|(?:f(?:ü|ue)r\s+{_ARTICLE}|der|des|eine[rs])\s+(?:\w+en\s+)?{_PLACE}|{_ARTICLE}\s+(?:\w+en\s+)?{_BARE_PLACE}"
    rf"|{_A_TIME}|{_SERVED}"
    rf"|(?:je\s+)?(?:nach|vor)\s+(?:dem\s+)?{_PURPOSE}|f(?:ü|ue)rs\s+[\w-]+"
    rf"|(?:je\s+)?nach\s+(?!{_any('with', 'or', 'and')}\s)(?:[\w-]+\s+art{_END}|[\w-]+)"
    rf"|wie\s+(?:gewohnt|(?:ü|ue)blich|immer){_END})"
    rf"|\s*/\s*{_PURPOSE})*"
)
_REST_OF_PURPOSE_RE = _regex(_MORE_OF_IT)
_WHAT_FOR_RE = _regex(
    rf"\s*(?:{_ARTICLE}\s+(?:\w+en\s+)?{_PLACE}|(?:{_ARTICLE}\s+)?(?:{_PURPOSE}|{_DISH}|[\w-]+)){_MORE_OF_IT}"
)
_PURPOSE_STARTS = ((_SERVED_RE, _REST_OF_PURPOSE_RE), (_PURPOSE_WORD_RE, _WHAT_FOR_RE))
# "zum Braten", "zum kurz Braten", "zum Fleisch": nothing behind it that an "oder" could go on with.
_BARE_PURPOSE_RE = _regex(rf"\s*(?:{_ARTICLE}\s+)?(?:{_any('verb_adverbs')}\s+)*[\w-]*\s*")
# "oder flüssige Butter", not "oder Zubereiten von Reis": the rice would make the verb a known food,
# and the rating would offer it in place of the food in front.
_ONE_FOOD_RE = _regex(
    rf"(?:etwa|rund|circa|ungef(?:ä|ae)hr)\s+{_AMOUNT}"
    r"|(?:(?-i:[a-zäöü])\w*e[nrsm]?\s+)*[\w-]+"
    rf"(?=\s*(?:\.?\s*\Z|[,;()/])|\s[-\u2013\u2014]\s|{_JOINER_RE.pattern})"
)
# "oder 5 Minuten Garen von Reis", "oder 180 °C": a number, but no amount of a food.
_TIME_OR_HEAT_RE = _regex(rf"{_A_TIME}|{_AMOUNT}\d*\s*(?:°|grad{_END})")
_REST_OF_LIST_RE = _regex(rf"{_LISTED_WORDS}{_MORE_OF_IT}")
_ALL_RE = re.compile(".*", re.DOTALL)

# A slash, a dash, a colon and a full stop end the purpose like a comma, not in "zum Braten/Backen"
# and "und/oder".
_SEGMENT_RE = _regex(
    rf"(?:[^,;:/.()\s]|(?<=\d)[,/](?=\d)|/(?=\s*{_PURPOSE})"
    r"|(?:(?<=\sund)|(?<=\sund\s))/(?=\s?oder\s)|(?<!\w\w\w\w)\.|(?<=evtl|inkl|bspw|mind)\.|\.(?!\s)|\s(?!\s*[-\u2013\u2014]\s))*"
)

# "zum Beispiel", "zum Teil" and "zur Hälfte" say nothing of what the food is for.
# "zum grössten Teil" only in front of "ohne X plus": read as a purpose, it keeps the foods behind
# it in the name ("Reis, zum grössten Teil Salami und Butter"), and with them their histamine.
# A free-from word starts a food that goes in: "zum Grossteil ohne Ei glutenfreies Rührei plus
# Pfeffer".
_BIG_PART = r"(?:(?:gro(?:ß|ss)en|gr(?:ö|oe)(?:ß|ss)ten|kleinen)\s+)?(?:gro(?:ß|ss))?teil"
_LEFT_OUT = r"(?:(?!\w*frei|vegan|pflanzlich|vegetarisch)[^,;()\s]+\s+)+?"
_PART = rf"{_BIG_PART}(?=\s+ohne\s+{_LEFT_OUT}(?:plus|[+&])\s)|teil"
_PURPOSE_START_RE = _regex(rf"(?<=\S)\s+zu[mr]\s+(?!(?:beispiel|{_PART}|h(?:ä|ae)lfte)\b)(?=\w)")
# Words without a verb: a food may stand right behind them ("Salz nach Belieben Pfeffer").
_SHORT_PURPOSE_START_RE = _regex(
    rf"(?<=\S)\s+(?:f(?:ü|ue)r(?:s|\s+(?:die|das|den))\s+{_PLACE}|nach\s+(?:belieben|geschmack|bedarf|wunsch|gusto){_END})"
    rf"(?={_FIRST_JOINER_RE.pattern})"
)


def _segment_end(text: str, start: int) -> int:
    segment = _SEGMENT_RE.match(text, start)
    return segment.end() if segment else start


def _end_of_purpose(
    text: str, start: int, food: str, *, short: bool
) -> tuple[int, list[tuple[int, int]]] | None:
    """Where the purpose that goes on at *start* ends, None when no other food follows.

    *food* is what it stands behind. A *short* one is complete at *start*. The spans are the words
    for "oder" that belong to the purpose: "für Kinder oder Gäste" is no choice for the food, nor is
    "als Vorspeise oder Hauptgang". Behind the bare purpose one food is: "zum Braten oder Butter".
    """
    end = _segment_end(text, start)
    for_a_dish = not short and _NOT_A_DISH_RE.match(text, start) is None
    known = _REST_OF_PURPOSE_RE if short else _WHAT_FOR_RE
    first_other_word: int | None = None
    # A bare "und" behind "von Hand" or "vom Metzger" may name a food, too, and no word list tells
    # them all. So when another food joins later, the line goes on right here.
    maybe_a_food: int | None = None
    own_choices: list[tuple[int, int]] = []
    context = position = start
    while True:
        joiner = _JOINER_RE.search(text, position)
        behind_brackets = False
        if joiner is None or joiner.start() >= end:
            brackets = _BRACKETS_RE.match(text, end)
            joiner = _JOINER_RE.match(text, brackets.end()) if brackets else None
            if joiner is None:
                last = None if position == start else _food_at_the_end(text, position, end, known)
                # Not in front of a new purpose: the parser would cut "und zum Servieren Senf" off.
                if last is None:
                    return None
                if maybe_a_food is None or maybe_a_food < context:
                    return last, own_choices
                return min(last, maybe_a_food), own_choices
            behind_brackets = True
        said_until = min(joiner.start(), end)
        if first_other_word is None:
            words = known.match(text, position, said_until)
            read_until = words.end() if words else position
            if text[read_until:said_until].strip():
                first_other_word = read_until
        rest = joiner.end()
        goes_on = _goes_on(text, joiner, text[context:said_until], food, dish=for_a_dish)
        joined_at = end if behind_brackets else joiner.start()
        if goes_on is None:
            within = _choice_within(text, joiner, context, said_until)
            own_choices += within if first_other_word is None else []
            found = (first_other_word, maybe_a_food, joined_at)
            return min(at for at in found if at is not None), own_choices
        position, known, only_listed = goes_on
        if joiner["or"]:
            own_choices.append(joiner.span("or"))
        if only_listed and maybe_a_food is None:
            maybe_a_food = joined_at
        if not joiner["with"] and (
            _NEW_PURPOSE_RE.match(text, rest) or _PURPOSE_WORD_RE.match(text, rest)
        ):
            context, for_a_dish = rest, False
        if behind_brackets:
            end = _segment_end(text, rest)


def _choice_within(
    text: str, joiner: re.Match[str], context: int, said_until: int
) -> list[tuple[int, int]]:
    """The "oder" of *joiner*, unless it offers a food: "oder Butter", "oder 20 g Butter"."""
    rest = joiner.end()
    names_a_food = _AMOUNT_RE.match(text, rest) or _MINCED_STATE_RE.match(text, rest)
    is_bare = _BARE_PURPOSE_RE.fullmatch(text, context, said_until)
    offers_a_food = names_a_food or (is_bare and _ONE_FOOD_RE.match(text, rest))
    is_choice = offers_a_food and not _TIME_OR_HEAT_RE.match(text, rest)
    return [joiner.span("or")] if joiner["or"] and not is_choice else []


def _food_at_the_end(text: str, start: int, end: int, known: re.Pattern[str]) -> int | None:
    """Where the words behind the last joiner stop to belong to the purpose: "und Scheiben Speck".

    None when nothing follows them, and in a list: "ohne Nüsse und ohne Soja" adds no soy.
    """
    if known not in (_REST_OF_PURPOSE_RE, _WHAT_FOR_RE):
        return None
    words = known.match(text, start, end)
    read_until = words.end() if words else start
    left = text[read_until:end].strip()
    return read_until if left and not _only_states(left) else None


def _only_states(text: str) -> bool:
    return all(_WORD_OF_A_STATE_RE.fullmatch(word) for word in text.replace("&", " ").split())


def _goes_on(
    text: str, joiner: re.Match[str], said: str, food: str, *, dish: bool
) -> tuple[int, re.Pattern[str], bool] | None:
    """Where the words behind *joiner* end that belong to the purpose, and what may follow them.

    None for a food of the line. *said* is what the purpose names so far. The last value is true
    when nothing but the list in front speaks for the purpose: "von Avocado und Lachs".
    """
    rest = joiner.end()
    replaced = _REPLACED_RE.search(said) is not None
    more_of_list = _ALL_RE if replaced else _REST_OF_LIST_RE
    listed = replaced or _LISTED_RE.search(said) is not None
    # A plus never goes on with a list: "zum Fleisch + Crevetten".
    adds = joiner["plus"] is not None
    if joiner["with"]:
        rules = [_TOOL_OR_MEASURE_RE, _DESCRIBING_IN_A_LIST_RE if listed else _DESCRIBING_RE]
    elif replaced and joiner["or"]:
        return rest, _ALL_RE, False
    elif _AMOUNT_RE.match(text, rest):
        return _more_servings(text, joiner, said)
    else:
        for start, known in _PURPOSE_STARTS:
            if word := start.match(text, rest):
                return word.end(), known, False
        rules = [_NEW_PURPOSE_RE, _NEXT_PLACE_RE, _STATE_RE]
        rules += [_NEXT_SERVED_IN_RE] if not adds and _ENDS_IN_A_PLACE_RE.search(said) else []
        rules += [_GENITIVE_RE] if not adds and _GENITIVE_RE.search(said) else []
        rules += [_NEXT_DISH_RE] if not adds and dish else []
        rules += [_DESCRIBING_RE] if _DESCRIBED_RE.search(said) else []
        rules += [_MINCED_STATE_RE] if minced_stays_the_same(food) else []
    for rule in rules:
        if more := rule.match(text, rest):
            return more.end(), _ALL_RE if replaced else _REST_OF_PURPOSE_RE, False
    without = (_OR_WITHOUT_RE if joiner["with"] else _WITHOUT_RE).match(text, rest)
    if without is None and (joiner["with"] or adds or not listed):
        return None
    end = without.end() if without else rest
    return end, more_of_list, without is None and not replaced


def _more_servings(
    text: str, joiner: re.Match[str], said: str
) -> tuple[int, re.Pattern[str], bool] | None:
    """The second number of "für 4 oder 6 Personen"; None for the amount of a food."""
    if not joiner["or"] or not (count := _ENDS_WITH_COUNT_RE.search(said)):
        return None
    served = _SERVED_RE.match(count["for"] + text[joiner.end() :])
    at = joiner.end() - len(count["for"])
    return (at + served.end(), _REST_OF_PURPOSE_RE, False) if served else None


def _next_purpose(text: str) -> tuple[int, str] | None:
    """Start of the first purpose that another food follows, and the text behind it."""
    found = []
    for starts, short in ((_PURPOSE_START_RE, False), (_SHORT_PURPOSE_START_RE, True)):
        for start in starts.finditer(text):
            if text.count("(", 0, start.start()) > text.count(")", 0, start.start()):
                continue
            purpose = _end_of_purpose(text, start.end(), text[: start.start()], short=short)
            if purpose is not None:
                found.append((start.start(), _behind(text, *purpose)))
                break
    return min(found, default=None, key=lambda purpose: purpose[0])


def _behind(text: str, end: int, own_choices: list[tuple[int, int]]) -> str:
    """*text* from *end* on, with an "und" for each "oder" of the purpose that stays in it.

    Right behind the food in front, "oder Gäste mit Butter" would be offered in its place.
    """
    for start, stop in reversed(own_choices):
        if start >= end:
            text = f"{text[:start]}und{text[stop:]}"
    return text[end:]


# "Sojasauce ohne Weizen zum Würzen und Butter": behind an "ohne" the knowledge base takes "und"
# for more that is left out, "mit" for a food that is in it.
_LEFT_OUT_IN_FRONT_RE = _regex(r"\bohne\s[^,;()]*$")
_AND_RE = _regex(rf"\A({_BRACKETS})\s+(?:und|sowie|plus|u\.|&|\+)(?=\s)(?!\s+{_AMOUNT})")
# Foods the traits only know by their whole name ("Teig", "Wild") count next to an "und", not next
# to a "mit". A share would be read as an amount: "mit 40 % Rum".
_WITH_RE = _regex(rf"\A({_BRACKETS})\s+{_JOINING_WITH}(?:\s+[\d.,]+\s*(?:%|prozent))?(?=\s)")
# Written the way the rating splits a line into its foods.
_OR_RE = _regex(rf"\A({_BRACKETS})\s+{_any('or')}(?=\s)")


# "zum Braten (oder Butter) und Speck": the butter is a choice for the oil, not for the bacon.
_CHOICE_IN_BRACKETS_RE = _regex(rf"\A\s*\(({_any('or')}\s[^()]*)\)(?=\s)")
# "Butter und zum Servieren mit Senf": two joiners would meet, the second counts.
_JOINER_IN_FRONT_RE = _regex(rf"\s+{_any('with', 'or', 'and', 'plus')}\Z")
_JOINER_BEHIND_RE = _regex(rf"\A{_BRACKETS}{_JOINER_RE.pattern}")
# "zum Braten Butter und 100 g Speck": nothing joins the butter to the food in front. "in" stays,
# the rating knows it, and the next round reads another purpose.
_FOOD_RIGHT_BEHIND_RE = _regex(rf"\A(?!{_JOINER_RE.pattern})(?!\s+(?:zu[mr]|in|im|ins)\s)\s+(?=\w)")
# "zum Braten gemahlen und Butter", "zum Räuchern getrocknet mit Dill": the state changes the food.
_CHANGED_RE = _regex(
    rf"\A\s+(?:{HOW}{_any('minced_states')}{_END}"
    rf"(?:\s+(?:und\s+)?{HOW}{_any('states', 'minced_states')}{_END})*"
    r"|\w+t(?=\s+(?:in|mit)\s))"
)
# A food the traits know by nothing but its whole name must not get the state into it.
_BY_WHOLE_NAME_RE = _regex(rf"(?<![\w-]){_any('known_by_whole_name')}\Z")
# "zum Backen gefüllt mit Käse" adds the cheese and leaves the food as it is.
_ADDING_RE = _regex(rf"\A\s+{HOW}{_any('adding_states')}(?=\s+(?:in|mit)\s)")
# The traits read "glutenfrei" from the whole line. In the name it would hide the food.
_FREE_RE = _regex(rf"\A(?:\s+(?:(?:und|oder)\s+)?{_any('free_words')}{_END})+")


# "Brot zum Servieren neben Käse", "Teig zum Backen aus Mehl", "Öl zum Braten z.B. Erdnussöl": these
# words would hide the food in front from the traits, too. "in" stays, the rating knows it, but not
# "in Streifen vom Speck".
_BESIDE_RE = _regex(
    rf"\A(?:\.|\s+(?:in\s+(?:\w+en\s+)?{_any('shapes')}\s+vo[nm]|{_any('examples')}\.?|(?:neben|dazu(?:\s+(?:noch|auch))?|auf|aus|an|am|beim?|über|unter|vor|je|pro)))(?=\s)"
)


def without_purpose_in_front_of_food(text: str) -> str:
    """*text* without each purpose that another food follows.

    The food is joined by an "und" also where the line says "mit": only there does it lose its own
    amount ("zum Braten mit 100 g Speck"), and the food in front keeps what its name alone says.
    """
    while purpose := _next_purpose(text):
        in_front, behind = text[: purpose[0]], purpose[1]
        behind = _CHOICE_IN_BRACKETS_RE.sub(r" \1", behind)
        behind = _FREE_RE.sub("", behind)
        behind = _ADDING_RE.sub("", _BESIDE_RE.sub("", behind))
        changed = None if _BY_WHOLE_NAME_RE.search(in_front) else _CHANGED_RE.match(behind)
        state = changed[0] if changed else ""
        behind = behind[len(state) :]
        joined_in_front = None if state else _JOINER_IN_FRONT_RE.search(in_front)
        if joined_in_front is None:
            behind = _FOOD_RIGHT_BEHIND_RE.sub(" und ", behind)
        elif _JOINER_BEHIND_RE.match(behind):
            in_front = in_front[: joined_in_front.start()]
        # "Tomaten zum Braten gehackt und Butter": chopped tomatoes are still tomatoes.
        if not (_MINCED_STATE_RE.match(state.lstrip()) and minced_stays_the_same(in_front)):
            behind = state + behind
        behind = _OR_RE.sub(r"\1 oder", behind)
        behind = _WITH_RE.sub(r"\1 und", behind)
        if _LEFT_OUT_IN_FRONT_RE.search(in_front):
            behind = _AND_RE.sub(r"\1 mit", behind)
        text = in_front + behind
    return text
