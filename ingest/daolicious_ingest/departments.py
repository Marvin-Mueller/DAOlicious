"""departments.py -- Store department per ingredient line (ADR 0024, plan shopping-aisles).

Ingest-side, deterministic and offline: the ingredient's canonical name (or its raw text
when there is none) is matched against the hand-kept vocabulary in ``departments.json``.
A stem matches at the end of a word, so the head of a German compound decides
("Schlagsahne" -> dairy, "Kokosmilch" -> pantry because the longer stem wins), with the
usual plural endings. Stems of one or two letters match whole words only ("Ei"); a longer stem
that hides in other words does so with a leading "=" ("=hai" is not in "Thai"). Frozen food
wins over the other food of a name; the words for the state (``frozen_states``: "TK",
"tiefgekühlt") also match at the start of a word and count in the purpose of a line.
Unknown ingredients land in ``other``.

``annotate`` writes the result into the enriched recipe before it is stored: every
ingredient line gets ``department``, every substitute (suggestion and alternatives) gets
its own, so the shopping list can sort a swapped line by what is really bought. The
runtime only reads these fields; it never matches names itself.
"""

from __future__ import annotations

import json
import re
import unicodedata
from functools import cache
from pathlib import Path
from typing import Any

from daolicious_ingest.borrowed_names import fold_borrowed_name
from daolicious_ingest.spellings import (
    fold_cured_fish_sauce,
    fold_fish_and_sauce,
    fold_fish_spice,
    fold_flavoured_ice,
    fold_other_caviar,
    fold_plant_gravlax,
    fold_sausage,
)

OTHER = "other"
FROZEN = "frozen"
#: Says that any food is frozen, unlike a food that is always frozen ("Vanilleeis").
_STATES = "frozen_states"
#: Stems this short match whole words only ("ei" must not catch "Brei").
WHOLE_WORD_MAX = 2
#: Marks a longer stem that matches whole words (and their plurals) only.
_WHOLE_WORD = "="
#: Whole word as well, but any other food in the name wins: a cake is often only the purpose of a
#: line ("Butter für Kuchen").
_WEAKEST = "~"
_VOCABULARY = Path(__file__).with_name("departments.json")
PLURAL_ENDINGS = ("", "n", "en", "e", "s", "es", "er", "nen")
#: Every form of the article: without its ending "einen" would be an "Ei".
A_OR_ONE = frozenset({"ein", "eine", "einen", "einem", "einer", "eines"})
#: Separates two foods of a name ("Graved Lachs - Senfsauce"); a hyphen inside a word does not.
_BETWEEN_FOODS = re.compile(r"[,;:/()+&]|\s[-\u2013\u2014]|[-\u2013\u2014]\s")
#: What a food is bought for ("Butter für Plätzchen"): only the food in front says where it stands.
_PURPOSE = re.compile(r"(?<=\S)\s+(?:für|fuer)\s[^,;:/()+&]*", re.IGNORECASE)
#: "glutenfrei": the word says what is missing.
FREE_ENDING = r"frei(?:e|er|es|en|em)?"
_FREE_ADJECTIVE = re.compile(rf"{FREE_ENDING}$")
_FOLD = str.maketrans({"ä": "ae", "ö": "oe", "ü": "ue", "ß": "ss"})


@cache
def _vocabulary() -> tuple[tuple[str, ...], tuple[tuple[str, str], ...], frozenset[str]]:
    data = json.loads(_VOCABULARY.read_text(encoding="utf-8"))
    order = tuple(data["order"])
    stems = tuple(
        (stem, department) for department, words in data["stems"].items() for stem in words
    )
    for _, department in stems:
        if department not in order:
            raise ValueError(f"departments.json: '{department}' is not in 'order'")
    states = frozenset(data[_STATES])
    if not states.issubset(data["stems"][FROZEN]):
        raise ValueError(f"departments.json: '{_STATES}' lists a word that is no frozen stem")
    return order, stems, states


def departments() -> tuple[str, ...]:
    """All department keys in the default walking order (last: ``other``)."""
    return _vocabulary()[0]


def normalize(text: str) -> str:
    """Lower case, umlauts folded, other accents dropped, only letters and single spaces."""
    folded = text.lower().translate(_FOLD)
    plain = "".join(
        c for c in unicodedata.normalize("NFKD", folded) if not unicodedata.combining(c)
    )
    return " ".join(re.findall(r"[a-z]+", plain))


def word_matches(word: str, stem: str) -> bool:
    """A stem matches at the end of a word with the usual plural endings; short stems whole only."""
    if stem.startswith((_WHOLE_WORD, _WEAKEST)):
        return any(word == stem[1:] + ending for ending in PLURAL_ENDINGS)
    if len(stem) <= WHOLE_WORD_MAX:
        return word == stem
    return any(word.endswith(stem + ending) for ending in PLURAL_ENDINGS)


def _is_state(word: str, stem: str) -> bool:
    if stem not in _vocabulary()[2]:
        return False
    return (len(stem) > WHOLE_WORD_MAX and word.startswith(stem)) or word_matches(word, stem)


def content_words(name: str | None) -> list[str]:
    """Normalized words of a name without "-frei" adjectives: they say what is missing, not
    what is bought ("glutenfreier Reis"), and "freier" must not reach the stem "eier"."""
    written = fold_plant_gravlax(fold_fish_and_sauce(fold_flavoured_ice(fold_sausage(name or ""))))
    parts = (
        fold_borrowed_name(
            fold_other_caviar(fold_fish_spice(fold_cured_fish_sauce(normalize(part))))
        )
        for part in _BETWEEN_FOODS.split(written)
    )
    words = " ".join(parts).split(" ")
    return [word for word in words if word and not _FREE_ADJECTIVE.search(word)]


def without_purpose(name: str | None) -> str:
    """The name without what the food is for: "Butter für Plätzchen" is butter."""
    return _PURPOSE.sub(" ", name or "")


def stem_in(words: list[str], stem: str) -> bool:
    """A stem of several words matches as a phrase, one word at the end of any word."""
    if " " in stem:
        padded = f" {' '.join(words)} "
        return any(f" {stem}{ending} " in padded for ending in PLURAL_ENDINGS)
    return any(word_matches(word, stem) for word in words)


def department_of(name: str | None) -> str:
    """Department key for an ingredient name; ``other`` when nothing matches."""
    return _ranked_department(name)[1]


def _ranked_department(name: str | None) -> tuple[int, str]:
    """The department with the length of its stem; 0 for a finished bake and for no match.
    The purpose of a line counts only when it says frozen or nothing in front of it is known."""
    words = content_words(name)
    whole = _rank_words(words)
    if any(_is_state(word, stem) for stem in _vocabulary()[2] for word in words):
        return whole
    food = _rank_words(content_words(without_purpose(name)))
    # "Waffeln für Vanilleeis" do not belong in the freezer, whatever they are.
    return whole if food[1] == OTHER and whole[1] != FROZEN else food


def _rank_words(words: list[str]) -> tuple[int, str]:
    if not words:
        return 0, OTHER
    best: tuple[int, str] | None = None
    for stem, department in _vocabulary()[1]:
        if " " in stem:
            hit = stem_in(words, stem)
        else:
            hit = any(_is_state(word, stem) or word_matches(word, stem) for word in words)
        if hit and department == FROZEN:
            return len(stem), FROZEN
        rank = 0 if stem.startswith(_WEAKEST) else len(stem)
        if hit and (best is None or rank > best[0]):
            best = (rank, department)
    return best or (0, OTHER)


def _line_department(line: dict[str, Any]) -> str:
    rank, department = _ranked_department(line.get("rated_as") or line.get("canonical_name"))
    if rank == 0:
        written = department_of(line.get("raw"))
        # "1 Strudel, tiefgekühlt": the parser drops the state, and only it moves a finished bake.
        if department == OTHER or written == FROZEN:
            return written
    return department


def _substitution_department(substitution: object) -> None:
    if not isinstance(substitution, dict):
        return
    from daolicious_ingest import ingredient_icons  # noqa: PLC0415 -- reuses this module

    # Every substitute, so a stale icon goes when its shown name became empty.
    ingredient_icons.annotate_substitution(substitution)
    if substitution.get("to_display"):
        substitution["department"] = department_of(shelf_name(substitution))


def shelf_name(substitution: dict[str, Any]) -> str | None:
    """What a substitute is on the shelf: "Glutenfreier Kuchen mit Äpfeln" stands with the cakes."""
    return substitution.get("shelved_as") or substitution.get("to_display")


def annotate(enriched_recipe: dict[str, Any], *, split: bool = True) -> dict[str, Any]:
    """Add ``department`` (and ``basic``, docs/features/budget.md, ``tastes``,
    docs/features/kids.md, ``icon``, docs/features/ingredient-icons.md, and ``split``, ADR 0076) to
    every ingredient line and ``department`` and ``icon`` to every substitute (in place,
    idempotent). Written variants pass ``split=False``: they carry no split point."""
    from daolicious_ingest import (  # noqa: PLC0415 -- all reuse this module's matching
        basics,
        ingredient_icons,
        split_point,
        tastes,
    )

    for line in enriched_recipe.get("ingredients") or []:
        if isinstance(line, dict):
            line["department"] = _line_department(line)
            basics.annotate_line(line)
            tastes.annotate_line(line)
            ingredient_icons.annotate_line(line)
    split_point.annotate(enriched_recipe, enabled=split)
    for flag in enriched_recipe.get("flags") or []:
        if not isinstance(flag, dict):
            continue
        _substitution_department(flag.get("suggested_substitution"))
        for alternative in flag.get("alternatives") or []:
            _substitution_department(alternative)
    return enriched_recipe
