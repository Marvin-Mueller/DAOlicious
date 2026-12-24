"""sheet_weights.py -- Grams of one counted sheet, slice or leaf ("12 Lasagneblätter").

These lines name their unit inside the food, so the parser finds no unit and the count would
weigh like a vegetable: a dozen lasagne sheets came to 1.2 kg and outweighed the sauce. The
shape word ("-blätter", "-platten", "-scheiben") says how the piece was cut, the word in front of
it which food it is.

Only a known food gets a sheet, slice or leaf weight, and only when every other word in front of
the shape is a plain description ("grosse Salatblätter"). Everything else keeps the weight of a
piece: a "Rehblatt" is a shoulder, a "Lachstranche" a steak, "6 cups spinach leaves" a bowl full
and "1 Sellerie inkl. Blätter" a whole vegetable. Too light would be the unsafe side, because it
can turn a carrying ingredient into a side.

Sources of the weights (rounded, medium piece):
  - lasagne sheet 17 g: Barilla labels in Open Food Facts, 3 sheets = 51 g (0076808515589)
    and 1 sheet = 15 g (8076809523738)
  - rice paper 10 g: fddb.info, sheet of 22 cm
  - filo 19 g, cabbage 23 g, iceberg lettuce 8 g, spinach 10 g, chard 48 g: household portions
    of USDA FoodData Central, SR Legacy; grape leaf 3 g from the same source
  - veal shank slice 300 g: the usual butcher's cut in recipes ("4 Kalbsbeinscheiben à 300 g")
The others are typical values of the same order of magnitude.

Pure: no I/O.
"""

from __future__ import annotations

from collections.abc import Sequence

LEAF_GRAMS = 2.0
SLICE_GRAMS = 25.0
_PIECE_GRAMS = 100.0
_FILO_GRAMS = 19.0
_PASTA_GRAMS = 17.0
_WRAPPER_GRAMS = 10.0

_LEAF_WORDS = ("blättchen", "blätter", "blatt", "leaves", "leaf")
_SHEET_WORDS = ("platten", "platte", "sheets", "sheet")
_SLICE_WORDS = ("scheiben", "scheibe", "tranchen", "tranche", "slices", "slice")
_PLURALS = frozenset({"blätter", "leaves", "platten", "sheets", "scheiben", "tranchen", "slices"})

#: Descriptions that may stand next to a counted leaf, sheet or slice, matched on the start of
#: the word. A word that is not here ("cups", "Schachtel", "inkl.") may change what is counted.
_DESCRIPTIONS = (
    "frisch", "gross", "klein", "mittel", "dünn", "getrocknet", "jung", "zart", "grün", "rot",
    "gelb", "weiss", "hell", "dunkel", "dunkl", "ganz", "schön", "fein", "gekocht", "vorgekocht",
    "roh", "tk", "tiefgekühlt", "bio", "rund", "eisberg", "geräuchert", "gebraten",
    "fresh", "large", "small", "medium", "thin", "dried", "young", "tender", "green", "red",
    "yellow", "white", "whole", "cooked", "uncooked", "organic", "iceberg", "romaine", "smoked",
    "frozen", "kaffir",
)  # fmt: skip

#: Behind the food a description starts here: "4 Blätter Filoteig aus dem Kühlregal".
_END_OF_FOOD = frozenset(
    {
        *("in", "mit", "ohne", "zu", "zum", "zur", "für", "aus", "à", "je", "und", "oder"),
        *("vom", "von", "with", "without", "into", "for", "from", "and", "or", "/", "+", "&"),
    }
)
_OF = frozenset({"vom", "von", "of"})

#: Measures the parser does not know as a unit: the count belongs to them, not to the leaves.
_MEASURES = frozenset(
    {
        *("cup", "cups", "bunch", "bunches", "head", "heads", "handful", "handfuls", "stalk"),
        *("stalks", "sprig", "sprigs", "pack", "packs", "package", "packages", "packet", "packets"),
        *("box", "boxes", "bag", "bags", "container", "containers", "schachtel", "schachteln"),
        *("paket", "pakete", "pkg", "pkg.", "pckg.", "pkt", "pkt.", "karton", "kartons", "tasse"),
        *("tassen", "beutel", "tüte", "tüten", "schale", "schalen", "kopf", "köpfe", "topf"),
        *("töpfe", "packung", "packungen", "bund", "bündel", "pound", "pounds", "ounce", "ounces"),
    }
)

#: "1 cabbage, leaves separated" is a whole cabbage.
_TAKEN_OFF = frozenset({"separated", "removed", "detached", "abgelöst", "entfernt", "getrennt"})

#: Sheets of dough, whichever shape word the recipe uses. Matched on the end of a word, the
#: longest key wins; "=" in front asks for the whole word.
_SHEETS: dict[str, float] = {
    "blätterteig": _PIECE_GRAMS,  # a frozen square is close to a piece, not to filo
    "puff pastry": _PIECE_GRAMS,
    **dict.fromkeys(("lasagne", "lasagna", "lasagneteig", "cannelloni"), _PASTA_GRAMS),
    **dict.fromkeys(("nudel", "nudelteig", "pasta", "pastateig"), _PASTA_GRAMS),
    **dict.fromkeys(("filo", "filoteig", "phyllo", "phylloteig", "fillo"), _FILO_GRAMS),
    **dict.fromkeys(("filo dough", "phyllo dough", "fillo dough"), _FILO_GRAMS),
    **dict.fromkeys(("filo pastry", "phyllo pastry", "fillo pastry"), _FILO_GRAMS),
    **dict.fromkeys(("yufka", "yufkateig", "strudel", "strudelteig"), _FILO_GRAMS),
    **dict.fromkeys(("kataifi", "kadaif", "brik", "brick", "brickteig"), _FILO_GRAMS),
    **dict.fromkeys(("reis", "reispapier", "reisteig", "rice paper"), _WRAPPER_GRAMS),
    **dict.fromkeys(("wantan", "wan-tan", "wonton", "wantanteig"), _WRAPPER_GRAMS),
    **dict.fromkeys(("gyoza", "gyozateig", "dumpling", "dumplingteig"), _WRAPPER_GRAMS),
    **dict.fromkeys(("jiaozi", "frühlingsrolle", "frühlingsrollenteig"), _WRAPPER_GRAMS),
    **dict.fromkeys(("nori", "gelatine", "gelatin"), LEAF_GRAMS),
}

_LEAVES: dict[str, float] = {
    **_SHEETS,
    "=teig": _FILO_GRAMS,
    **dict.fromkeys(("kohl", "kabis", "wirsing", "wirz", "cabbage", "kale"), 23.0),
    **dict.fromkeys(("weisskraut", "rotkraut"), 23.0),
    **dict.fromkeys(("salat", "lattich", "lettuce", "radicchio", "chicorée"), 8.0),
    **dict.fromkeys(("spinat", "spinach"), 10.0),
    **dict.fromkeys(("mangold", "krautstiel", "chard"), 48.0),
    **dict.fromkeys(("=wein", "=reben", "weinreben", "grape", "vine"), 3.0),
    **dict.fromkeys(
        (
            *("babyspinat", "baby spinach", "rosenkohl", "brussels sprout", "rucola", "rauke"),
            *("basilikum", "basil", "salbei", "sage", "minz", "minze", "mint", "lorbeer", "bay"),
            *("petersilie", "parsley", "koriander", "cilantro", "coriander", "melisse"),
            *("thymian", "thyme", "oregano", "majoran", "estragon", "tarragon", "liebstöckel"),
            *("bärlauch", "kresse", "sauerampfer", "brennnessel", "löwenzahn", "shiso"),
            *("perilla", "curry", "limette", "lime", "pandan", "sellerie", "arugula", "=rose"),
        ),
        LEAF_GRAMS,
    ),
}

#: Foods whose slices are thin; a loaf of "Fleischkäse" is cut thick, and a slice through the
#: bone of a shank ("4 Beinscheiben") is a portion of its own.
_SLICES: dict[str, float] = {
    **dict.fromkeys(("bein", "beinscheibe", "haxe", "hachse"), 300.0),
    **dict.fromkeys(("ossobuco", "osso buco", "osso bucco"), 300.0),
    **dict.fromkeys(("brot", "toast", "baguette", "bread"), SLICE_GRAMS),
    **dict.fromkeys(("käse", "cheese", "gouda", "cheddar", "mozzarella"), SLICE_GRAMS),
    **dict.fromkeys(("emmentaler", "raclette"), SLICE_GRAMS),
    **dict.fromkeys(("fleischkäse", "leberkäse"), _PIECE_GRAMS),
    **dict.fromkeys(("speck", "bacon", "schinken", "ham", "salami"), SLICE_GRAMS),
    **dict.fromkeys(("wurst", "mortadella", "räucherlachs", "rauchlachs"), SLICE_GRAMS),
    **dict.fromkeys(("zitrone", "limette", "orange", "lemon", "lime"), SLICE_GRAMS),
    **dict.fromkeys(("gurke", "tomate", "zwiebel", "ingwer", "knoblauch"), SLICE_GRAMS),
}

_SHAPES = ((_LEAF_WORDS, _LEAVES), (_SHEET_WORDS, _SHEETS), (_SLICE_WORDS, _SLICES))


def leaf_grams(food: str) -> float:
    """Grams of one leaf when the line writes the unit itself ("4 Blatt Wirsing")."""
    return _weight_behind(food.split(), _LEAVES) or LEAF_GRAMS


def slice_grams(food: str) -> float:
    """Grams of one slice when the line writes the unit itself ("4 Scheiben Kalbshaxe")."""
    return _weight_behind(food.split(), _SLICES) or SLICE_GRAMS


def shaped_piece_grams(name: str, count: float) -> float | None:
    """Grams of one counted sheet, slice or leaf; None when the count means something else.

    ``name`` is lowercase with ß as ss. The shape stands behind its food ("lasagneblätter",
    "bacon slices") or in front of it ("blätter lasagne", "slices bacon").
    """
    words = name.replace(",", " , ").replace("/", " / ").split()
    if not _MEASURES.isdisjoint(words):
        return None
    for i, word in enumerate(words):
        for shapes, weights in _SHAPES:
            if shape := next((s for s in shapes if word.endswith(s)), None):
                # One of several leaves is a whole plant or a pack: "1 cabbage leaves separated".
                if count <= 1 and shape in _PLURALS:
                    return None
                compound = word.removesuffix(shape).rstrip("-")
                return _shape_weight(words[:i], compound, words[i + 1 :], weights, word)
    return None


def _shape_weight(
    before: Sequence[str],
    compound: str,
    after: Sequence[str],
    weights: dict[str, float],
    word: str,
) -> float | None:
    if after and after[0] in _TAKEN_OFF:
        return None
    if compound:
        return _best(compound, weights)[1] if _only_descriptions(before) else None
    if _only_descriptions(before):
        # "Leaf lettuce" is a kind of lettuce, not one leaf of it.
        return None if word == "leaf" and "lettuce" in after else _weight_behind(after, weights)
    key, grams = _best(" ".join(before), weights)
    return grams if _only_descriptions(before[: -len(key.split()) or None]) else None


def _only_descriptions(words: Sequence[str]) -> bool:
    return all(word.startswith(_DESCRIPTIONS) for word in words)


def _weight_behind(words: Sequence[str], weights: dict[str, float]) -> float | None:
    """The weight of the food at the start of ``words``, whatever describes it further on."""
    start = 1 if words and words[0] in _OF else 0
    end = next((i for i in range(start, len(words)) if words[i] in _END_OF_FOOD), len(words))
    found = [_best(" ".join(words[start:i]), weights) for i in range(start + 1, end + 1)]
    return max(found, key=lambda hit: len(hit[0]), default=("", None))[1]


def _best(food: str, weights: dict[str, float]) -> tuple[str, float | None]:
    """The longest key that ends the food, with or without a joining n, and its weight."""
    keys = [k for k in weights if _ends_with(food, k)]
    key = max(keys, key=len, default="")
    return key, weights.get(key)


def _ends_with(food: str, key: str) -> bool:
    if key.startswith("="):
        return food.rsplit(" ", 1)[-1] in {key[1:], key[1:] + "n"}
    return food.endswith((key, key + "n"))
