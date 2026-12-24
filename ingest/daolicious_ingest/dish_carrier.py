"""dish_carrier.py -- Which line is the food the dish is built on?

A recipe seldom says so. "Naan", "Pulled Pork" or "Moussaka" name no line in the title, and
the steps say "das Fleisch" or "den Teig", so amount and step mentions alone leave the flour,
the pork and the lamb at 'supporting' and the dish reads as if they could be left out. What a
line *is* helps: most dishes have one main protein and one base.

- **Protein** (meat, poultry, fish, seafood, tofu): the heaviest one of the recipe. Bacon, ham
  and other cured cuts season more dishes than they carry, so they never count here.
- **Base** (dough, flatbread, pasta, rice, bread, flour, grains, legumes): the heaviest one. A
  dough or a wrap around the filling (tortilla, piadina, rice paper) shapes the dish however
  thin it is; the others need a bigger share, because rice, bread, naan and pasta are also
  served on the side and flour also thickens a sauce. Green beans are a vegetable here, not a
  legume.
- **Nothing found:** a dish without any 'defining' line is built on something all the same.
  Then a smaller share of a protein or base among the foods is enough, else the heaviest
  line counts; a liquid or fat only when no other line is heavy enough (drinks, dressings).

Kinds come from the icon vocabulary (``ingredient_icons.json``), which already knows most
foods; ``_WRAPS``, ``_CUTS`` and ``_LEGUMES`` add foods whose icon does not tell enough. The
shares are tuned on the gold set (``accuracy-gold.roles.tsv``). Deterministic; no I/O apart
from that cached vocabulary.
"""

from __future__ import annotations

from collections.abc import Iterable, Sequence
from typing import NamedTuple

from daolicious_ingest.departments import content_words, stem_in
from daolicious_ingest.ingredient_icons import icon_of

_PROTEIN = "protein"
_BASE = "base"


#: Shares that are enough when no line of the recipe is 'defining' otherwise.
_LAST_RESORT_KIND = 0.1
_LAST_RESORT_ANY = 0.25


class DishLine(NamedTuple):
    """One ingredient line as the carrier rule sees it."""

    name: str
    grams: float
    #: Already 'defining' by title, soup base or score.
    defining: bool = False
    #: Can never carry the dish: the recipe says it may be left out, or its role is settled.
    ruled_out: bool = False
    #: The written line; it says "grün" where the name is only "Bohne".
    raw: str = ""


class _Kind(NamedTuple):
    group: str
    #: The least share of the recipe's grams at which a line of this kind carries the dish.
    share: float


_MAIN = _Kind(_PROTEIN, 0.15)
_WRAPPING = _Kind(_BASE, 0.05)
_STARCH = _Kind(_BASE, 0.25)

_KIND_OF_ICON: dict[str, _Kind] = {
    **dict.fromkeys(
        ("chicken", "fish", "meat", "mince", "mussel", "salmon", "shrimp", "squid", "tofu"), _MAIN
    ),
    "dough": _WRAPPING,
    **dict.fromkeys(
        ("bean", "bread", "chickpea", "flatbread", "flour", "gnocchi", "grain", "lentil",
         "noodles", "pasta", "ravioli", "rice"),
        _STARCH,
    ),
}  # fmt: skip

# Flatbreads that hold the filling; naan or pita is mostly eaten alongside.
_WRAPS: tuple[str, ...] = ("tortilla", "wrap", "piadina", "yufka")

# Rice paper has no icon of a bread, but wraps a summer roll the same way.
_RICE_PAPER: tuple[str, ...] = ("reispapier", "reispapierblaett", "reisblaett", "reisteigblaett")

# Meat cuts without an icon of their own, matched like the icon stems.
_CUTS: tuple[str, ...] = (
    "schulter", "hals", "haxe", "rippe", "ragout", "voressen", "plaetzli", "nierstueck",
    "karree", "leber", "brueste", "bauch", "kalbsnuss", "sauerbraten", "rollbraten",
    "kaninchen", "spareribs", "=ente", "=thon",
    "gigot",
)  # fmt: skip

# Drawn as a tin like coconut milk, so the icon does not say what is in it.
_LEGUMES: tuple[str, ...] = ("kidneybohne",)

# Beans eaten as pods: by name, or by a word next to a plain "Bohnen" ("grüne", "breite").
_POD_BEANS: tuple[str, ...] = (
    "buschbohne", "stangenbohne", "prinzessbohne", "keniabohne", "brechbohne", "schnittbohne",
    "bobbybohne", "wachsbohne", "doerrbohne",
)  # fmt: skip
_POD_WORDS = ("gruen", "fein", "breit", "gelb")
_DRIED_WORDS = ("weiss", "schwarz", "rot", "braun", "soja")

# "Fleisch" of a fruit.
_FRUIT_FLESH: tuple[str, ...] = ("fruchtfleisch", "kuerbisfleisch", "kokosfleisch")

_LIQUID_ICONS = frozenset(
    {"beer", "broth", "juice", "milk", "oil", "sparkling", "vinegar", "water", "wine"}
)
_LIQUIDS_AND_FATS: tuple[str, ...] = ("kokosmilch", "kokosnussmilch", "fett", "schmalz")

# Cured meat and small fish that season a dish more often than they carry it.
_SEASONING: tuple[str, ...] = (
    "schinken", "prosciutto", "speck", "sardelle", "sardellenfilet", "anchovis", "anchovisfilet",
    "buendnerfleisch", "trockenfleisch",
)  # fmt: skip


def _any_stem(words: list[str], stems: Iterable[str]) -> bool:
    return any(stem_in(words, stem) for stem in stems)


def _kind(line: DishLine) -> _Kind | None:
    words = content_words(line.name)
    if _any_stem(words, (*_SEASONING, *_FRUIT_FLESH)):
        return None
    icon = icon_of(line.name)
    if icon == "bean" and _is_pod_bean(words, content_words(line.raw)):
        return None
    if _any_stem(words, _LEGUMES):
        return _STARCH
    if _is_wrap(words, icon):
        return _WRAPPING
    kind = _KIND_OF_ICON.get(icon or "")
    if kind is None and _any_stem(words, _CUTS):
        return _MAIN
    return kind


def _is_wrap(words: list[str], icon: str | None) -> bool:
    if icon == "flatbread":
        return _any_stem(words, _WRAPS) and "chips" not in words
    return _any_stem(words, _RICE_PAPER) or {"rice", "paper"}.issubset(words)


def _is_pod_bean(words: list[str], written: list[str]) -> bool:
    if _any_stem(words, _POD_BEANS):
        return True
    # Borlotti or butter beans stay dried beans, whatever colour stands next to them.
    if not {"bohne", "bohnen"}.intersection(words):
        return False
    if len(words) == 1:
        # "Bohnen, grün" is named "bohne"; what follows "mit" describes another food.
        words = written[: written.index("mit")] if "mit" in written else written
    if any(word.startswith(_DRIED_WORDS) for word in words):
        return False
    return any(word.startswith(_POD_WORDS) for word in words)


def _is_liquid_or_fat(name: str) -> bool:
    return icon_of(name) in _LIQUID_ICONS or _any_stem(content_words(name), _LIQUIDS_AND_FATS)


def carriers(lines: Sequence[DishLine]) -> frozenset[int]:
    """Indexes of the lines that carry the dish. Ruled-out lines never do."""
    total = sum(line.grams for line in lines)
    if total <= 0:
        return frozenset()
    shares = [0.0 if line.ruled_out else line.grams / total for line in lines]
    kinds = [_kind(line) for line in lines]

    found = _heaviest_of_each_group(shares, kinds, None)
    if found or any(line.defining for line in lines):
        return found
    solid = [i for i, line in enumerate(lines) if not _is_liquid_or_fat(line.name)]
    # Oats soaked in milk are weighed against the other foods, not against the milk.
    food = sum(lines[i].grams for i in solid) / total
    return (
        _heaviest_of_each_group(shares, kinds, _LAST_RESORT_KIND * food)
        or _heaviest(shares, solid, _LAST_RESORT_ANY)
        or _heaviest(shares, range(len(lines)), _LAST_RESORT_ANY)
    )


def _heaviest_of_each_group(
    shares: Sequence[float], kinds: Sequence[_Kind | None], at_least: float | None
) -> frozenset[int]:
    """The heaviest protein and the heaviest base with ``at_least`` (or their kind's) share.

    The share comes first: a side of rice too light to carry must not hide the thin dough
    that does.
    """
    found: frozenset[int] = frozenset()
    for group in (_PROTEIN, _BASE):
        members = [
            i
            for i, kind in enumerate(kinds)
            if kind is not None
            and kind.group == group
            and shares[i] >= (kind.share if at_least is None else at_least)
        ]
        found |= _heaviest(shares, members, 0.0)
    return found


def _heaviest(shares: Sequence[float], members: Iterable[int], at_least: float) -> frozenset[int]:
    """The members with the biggest share (several on a tie), if it is at least ``at_least``."""
    members = list(members)
    top = max((shares[i] for i in members), default=0.0)
    if top <= 0 or top < at_least:
        return frozenset()
    return frozenset(i for i in members if shares[i] == top)
