"""crescents.py -- Tell pasta from pastry where a line only says "Hörnchen".

The word means both, and only the recipe tells which: pasta is cooked al dente, a pastry is
counted, warmed up or cut open. The settled name decides which gluten-free swap fits
(``Crescents.cs``). A potato variety carries the name too, so a recipe that speaks of potatoes
needs the word "al dente" or "Nudeln". Without a sign, or with two that disagree, nothing is
settled and the line gets no swap.

Read as pasta, a line loses the milk and nuts a pastry may hold. So pasta needs a sentence that
says the crescents themselves are cooked: from the word "Hörnchen" to the verb only words of the
pot may stand (``_POT_WORD``). Any other word, another food or an unknown verb, leaves it open.

Pure function, no I/O.
"""

from __future__ import annotations

import re
from collections.abc import Sequence

from daolicious_ingest.parse_ingredients import ParsedIngredient
from daolicious_ingest.step_clauses import clauses_of
from daolicious_ingest.step_sentences import all_sentences

CRESCENT = "hörnchen"
PASTA = "hörnchennudeln"
PASTRY = "frühstückshörnchen"

_NAMED = re.compile(r"(?<![\w-])hörnchen(?![\w-])")
_POTATO = re.compile(r"kartoffel|bamberger|erdäpfel")
#: An ice cream cone is called "Hörnchen" too.
_ICE_CREAM = re.compile(r"waffel|(?<!\w)(?:speise)?eis(?:creme|kugeln?|tüten?)?(?!\w)|(?<!\w)glace")
_PASTA_WORD = r"(?:nudeln?|teigwaren|pasta)"
_PASTA_IN_LINE = re.compile(rf"(?<!\w){_PASTA_WORD}(?!\w)")
_PASTA_IN_STEP = re.compile(
    rf"(?<!\w){_PASTA_WORD}\s*\(\s*hörnchen|(?<!\w)hörnchen(?:-?|\s*\(\s*){_PASTA_WORD}(?!\w)"
)
#: The crescents as company or place of another food ("zu den Hörnchen", "mit warmen Hörnchen").
_IN_PASSING = re.compile(
    r"(?<!\w)(?:zu|zum|mit|neben|auf|in|für|unter|über|aus|von|an)\s+"
    r"(?:(?:den|die|das|der|dem|je|jede\w*|eine?\w?)\s+)?(?:(?!\w*wasser)\w+e[nmrs]?\s+)?hörnchen(?!\w)"
)
#: "mit in Salzwasser gegartem Brokkoli": cooked is the food behind it.
_COOKED_OTHER = re.compile(
    r"(?:al dente|bissfest|wasser)\s+(?:\w+\s+)?ge(?:koch|gar)te[mnrs]?(?!\w)(?!\s+hörnchen)"
)
#: ``clauses_of`` drops these; here they may still say that the crescents boil.
_SIDE_CLAUSE = re.compile(r"(?<!\w)(?:während|sobald|solange|wenn|bis)\s[^,;]*")
_AL_DENTE = r"(?:al dente|bissfest)(?!\w)"
_HOT_WATER = r"(?:salzwasser|(?:gesalzen|kochend|siedend|sprudelnd)\w*\s+(?:salz)?wasser)(?!\w)"
_BY_PACKAGE = r"(?:packungsa\w+|(?:nach|laut|gemäss|gemäß)\s+packung(?!\w))"
#: What may stand between the crescents and the verb that cooks them.
_POT_WORD = (
    rf"(?:{_AL_DENTE}|{_BY_PACKAGE}|(?:(?:gesalzen|kochend|siedend|sprudelnd)\w*|(?:salz)?wasser|topf"
    r"|ins?|im|einem|einen|dem|den|der|die|das|mit|nach|laut|gemäss|gemäß|auf|grossen|großen"
    r"|reichlich|viel|genügend|leicht|gut|knapp|gerade|noch|ca|etwa|bis|zu|\d+|minuten?|min|lang"
    r"|geben|zugeben|dazugeben|hineingeben|hinzufügen|zufügen|beigeben|und|dann|danach|darin|nun"
    r"|inzwischen|währenddessen|werden|weich|separat)(?!\w))"
)
_POT_WORDS = rf"(?:[\s,.\u2013-]*{_POT_WORD})*?[\s,.\u2013-]*"
_COOKED = r"(?<!\w)(?:kochen|garen|köcheln|gekocht|gegart)(?!\w)"
_DRAINED = r"(?<!\w)(?:abgie(?:ss|ß)en|abschütten|abseihen|abtropfen)(?!\w)"
#: The crescents as what is cooked, not "Brokkoli für die Hörnchen" or "die Füllung der Hörnchen".
_THE_CRESCENTS = (
    r"(?:^|[,:;(]\s*|(?:^|[,:;(])(?:(?!(?<!\w)(?:für|zu[mr]?|als)(?!\w))[^,:;(])*?(?<!\w)"
    r"(?:und|dann|danach|nun|inzwischen|währenddessen|wasser|salzwasser)\s+)"
    r"(?:(?:die|alle)\s+)?hörnchen(?!\w)"
)
#: The ways to say it: "Hörnchen ... kochen", "koche die Hörnchen ...", "... gekochte Hörnchen"
#: and "in Salzwasser Hörnchen kochen".
#: The words of the pot are the group, ``_says_pasta`` looks for the sign in them.
_POTTED = [
    re.compile(rf"{_THE_CRESCENTS}(?P<pot>{_POT_WORDS}){_COOKED}"),
    re.compile(
        rf"(?<!\w)(?:koche?|kocht|gare|gart)\s+(?:die\s+)?hörnchen(?!\w)"
        rf"(?P<pot>(?:\s+{_POT_WORD})+)"
    ),
    re.compile(rf"(?<!\w)(?P<pot>{_POT_WORD}{_POT_WORDS})ge(?:koch|gar)ten?\s+hörnchen(?!\w)"),
    re.compile(rf"(?<!\w)(?P<pot>(?:{_POT_WORD}\s+)+)hörnchen\s+{_COOKED}"),
]
_DRAINED_FROM = re.compile(rf"{_THE_CRESCENTS}(?P<pot>{_POT_WORDS}){_DRAINED}")
_SAYS_AL_DENTE = re.compile(_AL_DENTE)
_IN_HOT_WATER = re.compile(rf"(?<!\w)(?:ins?|topf mit)\s+(?:\w+,?\s+)?{_HOT_WATER}")
_SAYS_PACKAGE = re.compile(_BY_PACKAGE)
_OVEN = re.compile(r"ofen|back|toast|grad|°|mikrowelle")
#: Too weak to say pasta, but enough to doubt a counted pastry.
_MAYBE_BOILED = re.compile(
    r"wasser|(?<!\w)(?:kochen|gekocht|garen|gegart|bissfest|al dente)(?!\w)"
    r"|abgegossen|abgie(?:ss|ß)en|abschütten|abtropfen"
)
_PASTRY_HANDLED = re.compile(r"aufschneid|aufgeschnitt|waag(?:e)?recht|aufback|aufgeback|toasten")
#: Said about the crescents, these mean dough or a frozen or stale pastry. Pretzel crescents are
#: boiled in lye before they are baked.
_PASTRY_MADE = re.compile(
    rf"{_OVEN.pattern}|blech|teig(?!waren)|dampf|fritt?euse|airfryer|grill|einweich|übergie|brüh"
    r"|auftau|aufgetaut|aufwärm|(?<!\w)tk(?!\w)|tiefkühl|tiefgekühlt|gefroren"
)
_LYE = re.compile(r"natron|lauge")
_PASTRY_IN_LINE = re.compile(
    r"gebäck|teig(?!waren)|croissant|gipfel|bäcker|(?<!\w)tk(?!\w)|tiefgekühlt"
)
#: Its full stop would end the sentence before the verb ("ca. 8 Minuten kochen").
_ABOUT = re.compile(r"(?<!\w)ca\.\s*", re.IGNORECASE)
#: A sentence that goes on with the crescents of the one before.
_CONTINUES = re.compile(
    r"(?:dann|danach|anschlie(?:ss|ß)end|nun|jetzt|zuletzt|sie|diese|alles)(?!\w)"
)
#: More pieces than this are rather counted pasta or potatoes.
_MOST_PIECES = 24


def settle(line: ParsedIngredient, title: str, instructions: Sequence[str]) -> str | None:
    """What a "Hörnchen" line is by its recipe; None for any other line and without a clear sign."""
    raw = line.raw.lower()
    if line.name != CRESCENT or _POTATO.search(raw) or _ICE_CREAM.search(raw):
        return None
    is_pastry = _PASTRY_IN_LINE.search(raw) is not None
    if _PASTA_IN_LINE.search(raw):
        return None if is_pastry else PASTA
    sentences = all_sentences([_ABOUT.sub("ca ", step) for step in instructions or () if step])
    named = [s for s in sentences if _NAMED.search(s)]
    if any(_ICE_CREAM.search(s) for s in named):
        return None
    may_be_potatoes = _POTATO.search(" ".join([title.lower(), *sentences])) is not None
    counted = (
        line.unit in (None, "stück") and line.amount is not None and line.amount <= _MOST_PIECES
    )
    clauses = [c for s in named for c in _handling(clauses_of(s, [_NAMED]))]
    beside = [c for s in named for c in _handling(_SIDE_CLAUSE.findall(s))]
    handled = any(_PASTRY_HANDLED.search(c) for c in clauses)
    if any(_PASTA_IN_STEP.search(s) or _says_pasta(s, may_be_potatoes) for s in sentences):
        baked = any(_PASTRY_MADE.search(s) for s in _about_crescents(sentences))
        lye = any(_LYE.search(s) for s in sentences)
        return None if is_pastry or counted or handled or baked or lye else PASTA
    if may_be_potatoes or any(_maybe_boiled(c) for c in [*clauses, *beside]):
        return None
    return PASTRY if counted or handled else None


def _handling(clauses: Sequence[str]) -> list[str]:
    """The clauses that do something to the crescents, without what was cooked beside them."""
    own = [_COOKED_OTHER.sub(" ", c) for c in clauses]
    return [c for c in own if _NAMED.search(_IN_PASSING.sub(" ", c))]


def _about_crescents(sentences: Sequence[str]) -> list[str]:
    about: list[str] = []
    goes_on = False
    for sentence in sentences:
        goes_on = _NAMED.search(sentence) is not None or (
            goes_on and _CONTINUES.match(sentence) is not None
        )
        if goes_on:
            about.append(sentence)
    return about


def _maybe_boiled(clause: str) -> bool:
    by_package = _SAYS_PACKAGE.search(clause) and not _OVEN.search(clause)
    return bool(_MAYBE_BOILED.search(clause) or by_package)


def _says_pasta(sentence: str, may_be_potatoes: bool) -> bool:
    pots = [m["pot"] for pattern in _POTTED for m in pattern.finditer(sentence)]
    if any(_SAYS_AL_DENTE.search(pot) for pot in pots):
        return True
    if may_be_potatoes:
        return False
    drained = [m["pot"] for m in _DRAINED_FROM.finditer(sentence)]
    return any(_SAYS_PACKAGE.search(pot) for pot in pots) or any(
        _IN_HOT_WATER.search(pot) for pot in [*pots, *drained]
    )
