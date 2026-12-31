"""carried_traits.py -- What one word of a recipe carries: "Pflanzensahne" -> may hold soy, no milk.

Nothing is rated with it: that stays with the C# side, which also reads what stands around a word.
It only keeps ``step_foods`` from taking one food for another ("Butter" for "Heilbutt"), so it knows
the entries of traits.json and the lactose table word by word and leaves the rest out.
"""

from __future__ import annotations

from functools import cache
from typing import NamedTuple

from daolicious_ingest.departments import PLURAL_ENDINGS, normalize
from daolicious_ingest.known_foods import read_data

#: What somebody may have to avoid even in small amounts, or never eats. Left out are the groups
#: where the amount decides (FODMAP, nickel, salicylates) and the cross allergies to pollen.
GUARDED = frozenset({
    "Gluten", "Wheat", "Rye", "Crustaceans", "Molluscs", "Egg", "Fish", "Peanut", "Soy", "Milk",
    "TreeNuts", "PineNuts", "Celery", "Mustard", "Sesame", "Sulphites", "Lupin", "Buckwheat",
    "Meat", "Pork", "Insects", "Honey", "Alcohol",
})  # fmt: skip
LACTOSE = "Lactose"
#: Entries that count only next to certain other words, which one word cannot tell.
_CONDITIONS = frozenset({"hyphenBefore", "after", "afterOf"})


class Carried(NamedTuple):
    """The guarded traits a food holds, and those it holds in some products only."""

    contains: frozenset[str] = frozenset()
    may: frozenset[str] = frozenset()

    @property
    def any(self) -> frozenset[str]:
        return self.contains | self.may


class _Entry(NamedTuple):
    key: str
    place: str
    carried: Carried


@cache
def carried_by(word: str) -> Carried:
    """What the food in one normalized word carries, by the longest names in it."""
    found = [(start, start + len(e.key), e) for e in _entries() if (start := _place(e, word)) >= 0]
    # "Butternuss" is no nut and "Fleischkäse" no cheese: the longer name hides those inside it.
    names = [
        entry.carried
        for start, end, entry in found
        if not any(a <= start and end <= b and b - a > end - start for a, b, _ in found)
    ]
    contains = frozenset[str]().union(*(name.contains for name in names))
    if any(word.removesuffix(ending) in _with_lactose() for ending in PLURAL_ENDINGS):
        contains |= {LACTOSE}
    return Carried(contains, frozenset[str]().union(*(name.may for name in names)) - contains)


@cache
def names_with_traits() -> dict[str, str]:
    """The names of traits.json that carry a guarded trait, and where each may sit in a word."""
    return {entry.key: entry.place for entry in _entries() if entry.carried.any}


def _place(entry: _Entry, word: str) -> int:
    """Where the name of *entry* starts in *word*, or -1."""
    key = entry.key
    start = word.rfind(key)
    if start < 0 or entry.place == "part":
        return start
    ends = start + len(key) == len(word)
    if entry.place == "prefix":
        return 0 if word.startswith(key) else -1
    if entry.place == "suffix":
        return start if ends else -1
    if entry.place == "name":
        return start if word == key else -1
    return start if start == 0 and word[len(key) :] in PLURAL_ENDINGS else -1


@cache
def _entries() -> tuple[_Entry, ...]:
    entries = [
        _Entry(
            normalize(row["key"]),
            row["match"],
            Carried(
                _guarded(row.get("contains", []), row.get("lactose")),
                _guarded(row.get("may", []), None),
            ),
        )
        for row in read_data("traits.json")["entries"]
        # "Köhler" is a fish only in front of a cut.
        if row["match"] != "beforeCut" and not row.get("coating") and not _CONDITIONS & row.keys()
    ]
    # "Kokosnussöl" is no nut oil: a food without allergens hides the names inside its own.
    entries += [
        _Entry(normalize(food), "word", Carried())
        for group in read_data("allergen-free.json")["groups"]
        for food in group["foods"]
    ]
    return tuple(entries)


@cache
def _with_lactose() -> frozenset[str]:
    rows = read_data("lactose.json")
    return frozenset(normalize(row["canonicalName"]) for row in rows if row["load"] != "None")


def _guarded(traits: list[str], lactose: str | None) -> frozenset[str]:
    holds_lactose = lactose not in {None, "None"}
    return GUARDED & set(traits) | ({LACTOSE} if holds_lactose else set())
