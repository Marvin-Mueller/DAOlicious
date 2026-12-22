"""dish_carrier.py -- Which line is the food the dish is built on?

A recipe seldom says so. "Naan", "Pulled Pork" or "Moussaka" name no line in the title, and
the steps say "das Fleisch" or "den Teig", so amount and step mentions alone leave the flour,
the pork and the lamb at 'supporting' and the dish reads as if they could be left out. What a
line *is* helps: most dishes have one main protein and one base.

- **Protein** (meat, poultry, fish, seafood, tofu): the heaviest one of the recipe. Bacon, ham
  and other cured cuts season more dishes than they carry, so they never count here.
- **Base** (dough, flatbread, pasta, rice, bread, flour, grains, legumes): the heaviest one. A
  dough or wrap shapes the dish however thin it is; the others need a bigger share, because
  rice, bread and pasta are also served on the side and flour also thickens a sauce.
- **Nothing found:** a dish without any 'defining' line is built on something all the same.
  Then a smaller share of a protein or base is enough, else the heaviest line counts.

Kinds come from the icon vocabulary (``ingredient_icons.json``), which already knows most
foods; ``_CUTS`` adds meat cuts that have no icon. The shares are tuned on the gold set
(``accuracy-gold.roles.tsv``). Deterministic; no I/O apart from that cached vocabulary.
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
    #: The recipe says it may be left out.
    optional: bool = False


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
    **dict.fromkeys(("dough", "flatbread"), _WRAPPING),
    **dict.fromkeys(
        ("bean", "bread", "chickpea", "flour", "gnocchi", "grain", "lentil", "noodles", "pasta",
         "ravioli", "rice"),
        _STARCH,
    ),
}  # fmt: skip

# Meat cuts without an icon of their own, matched like the icon stems.
_CUTS: tuple[str, ...] = (
    "schulter", "hals", "haxe", "rippe", "ragout", "voressen", "plaetzli", "nierstueck",
    "karree", "leber", "brueste", "bauch", "kalbsnuss", "sauerbraten", "rollbraten",
    "kaninchen", "spareribs", "=ente", "=thon",
)  # fmt: skip

# Cured meat and small fish that season a dish more often than they carry it.
_SEASONING: tuple[str, ...] = (
    "schinken", "prosciutto", "speck", "sardelle", "sardellenfilet", "anchovis", "anchovisfilet",
    "buendnerfleisch", "trockenfleisch",
)  # fmt: skip


def _kind(name: str) -> _Kind | None:
    words = content_words(name)
    if any(stem_in(words, stem) for stem in _SEASONING):
        return None
    kind = _KIND_OF_ICON.get(icon_of(name) or "")
    if kind is None and any(stem_in(words, stem) for stem in _CUTS):
        return _MAIN
    return kind


def carriers(lines: Sequence[DishLine]) -> frozenset[int]:
    """Indexes of the lines that carry the dish. Optional lines never do."""
    total = sum(line.grams for line in lines)
    if total <= 0:
        return frozenset()
    shares = [0.0 if line.optional else line.grams / total for line in lines]
    kinds = [_kind(line.name) for line in lines]

    found = _heaviest_of_each_group(shares, kinds, None)
    if found or any(line.defining for line in lines):
        return found
    return _heaviest_of_each_group(shares, kinds, _LAST_RESORT_KIND) or _heaviest(
        shares, range(len(lines)), _LAST_RESORT_ANY
    )


def _heaviest_of_each_group(
    shares: Sequence[float], kinds: Sequence[_Kind | None], at_least: float | None
) -> frozenset[int]:
    """The heaviest protein and the heaviest base with ``at_least`` (or their kind's) share."""
    found: frozenset[int] = frozenset()
    for group in (_PROTEIN, _BASE):
        members = [i for i, kind in enumerate(kinds) if kind is not None and kind.group == group]
        found |= frozenset(
            i
            for i in _heaviest(shares, members, 0.0)
            if (kind := kinds[i]) is not None
            and shares[i] >= (kind.share if at_least is None else at_least)
        )
    return found


def _heaviest(shares: Sequence[float], members: Iterable[int], at_least: float) -> frozenset[int]:
    """The members with the biggest share (several on a tie), if it is at least ``at_least``."""
    members = list(members)
    top = max((shares[i] for i in members), default=0.0)
    if top <= 0 or top < at_least:
        return frozenset()
    return frozenset(i for i in members if shares[i] == top)
