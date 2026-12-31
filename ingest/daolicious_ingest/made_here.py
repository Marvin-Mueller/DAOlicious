"""made_here.py -- Which parts of a dish the steps visibly make, so no list has to name them.

A gluten-free loaf is baked here though "Brot" holds gluten, so for these ``mentioned_foods`` skips
the comparison by load. That drops the food for good: every rule wants a sentence that says it was
made. Whatever could be bought just as well goes to the scorer (ADR 0097).
"""

from __future__ import annotations

import re
from collections.abc import Sequence, Set

from daolicious_ingest.amount_units import line_grams
from daolicious_ingest.departments import A_OR_ONE, PLURAL_ENDINGS, normalize
from daolicious_ingest.mentioned_words import (
    BAKED_OF_RE,
    BAKED_RE,
    BAKING_RE,
    BREAD_RE,
    BROTH_POWDER_RE,
    DOUGH_GRAMS,
    DOUGH_WORKED_RE,
    FLOUR_RE,
    FREEZING_RE,
    HEADING_START_RE,
    INTO_ONE_RE,
    INTO_SHAPE_RE,
    LEFTOVER_RE,
    MAKING_RE,
    MEAT_BOILED_RE,
    OF_A_DOUGH_RE,
    PACKET_RE,
    PART_RE,
    SENTENCE_RE,
    SERVED_WITH_RE,
    SHAPED_RE,
    SHAPING_RE,
    SPANISH_OMELETTE_RE,
    WARMED_RE,
    WORD_RE,
)
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.step_foods import foods_in, names_food

SHORTEST_FOOD = 3


def sentences(step: str) -> list[str]:
    return [part.strip() for part in SENTENCE_RE.split(step) if part.strip()]


def made_here(
    title: str, lines: Sequence[str], steps: list[str], listed: Set[str], dish: set[str]
) -> set[str]:
    """The parts of the dish a step makes: a heading, "zu einem Pesto mixen", "Guetzli backen"."""
    floury = has_flour_for_a_dough(lines)
    worked = any(DOUGH_WORKED_RE.search(s) for step in steps for s in sentences(step))
    dough = floury or (worked and any(map(FLOUR_RE.search, listed)))
    made: set[str] = set()
    boiled = bought = False
    for step in steps:
        for sentence in sentences(step):
            for start, end in foods_in(sentence):
                word = normalize(sentence[start:end])
                before, after = sentence[:start], sentence[end:]
                if word == "bruehe":
                    # Bought once is bought: a broth named before the meat is boiled, or as powder.
                    bought = bought or not boiled or bool(BROTH_POWDER_RE.search(before))
                elif _is_heading(step, sentence, before, after):
                    if _is_part_of_listed(word, listed) and (
                        not BAKED_RE.match(word) or could_bake(word, listed, dough=dough)
                    ):
                        made.add(word)
                elif (
                    makes_into(before, word, after, listed)
                    or (
                        dough
                        and _bakes(sentence, word, after, dish, worked=worked)
                        and (not WARMED_RE.search(sentence) or (floury and worked))
                        and (not SERVED_WITH_RE.search(before) or is_dish(word, dish))
                    )
                    or (
                        word in {"glace", "eis"}
                        and not SERVED_WITH_RE.search(before)
                        and not LEFTOVER_RE.search(before)
                        and FREEZING_RE.match(after)
                    )
                ):
                    made.add(word)
            boiled = boiled or bool(MEAT_BOILED_RE.search(sentence))
    if boiled and not bought:
        made.add("bruehe")
    if SPANISH_OMELETTE_RE.search(title):
        made.add("tortilla")
    return {form for word in made for form in forms_of(word)}


def has_flour_for_a_dough(lines: Sequence[str]) -> bool:
    """Whether a line has more flour than a sauce or a board needs, or a dough itself."""
    for line in lines:
        flour = [word for word in WORD_RE.findall(line) if FLOUR_RE.search(normalize(word))]
        if any(normalize(word).endswith("teig") for word in flour):
            return True
        if flour and line_grams(parse_ingredient(line)) >= DOUGH_GRAMS:
            return True
    return False


def makes_into(before: str, word: str, after: str, listed: Set[str]) -> bool:
    """ "Zu einem Pesto mixen", "zu Spaghetti drehen"."""
    if INTO_ONE_RE.search(before) and MAKING_RE.match(after):
        return _is_part_of_listed(word, listed)
    return bool(
        INTO_SHAPE_RE.search(before)
        and SHAPING_RE.match(after)
        and (_is_part_of_listed(word, listed) or SHAPED_RE.search(word))
    )


def _bakes(sentence: str, word: str, after: str, dish: set[str], *, worked: bool) -> bool:
    return (
        bool(BAKED_RE.match(word))
        and (worked or not OF_A_DOUGH_RE.match(word))
        and not PACKET_RE.search(sentence)
        and (is_dish(word, dish) or bool(BAKING_RE.match(after)))
    )


def could_bake(word: str, listed: Set[str], *, dough: bool) -> bool:
    """Whether the list has what *word* is baked of. Eggs and nuts make biscuits, but no bread."""
    return dough or (
        not BREAD_RE.search(word)
        and any(BAKED_OF_RE.search(other) and not FLOUR_RE.search(other) for other in listed)
    )


def _is_part_of_listed(word: str, listed: Set[str]) -> bool:
    """Whether *word* is a part of a dish that names no food of its own the list does not have: with
    no peanuts listed, "zu einer Erdnusssauce rühren" still names them."""
    part = PART_RE.search(word)
    if not part:
        return False
    first = word[: part.start()]
    return (
        len(first) < SHORTEST_FOOD
        or not names_food(first)
        or any(other.startswith(first) for other in listed)
        or has_food(first, listed)
    )


def is_dish(word: str, dish: set[str]) -> bool:
    """ "Die Muffins" of the "Apfelmuffins"."""
    return bool(PART_RE.search(word)) and any(
        name.endswith(form) for name in dish for form in forms_of(word) if len(form) > SHORTEST_FOOD
    )


def _is_heading(step: str, sentence: str, before: str, after: str) -> bool:
    """ "Pesto", "Für die Marinade:". "Mit Pesto servieren" is a step, with or without full stop."""
    alone = sentence == step.strip()
    return alone and bool(HEADING_START_RE.match(before)) and after.strip() in {"", ":"}


def has_food(word: str, listed: Set[str]) -> bool:
    if word == "kirsch":
        return word in listed  # the spirit, not one of the "Kirschen"
    return any(forms_of(word) & forms_of(other) for other in listed)


def forms_of(word: str) -> frozenset[str]:
    """The word and what it may be in the singular: "aepfel" and "apfel"."""
    if word == "eis" or word in A_OR_ONE:
        return frozenset({word})  # not several of an "Ei"
    stems = {word} | {
        word.removesuffix(ending)
        for ending in PLURAL_ENDINGS
        if ending and len(word.removesuffix(ending)) > 1
    }
    return frozenset(
        stems
        | {re.sub(r"(?<=[aou])e", "", stem) for stem in stems if len(stem) > SHORTEST_FOOD + 1}
    )
