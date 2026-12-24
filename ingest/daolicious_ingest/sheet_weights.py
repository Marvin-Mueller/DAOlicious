"""sheet_weights.py -- Grams of one counted sheet, slice or leaf ("12 Lasagneblätter").

These lines name their unit inside the food, so the parser finds no unit and the count would
weigh like a vegetable: a dozen lasagne sheets came to 1.2 kg and outweighed the sauce. The
shape word ("-blätter", "-platten", "-scheiben") says how the piece was cut, the word in front of
it which food it is.

A leaf of an unknown food is light, so leaves share one default. Slices and sheets do not: a
"Lachstranche" is a whole steak, so only foods known to be cut thin get the slice weight, and
everything else keeps the weight of a piece. Too light would be the unsafe side, because it can
turn a carrying ingredient into a side.

Sources of the weights (rounded, medium piece):
  - lasagne sheet 17 g: Barilla labels in Open Food Facts, 3 sheets = 51 g (0076808515589)
    and 1 sheet = 15 g (8076809523738)
  - rice paper 10 g: fddb.info, sheet of 22 cm
  - filo 19 g, cabbage 23 g, iceberg lettuce 8 g, spinach 10 g, chard 48 g: household portions
    of USDA FoodData Central, SR Legacy
  - veal shank slice 300 g: the usual butcher's cut in recipes ("4 Kalbsbeinscheiben à 300 g")
The others are typical values of the same order of magnitude.

Pure: no I/O.
"""

from __future__ import annotations

LEAF_GRAMS = 2.0
SLICE_GRAMS = 25.0
_PIECE_GRAMS = 100.0

_LEAF_WORDS = ("blättchen", "blätter", "blatt", "leaves", "leaf")
_SHEET_WORDS = ("platten", "platte", "sheets", "sheet")
_SLICE_WORDS = ("scheiben", "scheibe", "tranchen", "tranche", "slices", "slice")

#: "2 Zwiebeln in Scheiben" are onions, "1 Kohlrabi mit Blatt" is a kohlrabi.
_NOT_THE_SHAPE_AFTER = frozenset({"in", "mit", "ohne", "zu", "with", "without", "into"})

#: Sheets of dough, whichever shape word the recipe uses. Matched on the end of the food.
_SHEETS: dict[str, float] = {
    "blätterteig": _PIECE_GRAMS,  # a frozen square is close to a piece, not to filo
    "puff pastry": _PIECE_GRAMS,
    **dict.fromkeys(("lasagne", "lasagna", "lasagneteig", "nudel", "nudelteig"), 17.0),
    **dict.fromkeys(("pasta", "pastateig"), 17.0),
    **dict.fromkeys(("filo", "filoteig", "phyllo", "yufka", "yufkateig", "strudelteig"), 19.0),
    **dict.fromkeys(("reis", "reispapier", "reisteig", "rice paper"), 10.0),
    **dict.fromkeys(("wantan", "wan-tan", "wonton", "gyoza", "frühlingsrolle"), 10.0),
    "nori": LEAF_GRAMS,
}

#: Leaves far from ``LEAF_GRAMS``. Matched on the end of the food, the longest key wins.
_LEAVES: dict[str, float] = {
    **_SHEETS,
    "teig": 19.0,
    **dict.fromkeys(("kohl", "kabis", "wirsing", "weisskraut", "rotkraut", "cabbage"), 23.0),
    "rosenkohl": LEAF_GRAMS,
    **dict.fromkeys(("salat", "lattich", "lettuce"), 8.0),
    **dict.fromkeys(("spinat", "spinach"), 10.0),
    **dict.fromkeys(("babyspinat", "baby spinach"), LEAF_GRAMS),
    **dict.fromkeys(("mangold", "krautstiel", "chard"), 48.0),
    # "Blatt" is also the shoulder of an animal, and "Eichblatt" a head of lettuce.
    **dict.fromkeys(("reh", "hirsch", "wild", "wildschwein", "gams", "lamm"), _PIECE_GRAMS),
    **dict.fromkeys(("kalb", "kalbs", "rind", "rinds", "rinder", "schwein"), _PIECE_GRAMS),
    **dict.fromkeys(("schweine", "schweins", "schulter", "hasen", "eich"), _PIECE_GRAMS),
}

#: Slices through the bone of a shank: "4 Beinscheiben", "4 Scheiben Kalbshaxe".
_SHANKS: dict[str, float] = dict.fromkeys(("bein", "haxe", "hachse", "ossobuco"), 300.0)

#: Foods whose slices are thin; a loaf of "Fleischkäse" is cut thick.
_SLICES: dict[str, float] = {
    **_SHANKS,
    **dict.fromkeys(("brot", "toast", "baguette", "bread"), SLICE_GRAMS),
    **dict.fromkeys(("käse", "cheese", "gouda", "cheddar", "mozzarella"), SLICE_GRAMS),
    **dict.fromkeys(("emmentaler", "raclette"), SLICE_GRAMS),
    **dict.fromkeys(("fleischkäse", "leberkäse"), _PIECE_GRAMS),
    **dict.fromkeys(("speck", "bacon", "schinken", "ham", "salami"), SLICE_GRAMS),
    **dict.fromkeys(("wurst", "mortadella", "räucherlachs", "rauchlachs"), SLICE_GRAMS),
    **dict.fromkeys(("zitrone", "limette", "orange", "lemon", "lime"), SLICE_GRAMS),
    **dict.fromkeys(("gurke", "tomate", "zwiebel", "ingwer", "knoblauch"), SLICE_GRAMS),
}


def _weight(food: str, weights: dict[str, float], default: float) -> float:
    """The weight of the longest key that ends the food, with or without a joining n."""
    keys = [k for k in weights if food.endswith((k, k + "n"))]
    return weights[max(keys, key=len)] if keys else default


def leaf_grams(food: str) -> float:
    """Grams of one leaf or sheet of a food ("wirsing" of "4 Blatt Wirsing")."""
    return _weight(food, _LEAVES, LEAF_GRAMS)


def slice_grams(food: str) -> float:
    """Grams of one slice when the line writes the unit itself ("4 Scheiben Kalbshaxe")."""
    return _weight(food, _SHANKS, SLICE_GRAMS)


def shaped_piece_grams(name: str) -> float | None:
    """Grams of one counted sheet, slice or leaf; None when the name counts none of them.

    ``name`` is lowercase with ß as ss. The shape stands behind its food ("lasagneblätter",
    "bacon slices") or in front of it ("blätter lasagne", "slices bacon").
    """
    words = name.replace(",", " ").split()
    for i, word in enumerate(words):
        if word in _NOT_THE_SHAPE_AFTER:
            return None
        for shapes, weigh in (
            (_LEAF_WORDS, leaf_grams),
            (_SHEET_WORDS, lambda food: _weight(food, _SHEETS, _PIECE_GRAMS)),
            (_SLICE_WORDS, lambda food: _weight(food, _SLICES, _PIECE_GRAMS)),
        ):
            if shape := next((s for s in shapes if word.endswith(s)), None):
                compound = word.removesuffix(shape).rstrip("-")
                return weigh(compound or " ".join(words[i + 1 :]) or " ".join(words[:i]))
    return None
