"""Either-or names ("tomate oder peperoni"): their alternatives and the bracket word lists.

The knowledge base rates each alternative of such a line on its own (sources.md, "Either-or
lines"), and each food of a line joined with "und". The ingest steps that look for the food in
the title and the steps (structural role, cooking context, heat, split point) must likewise look
for every food of the line (``named_foods``), or a joined name that never appears in the text
would lose its role, context and heat. A choice is one food in the pan, so any alternative
stands for the line; foods joined with "und" are all in the dish, so heat judges each of them.
"""

from __future__ import annotations

import re

_OR = " oder "
_AND_RE = re.compile(r"\s+(?:und|&)\s+")

# Words that start a bracket "(oder …)" that names no food: "(oder mehr)", "(oder nach
# Belieben)", "(oder ähnliches)". Such a bracket stays a note and is dropped as before.
NOT_A_FOOD = frozenset(
    {
        "ähnlich",
        "ähnliche",
        "ähnlicher",
        "ähnliches",
        "andere",
        "anderer",
        "anderes",
        "beliebig",
        "beliebige",
        "beliebiges",
        "entsprechend",
        "etwas",
        "ganz",
        "halb",
        "je",
        "mehr",
        "mit",
        "nach",
        "ohne",
        "selbstgemacht",
        "selbstgemachte",
        "so",
        "weniger",
        "z.b.",
        "zum",
        "zur",
    }
)
# A last word that names a kind, not a food: "(oder vegane Alternative)", "(oder
# glutenfreie Mischung)". The knowledge base cannot rate it, so joining it would only turn a
# known line into an unknown one.
VAGUE_HEADS = frozenset(
    {
        "alternative",
        "ersatz",
        "mischung",
        "produkt",
        "rest",
        "reste",
        "sorte",
        "sorten",
        "variante",
        "version",
    }
)
# An alternative made only of these words is the same food in another state, not a second
# food: "Petersilie (oder getrocknet)", "Spinat (oder tiefgekühlt)".
STATE_WORDS = frozenset(
    {
        "frisch",
        "frische",
        "frischer",
        "frisches",
        "getrocknet",
        "getrocknete",
        "getrockneter",
        "getrocknetes",
        "tiefgekühlt",
        "tiefgekühlte",
        "tiefgefroren",
        "tiefgefrorene",
        "gefroren",
        "gefrorene",
        "tk",
        "gekocht",
        "gekochte",
        "roh",
        "rohe",
        "geschält",
        "geschälte",
        "gemahlen",
        "gemahlene",
        "ganz",
        "ganze",
        "gehackt",
        "gehackte",
        "geräuchert",
        "geräucherte",
        "eingelegt",
        "eingelegte",
        "konserviert",
        "aus",
        "der",
        "dose",
        "büchse",
        "buechse",
        "glas",
    }
)
# More words than this in an alternative is a sentence, not a food.
MAX_ALTERNATIVE_WORDS = 3
# Seasonings a slash joins because the cook uses both ("Salz/Pfeffer", "Salz/Pfeffer/Muskat"):
# such a line is joined with "und" (both rated, no pick offered), not offered as a choice.
SEASONED_TOGETHER = frozenset(
    {
        "salz",
        "meersalz",
        "pfeffer",
        "muskat",
        "muskatnuss",
        "chili",
        "chilipulver",
        "cayennepfeffer",
        "paprikapulver",
    }
)


# Neither an allergen nor a load, and never swapped: next to another food of the line they say
# nothing about it ("Äpfel, Zucker").
NO_LOAD = frozenset({"salz", "meersalz", "zucker", "wasser"})


def names_one_food(name: str) -> bool:
    """True when the canonical *name* of an alternative names one food the line can join.

    False for no food ("mehr", "nach belieben"), the same food in another state ("getrocknet",
    "tk"), a kind instead of a food ("vegane alternative"), an either-or of its own and a
    sentence of more than MAX_ALTERNATIVE_WORDS words.
    """
    words = name.replace("-", " ").split()
    return bool(
        words
        and words[0] not in NOT_A_FOOD
        and not all(w in STATE_WORDS for w in words)
        and " oder " not in f" {name} "
        and len(name.split()) <= MAX_ALTERNATIVE_WORDS
        and name.rsplit(maxsplit=1)[-1] not in VAGUE_HEADS
    )


def join_choice(names: list[str]) -> str:
    """Join the parts of a slash or "bzw." line: "salz und pfeffer", else "rahm oder milch"."""
    joiner = " und " if all(n in SEASONED_TOGETHER for n in names) else _OR
    return joiner.join(names)


def alternatives(canonical_name: str) -> list[str]:
    """The parts of *canonical_name* split at " oder "; the name alone when there is none."""
    name = (canonical_name or "").strip()
    if not name:
        return []
    parts = [p.strip() for p in f" {name} ".split(_OR) if p.strip()]
    return parts or [name]


def named_foods(canonical_name: str) -> list[str]:
    """Every food the line names: its alternatives and the foods joined with "und" or "&".

    A suspended compound ("salz- und pfeffermischung") is one product and stays whole.
    """
    foods: list[str] = []
    for part in alternatives(canonical_name):
        joined = _AND_RE.split(part)
        foods.extend([part] if any(p.endswith("-") for p in joined) else joined)
    return foods


def is_joined(canonical_name: str) -> bool:
    """True when the line names several foods that all go into the dish, not only a choice."""
    return len(named_foods(canonical_name)) > len(alternatives(canonical_name))
