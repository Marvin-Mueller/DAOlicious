"""split_point.py -- Where a recipe line goes in, and whether one portion can be kept without it.

ADR 0076, plan ``docs/plans/split-portion.md`` stage 1. When only part of the party must avoid a
line that goes in late (cream stirred in at the end, cheese over a gratin, herbs on the plate),
the household can cook one pot and take that person's portion out before the line goes in. The
ingest decides per line whether and where that works, from the steps; the runtime only reads the
stamp ``"split": {"step": k, "at": "pot" | "dish" | "serve"}`` (``k`` 1-based into the stored
instructions) and never parses steps.

Rules, in this order (any doubt gives no split):

1. Role ``Defining``: no split.
2. **Adding step:** k is the first step that names the line (whole word, head word, umlaut
   plural, or the start of a compound, as ``heat_state``) and does more than prepare it. A step
   only prepares the line when its clauses about the line only wash, peel or cut it
   (``heat_state._only_prepares``), or warm it on its own in a small pan or separately ("Sahne
   in einer kleinen Pfanne erwärmen"). A step that names it only inside a compound
   ("Käsesauce") gives no split.
3. **Nothing hidden earlier:** a step before k that adds "alle Zutaten", "die restlichen
   Zutaten", "alles Übrige" or names a collective word of the line's department ("das Gemüse",
   "die Milchprodukte") blocks the split: the line may already be in the pot.
4. **Nothing new after:** every line other than basics (``basic``) that a step from k on names
   must be named in an earlier step or in step k itself.
5. **Kind**, judged on the clauses of step k about the line:
   - ``dish``: it goes into or onto the dish ("in die Form", "darüber verteilen", "bestreuen")
     and step k or one of the next two steps bakes (``heat_state._BAKE_WINDOW``).
   - ``pot``: it is stirred in ("einrühren", "unterrühren", "unterheben", "dazugeben",
     "zugeben", "beigeben", "hinzufügen"), an earlier step heats the base, step k or the one
     before it is still at the hot pot (not at a cold salad bowl), and no step from k on bakes
     or names a time over 10 minutes (a portion taken out before a long braise would be raw).
   - ``serve``: it is added at the table or on the plate (``heat_state._RAW_SIGNS`` without
     "zum Schluss": "garnieren", "darüberstreuen", "zum Servieren", "nach dem Backen"), and step
     k heats nothing.
   - anything else: no split.

Pure functions, no I/O, no LLM. Deterministic: same input -> same output.
"""

from __future__ import annotations

import re
from collections.abc import Sequence
from typing import Any, TypedDict

from daolicious_ingest.departments import department_of
from daolicious_ingest.either_or import named_foods
from daolicious_ingest.heat_state import (
    _AFTER_HEAT,
    _ASIDE,
    _BAKE,
    _BAKE_WINDOW,
    _HEAT_VERB,
    _INTO_DISH,
    _RAW_SIGNS,
    _SENTENCE_SPLIT,
    _clauses,
    _only_prepares,
)
from daolicious_ingest.name_mentions import (
    MIN_PART_LENGTH,
    mention_words,
    starts_a_word,
    whole_words,
)

POT = "pot"
DISH = "dish"
SERVE = "serve"

ALL_KINDS: tuple[str, ...] = (POT, DISH, SERVE)

_DEFINING = "defining"

# Stirring the line into what is already in the pot.
_STIR_IN = re.compile(
    r"(?<!\w)(?:ein|unter)(?:ge)?rühr|(?<!\w)unter(?:ge)?h[eo]b|(?<!\w)(?:da|hin)?zu(?:ge)?geb"
    r"|(?<!\w)hinzu(?:ge)?füg|(?<!\w)bei(?:ge)?(?:geb|füg)"
)
# Onto or into the dish that is baked next, besides ``heat_state._INTO_DISH``.
_ONTO_DISH = re.compile(r"(?<!\w)(?:darüber|bestreu|belegen|überbacken)")
# Warming the line on its own, in a vessel of its own: it is not in the pot yet.
_WARM_VERB = re.compile(r"(?<!\w)\w*?(?:erwärm|wärm|schmelz|zerlass|erhitz)")
_OWN_VESSEL = re.compile(
    r"(?<!\w)(?:separat|getrennt|extra|beiseite|pfännchen|mikrowelle)"
    r"|(?<!\w)klein(?:e|en|er|em)?\s+(?:topf|pfanne|pfännchen|schüssel|schale)"
)
# An earlier step heats the base of the pot.
_HEATS_BASE = re.compile(r"(?<!\w)\w*?(?:erhitz|schwitz|aufkoch)")
# Step k or the one before it is still at the hot pot (not at a cold salad bowl).
_AT_THE_POT = re.compile(
    r"(?<!\w)\w*?(?:erhitz|schwitz|aufkoch|hitze|pfanne|topf|sauce|suppe|abgie(?:ss|ß)|warm)"
)
# "Alle Zutaten", "die restlichen Zutaten", "alles Übrige": the line may be among them.
_ALL_INGREDIENTS = re.compile(
    r"(?<!\w)(?:alle|restlichen|restliche|übrigen|übrige)\s+(?:übrigen\s+|restlichen\s+)?zutaten"
    r"|(?<!\w)alles\s+(?:übrige|andere|restliche)"
)
# Collective words for a department's lines ("das Gemüse").
_COLLECTIVE: dict[str, re.Pattern[str]] = {
    "produce": re.compile(r"(?<!\w)(?:gemüse|obst|früchte|kräuter)(?!\w)"),
    "dairy": re.compile(r"(?<!\w)milchprodukte(?!\w)"),
    "chilled": re.compile(r"(?<!\w)milchprodukte(?!\w)"),
    "spices": re.compile(r"(?<!\w)(?:gewürze|gewürzmischung)(?!\w)"),
    "meat-fish": re.compile(r"(?<!\w)(?:fleisch|fisch)(?!\w)"),
}
# A cooking time in a step: "20 Minuten", "10-15 Min.", "1 Std".
_TIME = re.compile(r"(\d+)(?:\s*[-\u2013]\s*(\d+))?\s*(min(?:uten|ute)?|std|stunden?|h)(?!\w)")
_LONG_MINUTES = 10
_MINUTES_PER_HOUR = 60
# "Zum Schluss" says when, not where: stirred in at the end it is still in the pot.
_ONLY_WHEN = re.compile(r"zum\s+schluss")


# What follows the food in a raw line ("Butter zum Einfetten", "Pfeffer aus der Mühle").
_RAW_TAIL = re.compile(r"[,(/]|\s(?:zum|zur|für|aus|am|nach|oder|und|vom|von)\s")


class Split(TypedDict):
    """The stamp on a line: the 1-based step the line goes in at, and how the portion is kept."""

    step: int
    at: str


def _line_words(line: dict[str, Any]) -> str:
    """The name that stands for the line in the steps: its canonical name, else its raw head."""
    name = str(line.get("canonical_name") or "").strip().lower()
    return name or _raw_head(line)


def _raw_head(line: dict[str, Any]) -> str:
    raw = str(line.get("raw") or "").lower()
    raw = _RAW_TAIL.split(raw, maxsplit=1)[0]
    words = re.findall(r"[^\W\d_]+", raw)
    return words[-1] if words else ""


def _patterns(line: dict[str, Any]) -> tuple[list[re.Pattern[str]], list[re.Pattern[str]]]:
    """Whole-word and compound patterns for the line: canonical name and raw head word."""
    words = _mention_words(line)
    return whole_words(words), starts_a_word(words)


def _mention_words(line: dict[str, Any]) -> list[str]:
    """The words of every food of the line, so the first of them to go in is the adding step."""
    names = [_line_words(line), *named_foods(_line_words(line)), _raw_head(line)]
    return sorted({w for name in names for w in mention_words(name)})


def _naming(line: dict[str, Any]) -> list[re.Pattern[str]]:
    """Patterns that say a step names the line; a short name ("ei", "öl") as a whole word only,
    since it starts too many other words ("einer", "Ölbad")."""
    whole, _ = _patterns(line)
    return whole + starts_a_word(w for w in _mention_words(line) if len(w) >= MIN_PART_LENGTH)


def _step_sentences(instructions: Sequence[object]) -> list[list[str]]:
    """Per stored step (same index as ``instructions_json``), its lowercased sentences."""
    steps: list[list[str]] = []
    for step in instructions or ():
        text = step.lower() if isinstance(step, str) else ""
        steps.append([s.strip() for s in _SENTENCE_SPLIT.split(text) if s.strip()])
    return steps


def _names(patterns: list[re.Pattern[str]], text: str) -> bool:
    return any(p.search(text) for p in patterns)


def _prepares(sentence: str, about: list[str]) -> bool:
    """Whether a sentence that names the line only prepares or warms it on its own."""
    if _only_prepares(sentence):
        return True
    text = " ".join(about) or sentence
    return bool(
        _WARM_VERB.search(text)
        and _OWN_VESSEL.search(sentence)
        and not _STIR_IN.search(text)
        and not _HEAT_VERB.search(text)
    )


def _adding_step(
    steps: list[list[str]], whole: list[re.Pattern[str]], compound: list[re.Pattern[str]]
) -> tuple[int, list[str]] | None:
    """The 0-based adding step and its clauses about the line; None for no clear one."""
    for index, sentences in enumerate(steps):
        for sentence in sentences:
            if _ASIDE.search(sentence):
                continue
            if _names(whole, sentence):
                about = _clauses(sentence, whole)
                if _prepares(sentence, about):
                    continue
                return index, about
            if _names(compound, sentence) and not _only_prepares(sentence):
                return None
    return None


def _hidden_earlier(steps: list[list[str]], k: int, department: str) -> bool:
    collective = _COLLECTIVE.get(department)
    for sentences in steps[:k]:
        for sentence in sentences:
            if _ALL_INGREDIENTS.search(sentence):
                return True
            if collective is not None and collective.search(sentence):
                return True
    return False


def _new_after(
    steps: list[list[str]], k: int, line: dict[str, Any], lines: Sequence[object]
) -> bool:
    """Whether a line other than basics is first named at a step after k."""
    for other in lines:
        if other is line or not isinstance(other, dict) or other.get("basic"):
            continue
        patterns = _naming(other)
        if not patterns:
            continue
        first = next(
            (i for i, sentences in enumerate(steps) if any(_names(patterns, s) for s in sentences)),
            None,
        )
        if first is not None and first > k:
            return True
    return False


def _minutes(sentence: str) -> int:
    longest = 0
    for match in _TIME.finditer(sentence):
        value = int(match.group(2) or match.group(1))
        if match.group(3).startswith(("std", "stunde", "h")):
            value *= _MINUTES_PER_HOUR
        longest = max(longest, value)
    return longest


def _bakes_soon(steps: list[list[str]], k: int, about: list[str]) -> bool:
    """Whether step k bakes the line or one of the next steps bakes the dish."""
    if any(_BAKE.search(c) for c in about):
        return True
    later = [" ".join(s for s in sentences if not _ASIDE.search(s)) for sentences in steps[k + 1 :]]
    later = [text for text in later if text and not _AFTER_HEAT.search(text)]
    return any(_BAKE.search(text) for text in later[:_BAKE_WINDOW])


def _kind(steps: list[list[str]], k: int, about: list[str]) -> str | None:
    text = ", ".join(about)
    if not text:
        return None
    step_text = " ".join(steps[k])
    if (
        (_INTO_DISH.search(text) or _ONTO_DISH.search(text))
        and not _AFTER_HEAT.search(step_text)
        and _bakes_soon(steps, k, about)
    ):
        return DISH
    if _STIR_IN.search(text):
        return POT if _pot_holds(steps, k) else None
    serve_signs = [m.group(0) for m in _RAW_SIGNS.finditer(text)]
    if any(not _ONLY_WHEN.fullmatch(sign) for sign in serve_signs) and not _HEAT_VERB.search(
        _AFTER_HEAT.sub(" ", text)
    ):
        return SERVE
    return None


def _pot_holds(steps: list[list[str]], k: int) -> bool:
    """An earlier step heats the base, step k or the one before is at the hot pot, and nothing
    long or baked follows from step k on."""
    earlier = " ".join(s for sentences in steps[:k] for s in sentences)
    if not (_HEAT_VERB.search(earlier) or _HEATS_BASE.search(earlier)):
        return False
    before = next((sentences for sentences in reversed(steps[:k]) if sentences), [])
    near = " ".join([*before, *steps[k]])
    if not (_HEAT_VERB.search(near) or _AT_THE_POT.search(near)):
        return False
    for sentences in steps[k:]:
        for sentence in sentences:
            if _ASIDE.search(sentence):
                continue
            if _minutes(sentence) > _LONG_MINUTES or _BAKE.search(sentence):
                return False
    return True


def split_point(
    line: dict[str, Any], lines: Sequence[object], instructions: Sequence[object]
) -> Split | None:
    """Where *line* goes in and how a portion is kept without it; None for no split.

    Parameters
    ----------
    line:
        One ingredient line of the enriched recipe (``canonical_name``, ``raw``, ``role``).
    lines:
        All ingredient lines of the recipe (``basic`` set), *line* among them.
    instructions:
        The recipe's steps, as stored in ``instructions_json``.
    """
    if str(line.get("role") or "").lower() == _DEFINING:
        return None
    whole, compound = _patterns(line)
    if not whole:
        return None
    steps = _step_sentences(instructions)
    found = _adding_step(steps, whole, compound)
    if found is None:
        return None
    k, about = found
    department = department_of(_line_words(line))
    if _hidden_earlier(steps, k, department) or _new_after(steps, k, line, lines):
        return None
    kind = _kind(steps, k, about)
    return Split(step=k + 1, at=kind) if kind else None


def annotate(enriched_recipe: dict[str, Any], *, enabled: bool = True) -> None:
    """Set or clear ``split`` on every ingredient line (in place, idempotent).

    Written variants and own versions pass ``enabled=False``: their lines and steps differ
    from the original's, so they carry no split point (ADR 0076, point 4).
    """
    lines = [line for line in enriched_recipe.get("ingredients") or [] if isinstance(line, dict)]
    instructions = enriched_recipe.get("instructions") or []
    for line in lines:
        split = split_point(line, lines, instructions) if enabled else None
        if split is None:
            line.pop("split", None)
        else:
            line["split"] = dict(split)
