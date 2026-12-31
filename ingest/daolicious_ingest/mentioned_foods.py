"""mentioned_foods.py -- Foods the steps or the title name and no ingredient line has (ADR 0097).

"Mit Erdnüssen bestreuen" in a recipe that lists no peanuts: the scorer rates such a food like a
line of its own, or the recipe would suit a person with a peanut allergy. The lines stay as the
recipe wrote them; a mention only becomes a flag.

Two parts decide whether the list already covers a mention:

- **here, by name**: the same word, a stand-in under its everyday name ("Milch" for "Hafermilch"),
  what a step visibly makes ("zu einem Pesto mixen", "die Guetzli backen"), and foods a sentence
  rules out. That a recipe could make it is not enough: with starch in the list, "mit Brot
  servieren" still means bought bread;
- **in the scorer, by load** (``MentionedFoods`` in the domain): whatever the names only suggest.
  "Nüsse" are the "Walnüsse" of the list but not its "Muskatnuss", and only the knowledge base
  knows that. ``kind`` says how much of the list may explain the mention:

  - ``food``: only a line with the same food. Flour may be replaced and leaves the spaghetti of
    the step what they are, so the same trait explains nothing. What is bought as often as made is
    one too where nothing says that it was made ("mit Pesto servieren");
  - ``part``: all lines together ("Glace" of cream and eggs), with what it may hold;
  - ``kind``: the lines it means (``among``, all for the dish itself), only what it surely holds:
    the word is general, reads like a line ("Hackfleisch" for "Rindshackfleisch") or is the dish
    ("das Curry"), so what other sorts may hold says nothing.

When in doubt a mention stays: too much is a wrong "with changes", too little a wrong "suits".
"""

from __future__ import annotations

import re
from collections.abc import Iterator, Sequence, Set
from dataclasses import dataclass, replace
from typing import Any

from daolicious_ingest.cooking_context import detect_context
from daolicious_ingest.departments import normalize
from daolicious_ingest.heat_state import detect_heat
from daolicious_ingest.listed_as import (
    GENERAL_NOODLES,
    has_free_noodles,
    is_broth_of_list,
    join_hyphened_broths,
)
from daolicious_ingest.made_here import (
    SHORTEST_FOOD,
    forms_of,
    has_flour_for_a_dough,
    has_food,
    is_dish,
    made_here,
    makes_into,
    sentences,
)
from daolicious_ingest.mention_kind import (
    FOOD,
    KIND,
    PART,
    Recipe,
    among_lines,
    has_nothing_to_bake,
    kind_in_step,
    kind_in_title,
)
from daolicious_ingest.mentioned_words import (
    ADDING_RE,
    ASIDE_RE,
    BAKING_WEIGHT_RE,
    BLIND_BAKING_RE,
    CALLED,
    CHOICE_RE,
    COMPOUND_RE,
    CUT_RE,
    DATIVE_RE,
    EGG_DISHES_AND_PARTS,
    FREE_WORD_RE,
    GIVEN_UP_RE,
    GIVING_UP_RE,
    GONE_RE,
    KERNELS_RE,
    LEFT_OUT_RE,
    LIKE_RE,
    MAY_RE,
    MOCK_RE,
    NEVER_MADE_RE,
    NO_ADJECTIVE_RE,
    NOT_OF_ITS_FIRST_WORD_RE,
    ONE_OF_ITS_OWN_RE,
    OR_WORD_RE,
    PAN_DISH_RE,
    PART_RE,
    PHRASE_RE,
    ROW_GOES_ON_RE,
    RULED_OUT_RE,
    RULED_OUT_ROW_RE,
    SIDE_RE,
    SIZED_RE,
    SPANISH_OMELETTE_RE,
    SPICED_RE,
    WEIGHTS_HANDLED_RE,
    WORD_OR_RE,
    WORD_RE,
)
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.step_foods import foods_in, names_food
from daolicious_ingest.suspended_compounds import write_out

STEP = "step"
TITLE = "title"
#: The ``source_url`` of a recipe the household wrote itself.
OWN = "manual"
GARNISH, SUPPORTING = "garnish", "supporting"


@dataclass(frozen=True)
class _Mention:
    """One food as a sentence writes it."""

    food: str
    #: With its describing words, as an ingredient line would have it.
    phrase: str
    where: str
    kind: str
    #: As a list would write it, for people to read.
    called: str
    aside: bool = False
    #: The lines a ``kind`` can mean, by canonical name; None = all.
    among: tuple[str, ...] | None = None


def mentioned_foods(
    title: str,
    lines: Sequence[str],
    instructions: Sequence[str],
    *,
    with_title: bool = True,
    own: bool = False,
) -> list[dict[str, Any]]:
    """The scorer input for every food only the steps or the title name.

    *with_title* is off where the text was written for other people than its title: the variant of
    "Erdnuss-Poulet" without peanuts keeps the name. *own* is a recipe of the household: titled with
    nothing but a food, it says what it stands for ("Unser Quark").
    """
    listed = _words_of_lines(lines)
    steps = [write_out(step) for step in instructions if step and step.strip()]
    dish = _dish_of(title, listed)
    recipe = Recipe(title, lines, steps, listed, dish, has_flour_for_a_dough(lines))
    made = made_here(title, lines, steps, listed, dish)
    noodles = GENERAL_NOODLES if has_free_noodles(lines) else frozenset()
    found: dict[str, _Mention] = {}
    for mention in _in_steps(recipe, steps, made | noodles):
        _keep(found, mention)
    if with_title and not (own and _is_name_of_one_food(title)):
        for mention in _in_title(recipe, noodles):
            if mention.phrase.lower() not in found:
                _keep(found, mention)
    names = {parse_ingredient(line).name for line in lines}
    entries = _one_role_per_food([_entry(mention, steps) for mention in found.values()])
    return [entry for entry in entries if entry["canonical_name"] not in names]


def _one_role_per_food(entries: list[dict[str, Any]]) -> list[dict[str, Any]]:
    """The scorer keeps one flag for all wordings of a food: cheese that is also stirred in is no
    garnish."""
    needed = {entry["food"] for entry in entries if entry["role"] != GARNISH}
    return [entry | {"role": SUPPORTING} if entry["food"] in needed else entry for entry in entries]


def _keep(found: dict[str, _Mention], mention: _Mention) -> None:
    """One per wording ("glutenfreies Brot" and "Brot" are two), an aside only if all are."""
    first = found.setdefault(mention.phrase.lower(), mention)
    found[mention.phrase.lower()] = replace(first, aside=first.aside and mention.aside)


def _entry(mention: _Mention, steps: list[str]) -> dict[str, Any]:
    name = parse_ingredient(mention.phrase).name or mention.food.lower()
    context = detect_context(mention.phrase, name, steps)
    return {
        "raw": mention.phrase,
        "canonical_name": name,
        "called": mention.called,
        "listed": None if " oder " in mention.called else mention.called.lower(),
        "food": min(map(_key, mention.called.split(" oder "))),
        "among": None if mention.among is None else list(mention.among),
        "role": GARNISH if mention.aside else SUPPORTING,
        "context": context,
        "heat": detect_heat(mention.phrase, name, context, steps),
        "named_in": mention.where,
        "kind": mention.kind,
    }


def _key(called: str) -> str:
    """The same for every wording of a food: "Eier" and "Ei", "Erdnüsse" and "Erdnusskerne"."""
    plain = KERNELS_RE.sub("", normalize(called))
    # The "s" of "Erdnuss" is no plural.
    forms = {form for form in forms_of(plain) if not (plain.endswith("ss") and form == plain[:-1])}
    return min(forms, key=lambda form: (len(form), form))


def _words_of_lines(lines: Sequence[str]) -> set[str]:
    words = {
        normalize(word)
        for line in lines
        for word in WORD_RE.findall(LEFT_OUT_RE.sub(" ", join_hyphened_broths(write_out(line))))
    }
    return words | {CUT_RE.sub("", word) for word in words} - {""}


def _called(food: str) -> str:
    return DATIVE_RE.sub("", food[:1].upper() + food[1:])


def _dish_of(title: str, listed: set[str]) -> set[str]:
    """The words for the dish itself: of "Apfelmuffins mit Glace" the muffins, not the ice cream.

    A side named after a listed food is made of it: "mit Basilikum-Pesto".
    """
    side = SIDE_RE.search(title)
    dish = {normalize(word) for word in WORD_RE.findall(title[: side.start()] if side else title)}
    return dish | {
        normalize(kind)
        for of, kind in COMPOUND_RE.findall(title)
        if has_food(normalize(of), listed)
    }


def _in_steps(recipe: Recipe, steps: list[str], made: set[str]) -> Iterator[_Mention]:
    listed = recipe.listed
    free = " ".join(FREE_WORD_RE.findall(recipe.title))
    blind = any(BLIND_BAKING_RE.search(step) for step in steps)
    for sentence in (s for step in steps for s in sentences(step)):
        spans = [_whole(sentence, span) for span in foods_in(sentence)]
        # Only what is said of the weights: pulses may go onto the baked case as well.
        weighed = blind and bool(
            BLIND_BAKING_RE.search(sentence) or WEIGHTS_HANDLED_RE.search(sentence)
        )
        open_spans = [
            span for span in spans if not _is_no_mention(sentence, span, listed, weighed=weighed)
        ]
        skip = False
        for i, (start, end) in enumerate(open_spans):
            food = sentence[start:end]
            if skip:
                skip = False
                continue
            covered = _is_covered(food, sentence, listed, made)
            phrase = _phrase(sentence, start, end)
            kind, called = (
                kind_in_step(food, sentence[:start], sentence[end:], recipe),
                _called(food),
            )
            if is_dish(normalize(food).split()[-1], recipe.dish):
                phrase = f"{free} {phrase}".strip()
            after = open_spans[i + 1] if i + 1 < len(open_spans) else None
            if after and CHOICE_RE.match(sentence[end : after[0]]):
                # "Mit Butter oder Öl ausstreichen": one of the two is enough.
                skip = True
                if covered or _is_covered(sentence[after[0] : after[1]], sentence, listed, made):
                    continue
                phrase += sentence[end : after[1]]
                called += f" oder {_called(sentence[after[0] : after[1]])}"
            elif covered or _has_other_choice(sentence, start, end, listed):
                continue
            among = among_lines(food, recipe) if kind == KIND else None
            yield _Mention(food, phrase, STEP, kind, called, bool(ASIDE_RE.search(sentence)), among)


def _has_other_choice(sentence: str, start: int, end: int, listed: set[str]) -> bool:
    """ "Mit Butter oder Öl": oil is on every shelf and no food of ``foods_in``, but enough."""
    others = (OR_WORD_RE.match(sentence[end:]), WORD_OR_RE.search(sentence[:start]))
    return any(has_food(normalize(other[1]), listed) for other in others if other)


def _in_title(recipe: Recipe, noodles: frozenset[str]) -> Iterator[_Mention]:
    title, listed = recipe.title, recipe.listed
    free = " ".join(FREE_WORD_RE.findall(title))
    side = SIDE_RE.search(title)
    in_a_pan = [
        word.span() for word in WORD_RE.finditer(title) if PAN_DISH_RE.search(normalize(word[0]))
    ]
    for start, end in sorted({*foods_in(title), *in_a_pan}):
        food = title[start:end]
        if _is_no_mention(title, (start, end), listed) or SPANISH_OMELETTE_RE.match(title[start:]):
            continue
        plain, kind = normalize(food), kind_in_title(food, listed)
        if NEVER_MADE_RE.search(plain) and side and start >= side.end():
            kind = FOOD
        elif part := PAN_DISH_RE.search(plain) or PART_RE.search(plain):
            # "Erdnusssuppe" names peanuts. "Pizza" is the dish and nothing the list has to have,
            # but "mit Mayonnaise" is.
            first = plain[: part.start()]
            if len(first) >= SHORTEST_FOOD and names_food(first):
                if any(word.startswith(first) for word in listed):
                    continue
                food = _first_letters(food, first)
            elif side and start >= side.end():
                kind = KIND if is_dish(plain.split()[-1], recipe.dish) else PART
                if kind == PART and has_nothing_to_bake(plain, recipe):
                    kind = FOOD
            elif not has_nothing_to_bake(plain, recipe):
                continue
        if NOT_OF_ITS_FIRST_WORD_RE.match(plain) or _is_covered(food, title, listed, noodles):
            continue
        yield _Mention(food, f"{free} {food}".strip(), TITLE, kind, _called(food))


def _is_name_of_one_food(title: str) -> bool:
    """ "Unser Quark". "Erdnusskuchen", "Erdnuss-Poulet" and "Reis mit Quark" are dishes."""
    spans = list(foods_in(title))
    if len(spans) != 1 or spans[0][1] != len(title.rstrip()) or SIDE_RE.search(title):
        return False
    start, end = spans[0]
    words = [normalize(word) for word in WORD_RE.findall(title)]
    plain = normalize(title[start:end])
    return (
        "-" not in title
        and not any(PART_RE.search(word) or PAN_DISH_RE.search(word) for word in words)
        # "Erdnussbutter" names two foods.
        and not any(names_food(plain[:cut]) for cut in range(SHORTEST_FOOD, len(plain) - 2))
    )


def _first_letters(food: str, first: str) -> str:
    """The letters of *food* that *first* is the plain spelling of ("Käsesuppe", "kaese")."""
    return next((food[:i] for i in range(1, len(food)) if normalize(food[:i]) == first), food)


def _whole(sentence: str, span: tuple[int, int]) -> tuple[int, int]:
    """With what a hyphen puts in front ("Cashew-Parmesan"), without the cut ("Brotscheiben")."""
    start, end = span
    front = re.search(r"(?:[^\W\d_]+-)+$", sentence[:start])
    food = sentence[start:end]
    if (cut := CUT_RE.search(normalize(food))) and names_food(
        first := normalize(food)[: cut.start()]
    ):
        end = start + len(_first_letters(food, first))
    return (start - len(front[0]) if front else start), end


def _is_no_mention(
    sentence: str, span: tuple[int, int], listed: set[str], *, weighed: bool = False
) -> bool:
    before, after = sentence[: span[0]], sentence[span[1] :]
    return bool(
        _is_ruled_out(before)
        or _is_ruled_out_in_a_row(before, after)
        or LIKE_RE.search(before)
        or MOCK_RE.search(before)
        or SIZED_RE.match(after)
        or _is_given_up(before, after)
        # "Braten." and "Braten, bis …" say what to do.
        or (sentence[slice(*span)] == "Braten" and not before.strip())
        or (weighed and BAKING_WEIGHT_RE.search(normalize(sentence[slice(*span)])))
        or makes_into(before, normalize(sentence[slice(*span)]), after, listed)
    )


def _is_ruled_out(before: str) -> bool:
    """ "Statt der Butter". "Statt Rosinen Erdnüsse verwenden" adds the second food."""
    out = RULED_OUT_RE.search(before)
    return out is not None and not any(map(names_food, WORD_RE.findall(out[0])))


def _is_given_up(before: str, after: str) -> bool:
    """ "Butter weglassen", "auf Butter verzichten". "Butter kann man weglassen" and
    "auf Butter kann verzichtet werden" name it."""
    gone = GONE_RE.match(after)
    if gone is None and GIVEN_UP_RE.search(before):
        gone = GIVING_UP_RE.match(after)
    return gone is not None and not MAY_RE.search(before) and not MAY_RE.search(gone[0])


def _is_ruled_out_in_a_row(before: str, after: str) -> bool:
    """ "Ohne Erdnüsse, Mandeln oder Haselnüsse". Only foods in between and an "oder" make a row:
    "Ohne Rühren, Butter oder Öl zugeben" adds butter, and "Ohne Pilze, Butter oder Öl zugeben"
    may."""
    row = RULED_OUT_ROW_RE.search(before)
    return bool(
        row
        and all(names_food(word) for word in WORD_RE.findall(row["foods"]) if word[0].isupper())
        and (row["last"] or ROW_GOES_ON_RE.match(after))
        and not ADDING_RE.search(after)
    )


def _is_covered(food: str, sentence: str, listed: set[str], made: Set[str]) -> bool:
    """Whether the list has *food* by name. What only looks like it is left to the scorer."""
    words = normalize(food).split()
    if not words or all(has_food(word, listed) for word in words):
        return True
    plain = words[-1]
    if plain in EGG_DISHES_AND_PARTS and has_food("ei", listed):
        return True
    if SPICED_RE.match(plain) and has_food("butter", listed):
        return True
    if not made.isdisjoint(forms_of(plain)) or _is_of_two_listed(plain, listed):
        return True
    if is_broth_of_list(plain, listed):
        return True
    return not ONE_OF_ITS_OWN_RE.search(sentence) and any(
        called.search(plain) and any(map(kind.search, listed)) for called, kind in CALLED
    )


def _is_of_two_listed(word: str, listed: set[str]) -> bool:
    """ "Salbeibutter" of a recipe with sage and butter."""
    return any(
        has_food(word[:cut], listed) and has_food(word[cut:], listed)
        for cut in range(3, len(word) - 2)
    )


def _phrase(sentence: str, start: int, end: int) -> str:
    """The food with its describing words: "geriebenen Parmesan"."""
    before = PHRASE_RE.search(sentence[:start])
    words = (before[0] if before else "").split()
    kept = [w for w in words if not NO_ADJECTIVE_RE.match(w) and not names_food(w)]
    return " ".join([*kept, sentence[start:end]])
