"""mentioned_foods.py -- Foods the steps or the title name and no ingredient line has (ADR 0097).

"Mit Erdnüssen bestreuen" in a recipe that lists no peanuts: the scorer rates such a food like a
line of its own, or the recipe would suit a person with a peanut allergy. The lines stay as the
recipe wrote them; a mention only becomes a flag.

Two parts decide whether the list already covers a mention:

- **here, by name**: the same word, a stand-in under its everyday name ("Milch" for "Hafermilch"),
  something the steps make themselves ("zu einem Pesto mixen"), and foods a sentence rules out;
- **in the scorer, by load** (``MentionedFoods`` in the domain): whatever the names only suggest.
  "Nüsse" are the "Walnüsse" of the list but not its "Muskatnuss", and only the knowledge base
  knows that. ``kind`` says how much of the list may explain the mention:

  - ``food``: one line alone has to carry its load ("Rahm" next to "Milch" is a second food);
  - ``part``: all lines together ("Glace" of cream and eggs), with what it may hold;
  - ``kind``: all lines together, only what it surely holds: the word is general or reads like a
    line ("Hackfleisch" for "Rindshackfleisch"), so what other sorts may hold says nothing.

When in doubt a mention stays: too much is a wrong "with changes", too little a wrong "suits".
"""

from __future__ import annotations

import re
from collections.abc import Iterator, Sequence
from dataclasses import dataclass, replace
from typing import Any

from daolicious_ingest.cooking_context import detect_context
from daolicious_ingest.departments import PLURAL_ENDINGS, normalize
from daolicious_ingest.heat_state import detect_heat
from daolicious_ingest.mentioned_words import (
    ASIDE_RE,
    BAKED_OF_RE,
    BAKED_RE,
    BAKING_WEIGHT_RE,
    BLIND_BAKING_RE,
    CALLED,
    CHOICE_RE,
    CUT_RE,
    DATIVE_RE,
    EGG_RE,
    FREE_WORD_RE,
    FREEZE_RE,
    INTO_RE,
    KIND_RE,
    LEFT_OUT_RE,
    LIKE_RE,
    MAKING_RE,
    MOCK_RE,
    NO_ADJECTIVE_RE,
    NOT_OF_ITS_FIRST_WORD_RE,
    OF_EGG_RE,
    ONE_OF_ITS_OWN_RE,
    OR_WORD_RE,
    PART_RE,
    PHRASE_RE,
    RULED_OUT_RE,
    SENTENCE_RE,
    SIZED_RE,
    SPANISH_OMELETTE_RE,
    SPICED_RE,
    WORD_OR_RE,
    WORD_RE,
)
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.step_foods import foods_in, is_unlisted, names_food
from daolicious_ingest.suspended_compounds import write_out

STEP = "step"
TITLE = "title"

HEADING_WORDS = 3
SHORTEST_FOOD = 3

FOOD, PART, KIND = "food", "part", "kind"


@dataclass(frozen=True)
class _Mention:
    """One food as a sentence writes it."""

    food: str
    #: With its describing words, as an ingredient line would have it.
    phrase: str
    where: str
    kind: str
    aside: bool = False


def mentioned_foods(
    title: str, lines: Sequence[str], instructions: Sequence[str], *, with_title: bool = True
) -> list[dict[str, Any]]:
    """The scorer input for every food only the steps or the title name.

    *with_title* is off where the text was written for other people than its title: the variant of
    "Erdnuss-Poulet" without peanuts keeps the name.
    """
    listed = _words_of_lines(lines)
    steps = [write_out(step) for step in instructions if step and step.strip()]
    made = _made_here(title, steps, listed)
    found: dict[str, _Mention] = {}
    for mention in _in_steps(steps, listed, made):
        _keep(found, mention)
    if with_title:
        for mention in _in_title(title, listed, made):
            if mention.phrase.lower() not in found:
                _keep(found, mention)
    names = {parse_ingredient(line).name for line in lines}
    return [
        entry for m in found.values() if (entry := _entry(m, steps))["canonical_name"] not in names
    ]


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
        "called": DATIVE_RE.sub("", name[:1].upper() + name[1:]),
        "role": "garnish" if mention.aside else "supporting",
        "context": context,
        "heat": detect_heat(mention.phrase, name, context, steps),
        "named_in": mention.where,
        "kind": mention.kind,
    }


def _words_of_lines(lines: Sequence[str]) -> set[str]:
    words = {
        normalize(word)
        for line in lines
        for word in WORD_RE.findall(LEFT_OUT_RE.sub(" ", write_out(line)))
    }
    return words | {CUT_RE.sub("", word) for word in words} - {""}


def _sentences(step: str) -> list[str]:
    return [part.strip() for part in SENTENCE_RE.split(step) if part.strip()]


def _made_here(title: str, steps: list[str], listed: set[str]) -> set[str]:
    """Parts of the dish the recipe makes itself: the dish, headings, "zu einem Pesto mixen"."""
    made = {normalize(word) for word in WORD_RE.findall(title)}
    for step in steps:
        for sentence in _sentences(step):
            words = WORD_RE.findall(sentence)
            if sentence == step.strip().rstrip(":") and len(words) <= HEADING_WORDS:
                made |= {normalize(word) for word in words} | {normalize(sentence)}
            for start, end in foods_in(sentence):
                if INTO_RE.search(sentence[:start]) and MAKING_RE.match(sentence[end:]):
                    made.add(normalize(sentence[start:end]))
    if any(FREEZE_RE.search(step) for step in steps):
        made |= {"glace", "eis"}
    if any("wasser" in step.lower() for step in steps):
        made |= {"bruehe"}  # what the meat or the bones were cooked in
    baked = any(BAKED_OF_RE.search(word) for word in listed)
    if baked or any(map(EGG_RE.match, listed)):
        made |= {
            normalize(word)
            for step in steps
            for word in WORD_RE.findall(step)
            if BAKED_RE.match(normalize(word))
        }
    eggs = any(EGG_RE.match(word) for word in listed)
    made -= {
        word
        for word in made
        if BAKED_RE.match(word) and not (baked or (eggs and OF_EGG_RE.match(word)))
    }
    if SPANISH_OMELETTE_RE.search(title):
        made.add("tortilla")
    return {
        form
        for word in made
        if PART_RE.search(word) or (SPICED_RE.match(word) and _has("butter", listed))
        for form in _forms(word)
    } | {word for word in made if " " in word}


def _in_steps(steps: list[str], listed: set[str], made: set[str]) -> Iterator[_Mention]:
    weighed = any(BLIND_BAKING_RE.search(step) for step in steps)
    for sentence in (s for step in steps for s in _sentences(step)):
        spans = [_whole(sentence, span) for span in foods_in(sentence)]
        open_spans = [span for span in spans if not _is_no_mention(sentence, span, weighed=weighed)]
        skip = False
        for i, (start, end) in enumerate(open_spans):
            food = sentence[start:end]
            if skip:
                skip = False
                continue
            covered = _is_covered(food, sentence, listed, made)
            phrase = _phrase(sentence, start, end)
            after = open_spans[i + 1] if i + 1 < len(open_spans) else None
            if after and CHOICE_RE.match(sentence[end : after[0]]):
                # "Mit Butter oder Öl ausstreichen": one of the two is enough.
                skip = True
                if covered or _is_covered(sentence[after[0] : after[1]], sentence, listed, made):
                    continue
                phrase += sentence[end : after[1]]
            elif covered or _has_other_choice(sentence, start, end, listed):
                continue
            yield _Mention(
                food, phrase, STEP, _kind_of(food, listed), bool(ASIDE_RE.search(sentence))
            )


def _has_other_choice(sentence: str, start: int, end: int, listed: set[str]) -> bool:
    """ "Mit Butter oder Öl": oil is on every shelf and no food of ``foods_in``, but enough."""
    others = (OR_WORD_RE.match(sentence[end:]), WORD_OR_RE.search(sentence[:start]))
    return any(_has(normalize(other[1]), listed) for other in others if other)


def _in_title(title: str, listed: set[str], made: set[str]) -> Iterator[_Mention]:
    free = " ".join(FREE_WORD_RE.findall(title))
    for start, end in foods_in(title):
        food = title[start:end]
        if _is_no_mention(title, (start, end)):
            continue
        plain = normalize(food)
        if part := PART_RE.search(plain):
            # "Erdnusssuppe" names peanuts, "Pizza" nothing the list has to have.
            first = plain[: part.start()]
            if BAKED_RE.match(plain) and plain not in made:
                first = plain
            if (
                len(first) < SHORTEST_FOOD
                or not names_food(first)
                or any(word.startswith(first) for word in listed)
            ):
                continue
            food = _first_letters(food, first) if first != plain else food
        if NOT_OF_ITS_FIRST_WORD_RE.match(plain) or _is_covered(food, title, listed, set()):
            continue
        yield _Mention(food, f"{free} {food}".strip(), TITLE, KIND)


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


def _is_no_mention(sentence: str, span: tuple[int, int], *, weighed: bool = False) -> bool:
    before, after = sentence[: span[0]], sentence[span[1] :]
    return bool(
        RULED_OUT_RE.search(before)
        or LIKE_RE.search(before)
        or MOCK_RE.search(before)
        or SIZED_RE.match(after)
        or (weighed and BAKING_WEIGHT_RE.search(normalize(sentence[slice(*span)])))
        or (INTO_RE.search(before) and MAKING_RE.match(after))
    )


def _is_covered(food: str, sentence: str, listed: set[str], made: set[str]) -> bool:
    """Whether the list has *food* by name. What only looks like it is left to the scorer."""
    words = normalize(food).split()
    if not words or all(_has(word, listed) for word in words):
        return True
    plain = words[-1]
    if not made.isdisjoint(_forms(plain) | {" ".join(words)}) or _is_of_two_listed(plain, listed):
        return True
    return not ONE_OF_ITS_OWN_RE.search(sentence) and any(
        called.search(plain) and any(map(kind.search, listed)) for called, kind in CALLED
    )


def _is_of_two_listed(word: str, listed: set[str]) -> bool:
    """ "Salbeibutter" of a recipe with sage and butter."""
    return any(
        _has(word[:cut], listed) and _has(word[cut:], listed) for cut in range(3, len(word) - 2)
    )


def _kind_of(food: str, listed: set[str]) -> str:
    plain = normalize(food)
    if KIND_RE.match(plain) or not is_unlisted(food, listed):
        return KIND
    return PART if PART_RE.search(plain) else FOOD


def _has(word: str, listed: set[str]) -> bool:
    if word == "kirsch":
        return word in listed  # the spirit, not one of the "Kirschen"
    return any(_forms(word) & _forms(other) for other in listed)


def _forms(word: str) -> frozenset[str]:
    """The word and what it may be in the singular: "aepfel" and "apfel"."""
    stems = {word} | {
        word.removesuffix(ending)
        for ending in PLURAL_ENDINGS
        if ending and len(word.removesuffix(ending)) > 1
    }
    return frozenset(
        stems
        | {re.sub(r"(?<=[aou])e", "", stem) for stem in stems if len(stem) > SHORTEST_FOOD + 1}
    )


def _phrase(sentence: str, start: int, end: int) -> str:
    """The food with its describing words: "geriebenen Parmesan"."""
    before = PHRASE_RE.search(sentence[:start])
    words = (before[0] if before else "").split()
    kept = [word for word in words if not NO_ADJECTIVE_RE.match(word)]
    return " ".join([*kept, sentence[start:end]])
