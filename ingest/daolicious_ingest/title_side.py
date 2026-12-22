"""title_side.py -- Is a food in the title what the dish is about, or served with it?

"Lachs mit Zitrone" is about the salmon, "Kürbissuppe mit Ingwer" about the pumpkin: what
follows "mit" is a companion the dish survives without. In "Pasta mit Tomatensauce" or
"Omelette mit Pilzen" it is the other way round: pasta and omelette are a frame, and only the
food after "mit" makes it this dish.

A food named only after the connecting word is therefore a companion when what stands before
it is a dish of its own:

- a line of the recipe is named there apart from the frame ("Kürbis" in "Kürbissuppe"), and
  it is more than a neutral starch, or
- nothing is named there and there is no frame either ("Brownies", "Panna cotta").

A companion only loses the title's hard 'defining'. Amount, steps and the carrier rule
(``dish_carrier``) still judge it, so the tofu of a curry and a big share of tomatoes stay
defining. When unsure the food keeps the title's word: too strict hides a recipe, too lenient
offers one that has lost its point. Pure functions; the only data read is the cached icon
vocabulary.
"""

from __future__ import annotations

import re
from collections.abc import Sequence

from daolicious_ingest.ingredient_icons import icon_of
from daolicious_ingest.title_match import ingredient_matches_title

_CONNECTOR = re.compile(r"\s(?:mit|auf|an|in|im|with|on|con|avec)\s", re.IGNORECASE)

# Starches that carry whatever is put on or in them.
_NEUTRAL_ICONS = frozenset(
    {"bread", "dough", "flatbread", "flour", "gnocchi", "grain", "noodles", "pasta", "ravioli",
     "rice"}
)  # fmt: skip

# Dishes that say how something is served, not what it is made of; they also end compounds.
_FRAMES: tuple[str, ...] = (
    # de
    "auflauf", "aufstrich", "bowl", "burger", "burrito", "calzone", "creme", "crostini",
    "curry", "dessert", "drink", "eintopf", "enchilada", "fladen", "flammkuchen", "frittata",
    "füllung", "gericht", "glace", "gratin", "guetzli", "knödel", "konfitüre", "kuchen",
    "lasagne", "marmelade", "menü", "mousse", "muffin", "omelett", "omelette", "pfanne",
    "pizza", "plätzchen", "quesadilla", "quiche", "ragout", "risotto", "rolle", "röllchen",
    "salat", "sandwich", "sauce", "schnecke", "smoothie", "sorbet", "soße", "spiess", "spieß",
    "strudel", "suppe", "taco", "tarte", "tasche", "teller", "toast", "topf(?!en)", "torte",
    "törtchen", "wähe",
    # en, fr, it, es
    "bruschetta", "(?<!pan)cake", "casserole", "cookie", "ensalada", "gelato", "insalata",
    "salad", "salade", "skewer", "soup", "soupe", "stew", "tart", "torta", "tortilla", "zuppa",
)  # fmt: skip

# Too short to end a compound safely: "eis" also ends "Reis", "pie" ends "Harpie".
_SHORT_FRAMES: tuple[str, ...] = (
    "bake", "dip", "eis", "jam", "pie", "sopa", "stir-fry", "sushi", "wok", "wrap",
)  # fmt: skip

_FRAME = re.compile(
    rf"(?:{'|'.join(_FRAMES)}|\b(?:{'|'.join(_SHORT_FRAMES)}))(?:e|n|en|er|s)?(?!\w)"
)

# "Cremige Suppe" names no cream.
_ADJECTIVE = re.compile(r"(?:ig|isch|lich)e[mnrs]?$")


def dish_part(title: str) -> str:
    """The title up to its first "mit", "auf", "in" ...; the whole title without one."""
    match = _CONNECTOR.search(title)
    return title[: match.start()] if match else title


def names_only_a_companion(names: Sequence[str], title: str, others: Sequence[str]) -> bool:
    """True when the title names the line only as something served with the dish.

    ``names`` are the line's alternatives, ``others`` the canonical names of the other lines.
    """
    dish = dish_part(title)
    if dish == title or any(ingredient_matches_title(name, dish, others) for name in names):
        return False
    foods, framed = _without_frame(dish)
    named = [other for other in others if ingredient_matches_title(other, foods)]
    if named:
        return any(icon_of(other) not in _NEUTRAL_ICONS for other in named)
    return not framed


def _without_frame(dish: str) -> tuple[str, bool]:
    """The dish words without frames and starches ("kürbis" for "Kürbissuppe"), and whether
    there was one."""
    framed = False
    foods: list[str] = []
    for word in dish.lower().split():
        rest = _FRAME.sub("", word)
        if icon_of(rest) in _NEUTRAL_ICONS:
            rest = ""
        framed = framed or rest != word
        if rest and not _ADJECTIVE.search(rest):
            foods.append(rest)
    return " ".join(foods), framed
