"""mention_kind.py -- How much of the list may explain a food only a step or the title names.

The kinds are described in ``mentioned_foods``; the scorer compares by them (``MentionedFoods``).
"""

from __future__ import annotations

from collections.abc import Sequence
from dataclasses import dataclass

from daolicious_ingest.departments import department_of, normalize
from daolicious_ingest.made_here import could_bake, forms_of, is_dish, sentences
from daolicious_ingest.mentioned_words import (
    BAKED_RE,
    BARE_START_RE,
    BOUGHT_UNLESS_MADE_RE,
    BREAD_RE,
    FOR_IT_RE,
    KIND_RE,
    NEVER_MADE_RE,
    NOODLE_RE,
    OFTEN_BOUGHT_RE,
    PACKET_RE,
    PART_RE,
    PREPARED_RE,
    SERVED_BARE_RE,
    SERVING_RE,
    SIDE_RE,
    WORD_RE,
)
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.step_foods import foods_in, is_unlisted

FOOD, PART, KIND = "food", "part", "kind"
#: Shelves that hold one kind of food each: "Fisch" is the "Seeteufel" of the list. Flour, noodles
#: and fish sauce share one.
_ONE_KIND_EACH = frozenset({"produce", "meat-fish", "dairy", "spices"})


@dataclass(frozen=True)
class Recipe:
    """What the mentions are compared with."""

    title: str
    lines: Sequence[str]
    steps: Sequence[str]
    #: The plain words of all lines.
    listed: set[str]
    #: The words for the dish itself.
    dish: set[str]
    #: Whether there is flour enough for a dough, or a dough.
    floury: bool


def kind_in_title(food: str, listed: set[str]) -> str:
    """A title names the dish and seldom an ingredient word for word ("Erdnuss-Nudeln" with peanut
    butter), so any line may be meant. Only flour is no reason to take noodles for listed."""
    noodles = NOODLE_RE.search(normalize(food)) and not any(map(NOODLE_RE.search, listed))
    return FOOD if noodles else KIND


def kind_in_step(food: str, before: str, after: str, recipe: Recipe) -> str:
    """*before* and *after* are the rest of the sentence."""
    plain = normalize(food).split()[-1]
    if NEVER_MADE_RE.search(plain):
        return FOOD
    if is_dish(plain, recipe.dish):
        # Bread the steps do not bake may be bought, so what it may hold counts.
        bread = PART if recipe.floury else FOOD
        return bread if BREAD_RE.search(plain) else KIND
    if _is_head(food, recipe.title) or KIND_RE.match(plain) or not is_unlisted(food, recipe.listed):
        return KIND
    if not PART_RE.search(plain):
        return FOOD
    bought = (
        has_nothing_to_bake(plain, recipe)
        or (BOUGHT_UNLESS_MADE_RE.search(plain) and not _says_how(plain, recipe.steps))
        or (OFTEN_BOUGHT_RE.search(plain) and _is_served_bare(before, after))
    )
    return FOOD if bought else PART


def _is_served_bare(before: str, after: str) -> bool:
    """ "Mit Glace servieren", "Glace dazu reichen": no "the" says that it is there already."""
    return bool(
        SERVED_BARE_RE.search(before) or (BARE_START_RE.match(before) and SERVING_RE.search(after))
    )


def _says_how(plain: str, steps: Sequence[str]) -> bool:
    """Whether a sentence tells how *plain* is made: "Für die Bouillon das Gemüse auskochen"."""
    return any(
        not forms_of(plain).isdisjoint(forms_of(normalize(sentence[start:end])))
        and not PACKET_RE.search(sentence)
        and (FOR_IT_RE.search(sentence[:start]) or PREPARED_RE.match(sentence[end:]))
        for step in steps
        for sentence in sentences(step)
        for start, end in foods_in(sentence)
    )


def has_nothing_to_bake(plain: str, recipe: Recipe) -> bool:
    return bool(BAKED_RE.match(plain)) and not could_bake(plain, recipe.listed, dough=recipe.floury)


def _is_head(food: str, title: str) -> bool:
    """Whether *food* is what the title calls the dish: "Falafel". Noodles are bought."""
    side = SIDE_RE.search(title)
    words = WORD_RE.findall(title[: side.start()] if side else title)
    plain = normalize(food)
    return (
        bool(words)
        and not NOODLE_RE.search(plain)
        and not forms_of(plain).isdisjoint(forms_of(normalize(words[-1])))
    )


def among_lines(food: str, recipe: Recipe) -> tuple[str, ...] | None:
    """The lines a general word the list has no name for can mean: "Fisch" the ones of its shelf.
    None for all lines: the dish itself, and a word that ``is_unlisted`` found in a line."""
    if not KIND_RE.match(normalize(food)) or not is_unlisted(food, recipe.listed):
        return None
    shelf = department_of(food)
    noodles = NOODLE_RE.search(normalize(food))
    names = [parse_ingredient(line).name for line in recipe.lines]
    return tuple(
        name
        for name in names
        if (
            any(NOODLE_RE.search(normalize(word)) for word in WORD_RE.findall(name))
            if noodles
            else shelf in _ONE_KIND_EACH and department_of(name) == shelf
        )
    )
