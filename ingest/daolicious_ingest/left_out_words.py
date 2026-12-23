"""The safety net of a joined line: words of the line that its name does not have.

A later food of a joined line loses its amount, and with it the gap that amount left in the
rating ("Zwiebeln und 1 dl Wasser zum Ablöschen oder Rotwein"). A wording nobody thought of may
then hide a food without any sign. So every word that is neither in the name nor known to name
no food goes back into it: a food gets rated, anything else leaves a gap.
"""

from __future__ import annotations

import re
from collections.abc import Callable

from daolicious_ingest.amount_and_unit import take_amount
from daolicious_ingest.comma_lists import SHARE_NOTE, is_note_in_a_list
from daolicious_ingest.describing_words import only_describes
from daolicious_ingest.either_or import NOT_A_FOOD, STATE_WORDS, VAGUE_HEADS
from daolicious_ingest.joining_words import (
    is_size,
    keeps_the_food,
    names_fruit,
    only_says_how,
    without_purposes,
)

# What stands between two foods or notes. Not the decimal comma of "1,5 dl".
_BETWEEN_RE = re.compile(
    r"([();:/]|,(?!\d)|\+|\s(?:und|oder|od\.|&|plus|sowie|u|bzw\.?|beziehungsweise)(?=\s)|\su\.(?=\s*\w{2}))",
    re.IGNORECASE,
)
_JOINT_RE = re.compile(r"(\s+(?:und|oder|&)\s+)")
_CHOICE_WORDS = frozenset({"oder", "od.", "bzw", "bzw.", "beziehungsweise", "/"})
_AND = " und "
_OR = " oder "
_SHARE_RE = re.compile(SHARE_NOTE, re.IGNORECASE)
_WITHOUT_RE = re.compile(r"\b(?:ohne|frei\s+von)\s+(?=\w)", re.IGNORECASE)
_PEEL_OR_CORE_RE = re.compile(r"(?:haut|schale|kerne?)\b", re.IGNORECASE)
_NEGATIONS = frozenset({"nicht", "nie", "niemals", "kaum"})
_LAST_WORD_RE = re.compile(r"([\w.-]+)\s*$")
_ARTICLES = frozenset({"die", "der", "das", "den", "dem"})
# Words of a line that name no food.
_WORDS = """
    ein eine einen einem einer eines der die das den dem des von vom zu à a aus in im am an auf
    bei beim mit ohne dem für fürs als davon daraus dazu und oder od bzw beziehungsweise plus
    sowie u b z z.b alternativ ersatzweise evtl eventuell ggf optional wenig bisschen noch extra
    knochen gräten
    nur auch wer mag möchte wie sehr zimmertemperatur raumtemperatur
    ca circa etwa ungefähr entspricht total insgesamt netto brutto pro person personen
    portion portionen
    stück stücke stücken stückchen scheibchen scheiben würfel würfeln würfelchen streifen ringe
    ringen röllchen rädchen flocken spalten schnitze schnitzen stifte stiften julienne hälften
    blätter blättchen blattspitzen stiele nadeln grün haut kern kerne mühle
    form förmchen blech arbeitsfläche pfanne bratpfanne wok topf ofen backofen bedarf belieben
    teig braten backen kochen kneten servieren frittieren garnieren verzieren dekorieren
    marinieren panieren rösten dünsten grillen würzen abschmecken anbraten anbacken anrösten
    andünsten ausbacken ausfetten einfetten bepinseln einpinseln ausrollen bestäuben bestreichen
    bestreuen beträufeln ablöschen aufgiessen aufgießen angiessen angießen auffüllen verdünnen
    abrunden verfeinern
"""
_FILLERS = frozenset(_WORDS.split())
_NO_FOOD = NOT_A_FOOD | STATE_WORDS | VAGUE_HEADS | _FILLERS
# "Braten", "Teig" and "Kern" are foods, or parts of one, wherever no purpose stands in front.
_FOOD_WITH_A_CAPITAL = frozenset({"braten", "teig", "kerne", "kern", "grün"})
_FRUIT_PARTS = frozenset({"saft", "schale", "abrieb", "zeste", "zesten", "fruchtfleisch"})


def with_left_out(written: str, name: str, name_of: Callable[[str], str], *, is_list: bool) -> str:
    """*name* with what *written* says next to its foods, and that may be a food.

    Behind "oder" or in a bracket it is another choice. Anywhere else the cook uses it too, so it
    is no choice: the app would offer to leave it out. In a comma list (*is_list*) a part or kind
    of a food was read as its note, so it is not left out.
    """
    has_capitals = written != written.lower()
    text = _SHARE_RE.sub(",", without_purposes(_with_what_may_be_in_it(written, name, name_of)))
    used: list[str] = []
    choices: list[str] = []
    brackets = 0
    for i, piece in enumerate(["", *_BETWEEN_RE.split(text)]):
        if i % 2 == 0:
            separator = piece.strip().lower()
            brackets += {"(": 1, ")": -1}.get(separator, 0)
            continue
        if is_list and is_note_in_a_list(piece, written):
            continue
        if food := _food_left_out(piece.strip(), name, name_of, has_capitals=has_capitals):
            is_choice = brackets > 0 or separator in _CHOICE_WORDS
            (choices if is_choice else used).append(food)
    first, *others = name.split(_OR)
    joined = _AND.join(dict.fromkeys([first, *used]))
    return _OR.join(dict.fromkeys([joined, *others, *choices]))


def without_bare_numbers(name: str) -> str:
    """*name* without parts that hold no letter: "tomaten und ½" is "tomaten".

    The knowledge base looks up no food at all of a joined name with such a part.
    """
    first, *others = _JOINT_RE.split(name)
    kept = first if has_letter(first) else ""
    for joint, part in zip(others[::2], others[1::2], strict=True):
        if has_letter(part):
            kept += joint + part if kept else part
    return kept or name


def has_letter(text: str) -> bool:
    """Whether *text* names anything: "½" and "3,5 %" do not."""
    return any(c.isalpha() for c in text)


def _with_what_may_be_in_it(text: str, name: str, name_of: Callable[[str], str]) -> str:
    """*text* with "oder X" for an "ohne X" that leaves X open: "mit oder ohne Butter"."""

    def read(match: re.Match[str]) -> str:
        is_open = not _PEEL_OR_CORE_RE.match(text, match.end()) and not _is_left_out_for_sure(
            text[: match.start()], name, name_of
        )
        return "oder " if is_open else match[0]

    return _WITHOUT_RE.sub(read, text)


def _is_left_out_for_sure(front: str, name: str, name_of: Callable[[str], str]) -> bool:
    """Whether "ohne" behind *front* has the last word on its food.

    It does where a note starts and right behind a food or its description ("Kekse ohne Nüsse").
    Behind any other word it may not ("mit oder ohne", "nicht ohne", "auch ohne").
    """
    front = re.sub(r"\s(?:und|&)\s*$", "", front.rstrip()).rstrip(" /")
    before = front.rstrip(" ,;:/")
    last = _LAST_WORD_RE.search(before)
    if last is None:
        return not before or before.endswith(("(", ")"))
    if last[1].lower() in _FILLERS | _NEGATIONS:
        return False
    if only_describes(last[1]):  # "nicht ganz ohne"
        return _is_left_out_for_sure(before[: last.start()], name, name_of)
    return before != front or keeps_the_food(last[1]) or _is_in(last[1], name, name_of)


def _drop_what_is_not_in_it(part: str) -> str:
    """*part* without the food "ohne" or "frei von" names: "ohne Nüsse".

    One food only, because what follows may be in the dish ("ohne Zucker mit Haselnüssen").
    """
    front, *behind = _WITHOUT_RE.split(part)
    for text in behind:
        words = text.split()
        while len(words) > 1 and (words[0].lower() in _ARTICLES or only_describes(words[0])):
            del words[0]
        front += " ".join(words[1:])
    return front


def _food_left_out(
    part: str, name: str, name_of: Callable[[str], str], *, has_capitals: bool
) -> str:
    if not part or is_size(part) or keeps_the_food(part):
        return ""
    if has_capitals and only_says_how(part):
        return ""
    text = _drop_what_is_not_in_it(take_amount(part)[2])
    words = (word.strip(".,;:!?*\"'") for word in text.split())
    missing = " ".join(
        word
        for word in words
        if word and not _is_no_food(word, name) and not _is_in(word, name, name_of)
    )
    return name_of(missing) or missing.lower()


def _is_no_food(word: str, name: str) -> bool:
    small = word.lower()
    if small in _FRUIT_PARTS:
        return names_fruit(name)
    if word != small and small in _FOOD_WITH_A_CAPITAL:
        return False
    return (
        small in _NO_FOOD
        or not has_letter(word)
        or only_describes(word)
        or keeps_the_food(word)
        or _is_unit(word)
    )


def _is_unit(word: str) -> bool:
    # "Prise" is a unit by its capital only, also on a line typed small.
    return any(
        unit is not None and not rest
        for _, unit, rest in (take_amount(f"1 {one}") for one in (word, word.capitalize()))
    )


def _is_in(word: str, name: str, name_of: Callable[[str], str]) -> bool:
    if word.endswith("-"):  # "Zitronen- und Orangensaft" is written out in the name
        return re.search(rf"(?<!\w){re.escape(word[:-1].lower())}", name) is not None
    return any(
        re.search(rf"(?<!\w)(?:räucher)?{re.escape(one)}(?!\w)", name)
        for one in (word.lower(), name_of(word))
        if one
    )
