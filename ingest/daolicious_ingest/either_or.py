"""Either-or names ("tomate oder peperoni"): their alternatives and the bracket word lists.

The knowledge base rates each alternative of such a line on its own (sources.md, "Either-or
lines"); the ingest steps that look for the food in the title and the steps (structural role,
cooking context, heat) must likewise treat a mention of any alternative as a mention of the
line, or a joined name that never appears in the text would lose its role and heat.
"""

from __future__ import annotations

_OR = " oder "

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
    {"alternative", "ersatz", "mischung", "produkt", "sorte", "sorten", "variante", "version"}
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
        "glas",
    }
)
# More words than this in an alternative is a sentence, not a food.
MAX_ALTERNATIVE_WORDS = 3


def alternatives(canonical_name: str) -> list[str]:
    """The parts of *canonical_name* split at " oder "; the name alone when there is none."""
    name = (canonical_name or "").strip()
    if not name:
        return []
    parts = [p.strip() for p in f" {name} ".split(_OR) if p.strip()]
    return parts or [name]
