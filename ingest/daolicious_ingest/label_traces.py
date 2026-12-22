"""label_traces.py -- What a product label says under "may contain", pure (ADR 0032 item 6).

Two sources name traces: the ``traces_tags`` of Open Food Facts and the statement itself
("Kann Spuren von Weizen und Buchweizen enthalten"), which many ingredient texts still carry.
The tags alone are not enough: Open Food Facts files wheat under gluten and has no tag of its
own for buckwheat, which is no EU label allergen.

The statement is cut out of the ingredient list, because a trace is no ingredient: left in, it
would be rated as contained. Only what the label names counts; "Gluten" never becomes wheat.
"""

from __future__ import annotations

import re
from collections.abc import Iterable

# Open Food Facts trace tags -> our trait names (FoodTraits in the domain). Tags we do not
# rate are dropped; the label still says them. A name Open Food Facts does not know stays a
# tag in the language it was typed in ("de:buchweizen").
_TAG_TRAITS = {
    "en:gluten": "Gluten",
    "en:crustaceans": "Crustaceans",
    "en:eggs": "Egg",
    "en:fish": "Fish",
    "en:peanuts": "Peanut",
    "en:soybeans": "Soy",
    "en:milk": "Milk",
    "en:nuts": "TreeNuts",
    "en:celery": "Celery",
    "en:mustard": "Mustard",
    "en:sesame-seeds": "Sesame",
    "en:sulphur-dioxide-and-sulphites": "Sulphites",
    "en:lupin": "Lupin",
    "en:molluscs": "Molluscs",
    "en:wheat": "Wheat",
    "de:weizen": "Wheat",
    "en:buckwheat": "Buckwheat",
    "de:buchweizen": "Buckwheat",
}
#: Trace tag -> trait name, for sources that name traits (label photo).
TRACE_TAGS = dict(_TAG_TRAITS)
#: The trait names a "may contain" list can name, as the app reads them (label photo answer).
TRACE_TRAIT_NAMES = sorted(set(_TAG_TRAITS.values()))

_NUT = r"n(?:ü|ue|u)(?:ss|ß)"
# Words of the statement -> trait. A single nut stands for "nuts", as in the tags.
_WORD_TRAITS = [
    (re.compile(pattern, re.IGNORECASE), trait)
    for pattern, trait in (
        (r"(?<!buch)weizen|dinkel|gr(?:ü|ue)nkern|emmer|einkorn|kamut|khorasan|triticale", "Wheat"),
        (r"buchweizen", "Buckwheat"),
        (r"gluten(?!frei)|roggen|gerste|hafer", "Gluten"),
        (r"krebs|krusten|garnele|krabbe|hummer", "Crustaceans"),
        (r"\b(?:h(?:ü|ue)hner)?ei(?:er\w*|wei(?:ß|ss)|gelb|klar|bestandteil\w*)?\b", "Egg"),
        (r"(?<!tinten)fisch", "Fish"),
        (rf"erd{_NUT}", "Peanut"),
        (r"soja", "Soy"),
        (r"(?<!kokos)milch|la[kc]tose|molke", "Milk"),
        (
            rf"(?<!erd)(?<!kokos)(?<!muskat){_NUT}|schalenfr(?:ü|ue|u)cht|schalenobst"
            r"|(?<!erd)mandel|cashew|pistazie|pe[kc]an|ma[kc]adamia",
            "TreeNuts",
        ),
        (r"sellerie", "Celery"),
        (r"senf", "Mustard"),
        (r"sesam", "Sesame"),
        (r"sulfit|schwefeldioxid", "Sulphites"),
        (r"lupine", "Lupin"),
        (r"weichtier|muschel|schnecke|tintenfisch|kalmar", "Molluscs"),
        (r"pinienkern", "PineNuts"),
        (r"h(?:ü|ue)lsenfr(?:ü|ue)cht|kichererbse|linse|\berbse", "Legumes"),
    )
]

# One sentence without its end; whole brackets may stand in it, an open one ends it ("Salz
# (kann Weizen enthalten)").
_REST = r"(?:\([^()]*\)|\[[^\[\]]*\]|[^.()\[\]])"
_LEAD = r"(?:\ballerg\w*\s*:\s*)?(?:\b(?:dieses|das|der)\s+(?:produkt|erzeugnis|artikel)\s+)?"
_VERB = r"\b(?:enthalten|aufweisen|vorkommen)\b"
_STATEMENT = re.compile(
    _LEAD
    + "(?:"
    # The full form ("Kann Spuren von Nüssen enthalten") and the list form ("Kann enthalten: …")
    + rf"\bkann\b{_REST}{{0,400}}?{_VERB}(?:\s*(?::|\bvon\b){_REST}*)?"
    # "Kann Spuren von Nüssen", "Enthält möglicherweise Nüsse", "Spuren von Nüssen möglich"
    + rf"|(?:\bkann\s+|\benth(?:ä|ae)lt\s+)?(?<!keine )\bspuren\b{_REST}*"
    + rf"|\benth(?:ä|ae)lt\s+(?:m(?:ö|oe)glicherweise|eventuell)\b{_REST}*"
    + ")",
    re.IGNORECASE,
)


def split_traces(text: str) -> tuple[str, set[str]]:
    """The ingredient text without its "may contain" statements, and the traits they name."""
    named: set[str] = set()

    def cut(match: re.Match[str]) -> str:
        named.update(_named(match.group(0)))
        return ","  # what stood before and after the statement stays two separate lines

    return _STATEMENT.sub(cut, text.replace("_", "")), named


def trace_traits(tags: object, named: Iterable[str] = ()) -> list[str]:
    """Trait names of the trace tags and the statement together, sorted, without duplicates.

    Wheat always brings gluten along: a label that names only wheat concerns both.
    """
    known = tags if isinstance(tags, list) else []
    traits = {_TAG_TRAITS[t] for t in known if isinstance(t, str) and t in _TAG_TRAITS}
    traits.update(named)
    if "Wheat" in traits:
        traits.add("Gluten")
    return sorted(traits)


def _named(statement: str) -> set[str]:
    return {trait for pattern, trait in _WORD_TRAITS if pattern.search(statement)}
