"""title_side.py -- Is a food in the title what the dish is about, or served with it?

"Lachs mit Zitrone" is about the salmon, "Kürbissuppe mit Ingwer" about the pumpkin: what
follows "mit" is a companion the dish survives without. In "Pasta mit Tomatensauce" or
"Omelette mit Pilzen" it is the other way round: pasta and omelette are a frame, and only the
food after "mit" makes it this dish.

Too strict hides a recipe, too lenient offers one that has lost its point. So the food keeps
the title's word unless the words before "mit" are known to be a dish of their own:

- a line of the recipe is named there and is a food a dish can be about ("Kürbis" in
  "Kürbissuppe"); a starch, a seasoning and any word the vocabulary does not know are none, or
- they end in a dish that is complete by its own name ("Brownies", "Panna cotta").

A food the title says is missing ("Käsefreie Lasagne") names no dish, nor does one in front of a
starch ("Kartoffelgnocchi"). In a stuffed dish the food after "mit" is the filling, not a side,
and a sauce is named after what it is made of, so "Poulet in Erdnusssauce" keeps the peanut.

A companion only loses the title's hard 'defining'. Amount, steps and the carrier rule
(``dish_carrier``) still judge it, so the tofu of a curry and a big share of tomatoes stay
defining. Pure functions; the only data read is the cached icon vocabulary.
"""

from __future__ import annotations

import re
from collections.abc import Sequence

from daolicious_ingest.departments import FREE_ENDING, normalize
from daolicious_ingest.ingredient_icons import icon_of
from daolicious_ingest.title_match import ingredient_matches_title

_CONNECTOR = re.compile(r"\s(?:mit|auf|an|in|im|with|on|con|avec)\s", re.IGNORECASE)

# "Schnell auf dem Tisch: Tomatensuppe" -- the dish comes only after the colon or dash.
_THEME_END = re.compile(r":|\s[-\u2013\u2014]\s")

# "Käsefreie", "Käse- und fleischfreie", "cheese-free", "meatless"; the letter before "los" keeps
# Spanish plurals out ("pollos"). "Kohlenhydratarm" is no cabbage and "käsereich" no cheese dish.
_MISSING_ENDING = (
    rf"(?:\w+-\s*(?:,|und|oder|and|or)\s+)*\w+-?"
    rf"(?:{FREE_ENDING}|(?<!l)los(?:e|er|es|en|em)?|(?:arm|reich|reduziert)(?:e|er|es|en|em)?|"
    r"[-\s]free|less)\b"
    r"|\bkohlenhydrat\w*"
)
_WITHOUT = r"\b(?:ohne|without|sin|sans|senza)\s"
# "ohne geriebenen Käse & Speck" runs to the end of the dish, or of its bracket.
_MISSING = re.compile(rf"{_MISSING_ENDING}|{_WITHOUT}[^)]*", re.IGNORECASE)
# "Ohne Zucker und Ei gebackene Brownies": only the foods named, the dish follows.
_MISSING_IN_FRONT = re.compile(
    rf"{_MISSING_ENDING}|{_WITHOUT}\s*[\w-]+"
    r"(?:(?:\s*,|\s+(?:und|oder|and|or|y|o|et|ou|e))\s+[\w-]+)*",
    re.IGNORECASE,
)

_STUFFED = re.compile(
    r"gefüllt|füllung|stuffed|filled|rellen[oa]|farcie?s?\b|ripien[oiae]", re.IGNORECASE
)
# Only behind the connector: a "filling chicken soup" is not stuffed.
_FILLING = re.compile(r"\bfillings?\b", re.IGNORECASE)

_SAUCE_WORD = r"(?:sauce|soße|sosse|sugo|salsa)[ns]?"
# "Tomaten-Rahm-Sauce", "peanut butter sauce", "Tomaten- und Rahmsauce": all of the phrase.
_SAUCE = re.compile(rf"{_SAUCE_WORD}\b", re.IGNORECASE)
_OF = r"\s+(?:aus|von|of|from|de|di|d'|al|alla|alle|au|aux|à)\W?"
# "salsa de tomate", "Sauce aus Tomaten und Rahm": everything that follows.
_SAUCE_OF = re.compile(rf"\b{_SAUCE_WORD}{_OF}.*", re.IGNORECASE)

# Sauces by another name. Only the food in front of them counts: "Pesto" or "Curry" alone is
# served with the dish, and an "Erdnusscurry" is not about its curry powder.
_SAUCE_HEAD = r"(?:pestos?|gravy|jus|dressings?|vinaigrettes?|currys?)"
# "Senfrahm" is a sauce of mustard and cream. Any other cream is one of its own ("Sauerrahm",
# "Kochsahne") or a topping ("Zimtsahne", "Basilikumrahm").
_CREAM_FRONT = (
    r"(?:senf|pilz|champignon|morchel|pfeffer|trüffel|tomaten|käse|gorgonzola|wein|cognac|"
    r"curry|paprika|lauch|zwiebel|spinat|pesto|erdnuss)n?"
)
# In "Pesto-Kartoffeln" and "curry croutons" another food follows, and that is what is served.
_NAMED_SAUCE = re.compile(
    rf"^(?:(?P<front>.*){_SAUCE_HEAD}|(?P<cream>.*{_CREAM_FRONT})-?(?:rahm|sahne))\b"
    r"(?=\s*(?:$|[^\w\s-])|\s+(?:aus|von|vom|nach|für|zum|zur|ohne|of|from|for|without|à|al|alla)\s)",
    re.IGNORECASE,
)
# "Pesto aus Basilikum auf Linsen": up to the next companion. A French "jus de citron" is juice.
_NAMED_SAUCE_OF = re.compile(
    rf"\b(?!jus\s+d){_SAUCE_HEAD}{_OF}((?:(?!{_CONNECTOR.pattern}).)*)", re.IGNORECASE
)
# "In rotem Curry" names no red onion and "in cremiger Sauce" no crème fraîche. "Rote-Bete-Pesto"
# keeps its colour, it is part of the food.
_LOOK = re.compile(
    r"\b(?:(?:rot|grün|gelb|wei(?:ss|ß)|schwarz|braun)(?:e[mnrs]?)?|"
    r"red|green|yellow|white|black|brown|roj[oa]|verde|rouge|vert|cremig(?:e[mnrs]?)?|creamy)\b(?!-)",
    re.IGNORECASE,
)
# Between two companions; not after the hyphen of "Tomaten- und Rahmsauce".
_NEXT_COMPANION = re.compile(
    rf"{_CONNECTOR.pattern}|(?<!-)\s(?:und|and|y|et|e)\s|[,&]", re.IGNORECASE
)

# Starches by their icon, and those the vocabulary does not know: a food in front of one
# ("Kartoffelgnocchi", "Lachs-Spaghetti") is only a part of the frame.
_STARCH_ICONS = frozenset(
    {"bread", "dough", "flatbread", "gnocchi", "grain", "noodles", "pasta", "ravioli", "rice"}
)
_STARCH = re.compile(
    r"(?:cannelloni|fettuccin[ei]|focaccia|linguin[ei]|noodles?|orecchiette|pappardelle|"
    r"arroz|bread|crêpes?|galettes?|pancakes?|pfannkuchen|pila[fvw]s?|rice|rösti|waffeln?|waffles?)\b"
)
# "Kartoffelknödel" are a starch too, but a ball of meat, fish or fruit is the dish itself.
_DUMPLING = re.compile(r"(?:dumplings?|knödeln?|klö(?:ss|ß)en?)\b")
_BALL_ICONS = frozenset(
    {
        "apple", "berry", "cherry", "chicken", "fish", "meat", "mince", "mussel", "pear", "salmon",
        "sausage", "shrimp", "squid", "stone-fruit",
    }
)  # fmt: skip
_BALL_ENDINGS = ("fisch", "fleisch", "geflügel", "hack", "huhn", "hühner")

# The foods a dish can be about, by their icon. A new icon counts only once it is listed here.
_DISH_FOOD_ICONS = frozenset(
    {
        "apple", "artichoke", "asparagus", "avocado", "banana", "bean", "beetroot", "bell-pepper",
        "berry", "broccoli", "cabbage", "carrot", "cauliflower", "celery", "cheese", "cherry",
        "chestnut", "chicken", "chickpea", "chocolate", "corn", "cucumber", "eggplant", "fennel",
        "fig", "fish", "kiwi", "kohlrabi", "leaf", "leek", "lentil", "mango", "meat", "melon",
        "mince", "mozzarella", "mushroom", "mussel", "onion", "orange", "pea", "pear", "pineapple",
        "potato", "pumpkin", "radish", "salmon", "sausage", "shrimp", "soft-cheese", "squid",
        "stone-fruit", "tofu", "tomato", "zucchini",
    }
)  # fmt: skip

# Meat and fish the icon vocabulary does not know: animals in front of a cut, other languages.
_DISH_FOODS = frozenset(
    {
        "ente", "kalb", "rind", "schwein",
        "beef", "chicken", "cod", "duck", "lamb", "pork", "prawn", "salmon", "shrimp", "trout",
        "tuna", "turkey",
        "cerdo", "pollo", "salmón", "ternera",
        "boeuf", "canard", "saumon",
    }
)  # fmt: skip

# Dishes known by their own name; what follows is served with them.
_NAMED_DISH = re.compile(
    r"\b(?:blondies?|brownies?|falafel|gyros|hummus|joghurt|jogurt|meringues?|panna cotta|"
    r"popcorn|porridge|quark|raclette|rührei|tiramisu|topfen|tzatziki)$"
)

# Dishes that say how something is served, not what it is made of; they also end compounds.
# Cut off before a food is looked for: "Salat" does not name the "Salatgurke".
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

# Endings a food's name may change in a compound or plural ("erdbeere", "Erdbeerkuchen").
_ENDING = re.compile(r"(?<=\w{4})(?:e[nrs]?|n|s)$")
_WORD = re.compile(r"[^\W\d_]+")
_MIN_SHARED = 4


def dish_part(title: str) -> str:
    """The title up to its first "mit", "auf", "in" ...; the whole title without one."""
    match = _CONNECTOR.search(title)
    return title[: match.start()] if match else title


def names_only_a_companion(names: Sequence[str], title: str, others: Sequence[str]) -> bool:
    """True when the title names the line only as something served with the dish.

    ``names`` are the line's alternatives, ``others`` the canonical names of the other lines.
    """
    dish = dish_part(title)
    after = title[len(dish) :]
    if not after or _THEME_END.search(after) or _STUFFED.search(title) or _FILLING.search(after):
        return False
    if any(ingredient_matches_title(name, dish, others) for name in names):
        return False
    sauces = _sauces(after)
    if any(_names_the_sauce(name, sauces, others) for name in names):
        return False
    # "Spargel: Risotto mit Käse" -- the theme in front of the colon is not the dish.
    dish = _without_missing(_THEME_END.split(dish)[-1])
    if _NAMED_DISH.search(dish):
        return True
    if _is_starch(dish):
        return False
    return any(_names(word, line) for word in _dish_words(dish) for line in others)


def _names_the_sauce(name: str, sauces: str, others: Sequence[str]) -> bool:
    if name and name.lower() in sauces:
        return True
    # "Red onions" are the onions of the "red onion sauce", "white wine" is not its "red wine".
    looks = {look.lower()[:3] for look in _LOOK.findall(sauces)}
    bare = _LOOK.sub(lambda look: " " if look[0].lower()[:3] in looks else look[0], name).strip()
    plain = _LOOK.sub(" ", sauces)
    return any(ingredient_matches_title(food, plain, others) for food in {name, bare} if food)


def _without_missing(dish: str) -> str:
    """The dish without the foods the title says are missing."""
    rest = _MISSING.sub(" ", dish)
    if not _WORD.search(rest):
        rest = _MISSING_IN_FRONT.sub(" ", dish)
    return rest.lower().rstrip(" (),")


def _is_starch(dish: str) -> bool:
    words = _WORD.findall(dish)
    if _STARCH.search(dish) or any(icon_of(word) in _STARCH_ICONS for word in words):
        return True
    return bool(_DUMPLING.search(dish)) and not any(
        _makes_a_ball(_DUMPLING.sub("", word)) for word in words
    )


def _makes_a_ball(food: str) -> bool:
    """True for a food whose dumplings are a dish of their own ("lachs", "rinds", "chicken")."""
    return (
        # "Erdbeer" and "Kirsch" drop the "e" that the vocabulary knows them with.
        not _BALL_ICONS.isdisjoint({icon_of(food), icon_of(f"{food}e")})
        or bool({food, _ENDING.sub("", food)} & _DISH_FOODS)
        or food.endswith(_BALL_ENDINGS)
    )


def _sauces(after: str) -> str:
    """What the sauces in the title after the dish are named after, in lower case."""
    found = [*_SAUCE_OF.findall(after), *_NAMED_SAUCE_OF.findall(after)]
    for part in _NEXT_COMPANION.split(after):
        if _SAUCE.search(part):
            found.append(part)
        elif named := _NAMED_SAUCE.search(part.strip()):
            found.append(named["front"] or named["cream"] or "")
    return " ".join(found).lower()


def _dish_words(dish: str) -> list[str]:
    """The words that may name a food, compounds also without their frame ("kürbis" for
    "Kürbissuppe"); a frame on its own ("Salat") names none."""
    words: list[str] = []
    for word in _WORD.findall(dish):
        rest = _FRAME.sub("", word)
        words += [normalize(w) for w in {rest, word}] if rest else []
    return words


def _names(word: str, line: str) -> bool:
    """True when the title word names the food of the line, and a dish can be about it.

    Either the word starts with the line's food ("kartoffelgratin" for "kartoffel") or both
    start with the same shorter food ("lachs" for "lachsfilet"). Sharing an adjective
    ("vegane", "weisse" and "weisswein") is not enough.
    """
    for food in normalize(line).split():
        shared = _shared_start(word, food)
        if len(shared) < _MIN_SHARED:
            continue
        if _carries_a_dish(shared) or (
            shared.startswith(_ENDING.sub("", food)) and _carries_a_dish(food)
        ):
            return True
    return False


def _carries_a_dish(food: str) -> bool:
    return icon_of(food) in _DISH_FOOD_ICONS or bool({food, _ENDING.sub("", food)} & _DISH_FOODS)


def _shared_start(first: str, second: str) -> str:
    size = next(
        (i for i, (a, b) in enumerate(zip(first, second, strict=False)) if a != b),
        min(len(first), len(second)),
    )
    return first[:size]
