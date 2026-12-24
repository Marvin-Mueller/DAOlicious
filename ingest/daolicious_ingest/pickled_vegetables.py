"""Vegetables a line calls pickled ("rote Zwiebeln, sauer eingelegt", "eingelegte Paprika").

The twin of PickledVegetables.cs, which rates the names: both know the same vegetables, media and
describing words.
"""

from __future__ import annotations

import re
from collections.abc import Callable

from daolicious_ingest.pickled_patterns import (
    AND_MORE_RE,
    BEHIND_A_COMMA_RE,
    BEHIND_RE,
    DESCRIBING_RE,
    FIRST_DESCRIBING_RE,
    FRESH_RES,
    HOW_LONG_RE,
    IN_A_LIST_RE,
    IN_ANOTHER_RE,
    IN_FRONT_RE,
    JOINED_BRACKET_RE,
    JOINED_IN_FRONT_RE,
    JOINED_RE,
    JOINING_RE,
    KIND_RES,
    LAID_IN_A_FOOD_RE,
    LAID_IN_HARMLESS_RE,
    LAID_IN_RE,
    LAST_FOOD_RE,
    MEDIUM_IN_FRONT_RE,
    NEXT_PART_RE,
    NO_FOOD_RE,
    NOT_FRESH_RE,
    NOTE_IN_FRONT_RE,
    ONLY_DESCRIBING_RE,
    OTHER_FOOD_PICKLED_RE,
    PACK_RE,
    PICKLING_RE,
    PLAIN_RE,
    RED_BEET_RE,
    SAID_PICKLED_RE,
    SECOND_PICKLE_RE,
    SOAKED_RE,
    WITHOUT_RE,
    WORD_RE,
)


def only_soaked(line: str) -> bool:
    """Is the food only soaked, by the words around "eingelegt" ("in Buttermilch")?"""
    said = LAID_IN_RE.search(line)
    if said is None or SAID_PICKLED_RE.search(line[: said.start()] + " "):
        return False
    behind = line[said.end() :]
    match = SOAKED_RE.match(behind)
    if match is None or PICKLING_RE.search(WITHOUT_RE.sub("", behind)):
        return False
    return not match["water"] or PLAIN_RE.fullmatch(behind, match.end()) is not None


def pickled_in_front(text: str, written: str) -> str | None:
    """ "Rote Zwiebeln, sauer eingelegt" as "eingelegte rote zwiebeln", else None.

    ``written`` is the text with its brackets ("eingelegt in Wasser (mit Essig)").
    """
    match = BEHIND_A_COMMA_RE.match(FIRST_DESCRIBING_RE.sub("", text))
    if match is None or only_soaked(written):
        return None
    return _pickled(match).lower()


def joined_with_and(line: str) -> str:
    """The line with every joining word, "/" and "(oder …)" written as "und"."""
    line = JOINED_BRACKET_RE.sub(r" und \1 ", " ".join(line.split()))
    line = " ".join(JOINING_RE.sub(" und ", " ".join(line.split())).split())
    # What is left of "2 kleine + 1 grosse Zwiebel" once the parser took the size word in front.
    return re.sub(r"^(?:und|\+) (?:\d+ )?", "", line, flags=re.IGNORECASE)


def offers_another_medium(line: str, name: str) -> bool:
    """Is what a pickled vegetable's line offers in brackets only what it lies in?"""
    return pickled_vegetable(name) is not None and MEDIUM_IN_FRONT_RE.search(line) is not None


def names_a_second_pickle(note: str) -> bool:
    """Does the bracket of "Gurken (und Sellerie, eingelegt)" name another food?"""
    return SECOND_PICKLE_RE.match(note) is not None


def pickles_only_the_choice(line: str) -> bool:
    """Is the vegetable a line offers in brackets the pickled one, not the food in front?"""
    return OTHER_FOOD_PICKLED_RE.search(line) is not None


def pickle_in_a_list(text: str, written: str, name_of: Callable[[str], str]) -> str | None:
    """The line with how its vegetable was pickled or soaked written in front, for reading a list.

    None for a line without such a vegetable, and for one where the medium would go without being
    read: with an unknown word in front ("spitze Paprika") the name does not rate as pickled.
    Both texts come from ``joined_with_and``; ``name_of`` gives the name of one piece.

    "Zwiebeln, eingelegt in Essig, Zucker und Salz, Tomaten" lists onions and tomatoes, so what
    pickles goes with the onions. Milk or wine is a food of its own and stays in the list.
    """
    match = IN_A_LIST_RE.search(text)
    if match is None:
        return None
    front = text[: match.start()]
    pickled = f"{_pickled_with(front)}{_pickled(match)}"
    if not _reads_as_pickled(re.split(r"[,;]\s", pickled)[-1], name_of):
        return None
    behind = IN_ANOTHER_RE.sub(r"\g<another>", text[match.end() :])
    laid = LAID_IN_HARMLESS_RE.match(behind)
    if laid:
        behind = behind[laid.end() :]
    elif laid := LAID_IN_A_FOOD_RE.match(behind):
        behind = f", {laid['medium']}{behind[laid.end() :]}"
    behind = HOW_LONG_RE.sub("", behind)
    # "In Reisessig und Sojasauce": what is left there is no part of the vinegar.
    behind = NEXT_PART_RE.sub(", ", AND_MORE_RE.sub(", ", behind))
    if not only_soaked(written):
        return f"{pickled}{behind}"
    # As a list, because "gurke und 1 zwiebel" would keep the amount in its name.
    front = JOINED_IN_FRONT_RE.sub(lambda m: f", {m['amount']}" if m["amount"] else m[0], front)
    # "In Milch aus dem Glas": the milk is not read here, and nothing else would tell of it.
    return f"{front}{match['food']}{behind}" if laid or not behind.strip() else None


def is_understood(written: str, name: str, name_of: Callable[[str], str]) -> bool:
    """Does the name keep a line strict that ``pickle_in_a_list`` took the medium from?

    A pickled vegetable has to be read as one, whatever stands behind it by now ("eingelegte Gurken
    aus dem Keller" is not). A soaked one has nothing left that says so, and "in Milch und mit
    Rotwein abgelöscht" is only read when the wine is named. ``written`` has its brackets.
    """
    said = LAID_IN_RE.search(written)
    if said is None or not only_soaked(written):
        foods = JOINED_RE.split(name)
        named_pickled = [PACK_RE.sub("", food) for food in foods if LAID_IN_RE.search(food)]
        is_named = named_pickled or any("essiggurke" in food for food in foods)
        return bool(is_named) and all(pickled_vegetable(food) for food in named_pickled)
    notes = " ".join(NOTE_IN_FRONT_RE.findall(written[: said.start()]))
    named = set(WORD_RE.findall(name.lower()))
    words = _unread_words(notes, written[said.end() :])
    return all(
        word.lower() in named or named.issuperset(WORD_RE.findall(name_of(word)) or [word])
        for word in words
    )


def says_only_soaked(note: str, behind: str) -> bool:
    """Does a bracket only say that the food in front was soaked ("klein, eingelegt in Milch"), with
    nothing in it or ``behind`` it that could be another food?

    "Eingelegt in Milch und Sojasauce" and "(eingelegt in Milch), mit Sojasauce mariniert" are not.
    """
    said = LAID_IN_RE.search(note)
    if said is None or not only_soaked(note):
        return False
    # A bracket also describes without an ending: "klein", "rot".
    return all(
        DESCRIBING_RE.fullmatch(f"{word} ") or DESCRIBING_RE.fullmatch(f"{word}e ")
        for word in _unread_words(f"{note[: said.start()]} {behind}", note[said.end() :])
    )


def _unread_words(front: str, behind: str) -> list[str]:
    """The words around "eingelegt" and its medium that may name a food."""
    medium = SOAKED_RE.match(behind)
    rest = behind[medium.end() :] if medium else behind
    return WORD_RE.findall(NO_FOOD_RE.sub(" ", f"{front} {rest}"))


def _reads_as_pickled(piece: str, name_of: Callable[[str], str]) -> bool:
    name = name_of(piece)
    return pickled_vegetable((foods_of_pickled_line(name) or [name])[-1]) is not None


def _pickled(match: re.Match[str]) -> str:
    ending = "r" if match["er"] else "s" if match["es"] else ""
    return f"eingelegte{ending} {match['food']}"


def _tail(text: str) -> int:
    """Where to look for the last food: searching a long list from its start takes seconds."""
    return max(0, len(text) - 100)


def _pickled_with(front: str) -> str:
    """The foods joined to the pickled vegetable in front, as a list and the vegetables pickled."""
    behind = ""
    while joined := JOINED_IN_FRONT_RE.search(front, _tail(front)):
        front = front[: joined.start()]
        if ONLY_DESCRIBING_RE.search(f"{front} "):
            front = ONLY_DESCRIBING_RE.sub("", f"{front} ")
            break
        behind = f", {joined['amount']}{behind}"
        food = LAST_FOOD_RE.search(front, _tail(front))
        if food is None:
            break
        front, behind = front[: food.start()], f"{_pickled(food)}{behind}"
    return f"{front}{behind}"


def foods_of_pickled_line(name: str) -> list[str]:
    """The foods of a joined line with a pickled vegetable in it, each by its own name, else none.

    The word in front says it of every vegetable behind it: "eingelegte gurken und zwiebeln" are
    pickled gherkins and pickled onions.
    """
    foods = [f.strip() for f in JOINED_RE.split(name) if f.strip()]
    if len(foods) == 1 or not any(pickled_vegetable(f) for f in foods):
        return []
    named: list[str] = []
    in_front = False
    for food in foods:
        in_front = in_front or IN_FRONT_RE.fullmatch(food) is not None
        spread = f"eingelegte {food}"
        named.append(spread if in_front and IN_FRONT_RE.fullmatch(spread) else food)
    return named


def pickled_vegetable(name: str) -> tuple[str, str] | None:
    """The vegetable of a pickled one, as named and bare, or None: "eingelegte rote perlzwiebeln"
    is ("perlzwiebel", "zwiebel").

    Neither the pickling nor a colour may match a title: "Burger mit eingelegtem Rettich" is not
    about the onions on it, and "Rotes Curry" is not about red ones.
    """
    match = IN_FRONT_RE.fullmatch(name) or BEHIND_RE.fullmatch(name)
    if match is None:
        return None
    food = match["food"]
    bare = next(m for kind in KIND_RES if (m := kind.search(food)))
    return food[: bare.end()], bare.group()


def is_fresh(name: str, vegetable: str) -> bool:
    """Is a line, or a food in it, the bare ``vegetable``, a kind or a cut of it?

    "Hokkaidokürbis", "kürbiswürfel" and "kürbis und karotten" are for "kürbis"; "paprikapulver"
    is no pepper and "essiggurke" not fresh.
    """
    kinds = [
        fresh for kind, fresh in zip(KIND_RES, FRESH_RES, strict=True) if kind.search(vegetable)
    ]
    return any(
        fresh.fullmatch(word)
        for food in foods_of_pickled_line(name) or JOINED_RE.split(name)
        if not NOT_FRESH_RE.search(food)
        for word in RED_BEET_RE.sub("bete", food).split()
        for fresh in kinds
    )
