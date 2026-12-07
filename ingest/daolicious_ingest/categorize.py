"""categorize.py -- Suggest categories for a recipe (ADR 0012, plan recipe-management stage 2).

Ingest-side heuristic, deterministic and offline: the recipe title, the source's own
categories/keywords (schema.org ``recipeCategory`` / ``keywords`` where the scraper has
them) and the ingredient names are matched against a small vocabulary. The result is a
list of fixed keys (``"suppe"``, ``"dessert"`` ...) that the app shows in the reader's
language. People can change them in the app; their changes live outside recipes.db.

Keep the vocabulary small: a category has to help find a recipe, not describe it.
"""

from __future__ import annotations

import re
import unicodedata
from collections.abc import Iterable

# Fixed category keys, in display order. The app has a text "Tag.<key>" for each.
CATEGORIES: tuple[str, ...] = (
    "fruehstueck",
    "vorspeise",
    "suppe",
    "salat",
    "hauptgericht",
    "beilage",
    "sauce",
    "dessert",
    "backen",
    "snack",
    "getraenk",
)

# Word stems per category, matched against the title and the source's categories as a
# whole word, word start or word end ("Kartoffelsalat" -> salat); short stems only as
# whole words, see _matches.
_TITLE_STEMS: dict[str, tuple[str, ...]] = {
    "fruehstueck": (
        "fruhstuck",
        "breakfast",
        "musli",
        "muesli",
        "porridge",
        "granola",
        "pancake",
        "omelett",
        "omelette",
        "ruhrei",
        "overnight oats",
        "brunch",
    ),
    "vorspeise": (
        "vorspeise",
        "starter",
        "appetizer",
        "antipasti",
        "bruschetta",
        "carpaccio",
        "tapas",
    ),
    "suppe": ("suppe", "soup", "eintopf", "bruhe", "chowder", "ramen", "minestrone", "gazpacho"),
    "salat": ("salat", "salad", "bowl"),
    "hauptgericht": (
        "hauptgericht",
        "hauptspeise",
        "main course",
        "main dish",
        "abendessen",
        "dinner",
    ),
    "beilage": ("beilage", "side dish", "pure", "puree", "rosti", "kroketten", "gnocchi"),
    "sauce": (
        "sauce",
        "sosse",
        "dip",
        "dressing",
        "pesto",
        "chutney",
        "hummus",
        "aioli",
        "marinade",
    ),
    "dessert": (
        "dessert",
        "nachtisch",
        "nachspeise",
        "mousse",
        "pudding",
        "tiramisu",
        "panna cotta",
        "creme brulee",
        "sorbet",
        "kompott",
        "crumble",
        "parfait",
        "eis",
        "eiscreme",
        "vanilleeis",
        "schokoladeneis",
        "erdbeereis",
    ),
    "backen": (
        "kuchen",
        "torte",
        "brot",
        "brotchen",
        "muffin",
        "muffins",
        "kekse",
        "platzchen",
        "geback",
        "waffeln",
        "strudel",
        "zopf",
        "cookies",
        "brownies",
        "brownie",
        "scones",
        "tarte",
        "cake",
        "bread",
        "backen",
    ),
    "snack": ("snack", "fingerfood", "happchen", "energy balls", "cracker", "chips"),
    "getraenk": (
        "getrank",
        "drink",
        "smoothie",
        "limonade",
        "saft",
        "shake",
        "punsch",
        "sirup",
        "cocktail",
        "tee",
        "eistee",
    ),
}

# Courses that are not a main dish: when none of them (and no main hint) matched, a
# recipe with a filling ingredient is most likely a main dish.
_NOT_MAIN = {
    "fruehstueck",
    "vorspeise",
    "suppe",
    "salat",
    "beilage",
    "sauce",
    "dessert",
    "backen",
    "snack",
    "getraenk",
}

_MAIN_INGREDIENT_STEMS: tuple[str, ...] = (
    "fleisch",
    "hackfleisch",
    "hahnchen",
    "huhn",
    "pute",
    "rind",
    "schwein",
    "lamm",
    "fisch",
    "lachs",
    "nudeln",
    "spaghetti",
    "pasta",
    "teigwaren",
    "reis",
    "kartoffel",
    "linsen",
    "kichererbsen",
    "tofu",
    "eier",
)


def suggest_tags(
    title: str,
    ingredient_names: Iterable[str] = (),
    source_categories: Iterable[str] = (),
) -> list[str]:
    """Return category keys for a recipe, in the order of :data:`CATEGORIES`.

    Parameters
    ----------
    title:
        Recipe title as stored.
    ingredient_names:
        Canonical ingredient names (used only to recognise a main dish).
    source_categories:
        The source's own categories or keywords, if the scraper has them.
    """
    words = _words(title) + [w for c in source_categories for w in _words(c)]
    text = " ".join(words)
    found = {
        key
        for key, stems in _TITLE_STEMS.items()
        if any(_matches(stem, words, text) for stem in stems)
    }

    if not found & _NOT_MAIN and "hauptgericht" not in found:
        # The title counts too ("Pasta mit Zucchini"); "ei" is a whole word only ("Reis").
        ingredients = words + [w for name in ingredient_names for w in _words(name)]
        if "ei" in ingredients or any(
            any(w.startswith(s) or w.endswith(s) for s in _MAIN_INGREDIENT_STEMS)
            for w in ingredients
        ):
            found.add("hauptgericht")

    return [key for key in CATEGORIES if key in found]


def source_categories(scraper: object) -> list[str]:
    """The page's own categories and keywords (schema.org recipeCategory, keywords).

    recipe-scrapers returns them as a comma-separated string or a list; a missing
    field or any scraper error means none.
    """
    found: list[str] = []
    for name in ("category", "keywords"):
        getter = getattr(scraper, name, None)
        if not callable(getter):
            continue
        try:
            value = getter()
        except Exception:
            continue
        items = value.split(",") if isinstance(value, str) else value
        if isinstance(items, list | tuple):
            found += [str(i).strip() for i in items if str(i).strip()]
    return found


_SHORT_STEM = 4


def _matches(stem: str, words: list[str], text: str) -> bool:
    """Multi-word stems match as a phrase; single stems as a word, word start or word end."""
    if " " in stem:
        return f" {stem} " in f" {text} "
    # Short stems ("eis", "dip", "tee") only as whole words ("Reis" is no ice cream).
    if len(stem) <= _SHORT_STEM:
        return stem in words
    return any(w == stem or w.startswith(stem) or w.endswith(stem) for w in words)


def _words(text: str) -> list[str]:
    """Lower-case words without accents; umlauts folded like the app's search (ä -> a)."""
    folded = unicodedata.normalize("NFKD", text.lower().replace("ß", "ss"))
    plain = "".join(c for c in folded if not unicodedata.combining(c))
    return re.findall(r"[a-z0-9]+", plain)
