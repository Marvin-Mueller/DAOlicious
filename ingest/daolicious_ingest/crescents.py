"""crescents.py -- Tell pasta from pastry where a line only says "Hörnchen".

The word means both, and only the recipe tells which: pasta is cooked al dente, a pastry is
counted, warmed up or cut open. The settled name decides which gluten-free swap fits
(``Crescents.cs``). A potato variety carries the name too, so a recipe that speaks of potatoes
needs the word "al dente" or "Nudeln". Without a sign, or with two that disagree, nothing is
settled and the line gets no swap.

Read as pasta, a line loses the milk and nuts a pastry may hold. So a sign counts only in the
clause that is about the crescents: "Brokkoli in Salzwasser garen und zu den Hörnchen servieren"
boils the broccoli.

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
#: "Hörnchen aufwärmen und den Brokkoli ...": a verb ``clauses_of`` does not know may end the
#: clause. After a verb of the pot the crescents go on.
_NEXT_FOOD = re.compile(
    r"(?<=hörnchen)(?!\w).*?(?<!\w)(?!\w*(?:geben|bringen|kochen|garen|salzen|lassen)\s)"
    r"\w+(?:en|eln|ern)\s+und\s.*"
)
_AL_DENTE = re.compile(r"al dente|bissfest")
_BOILED = re.compile(
    r"salzwasser|(?:gesalzen|kochend|siedend)\w* wasser|abgie(?:ss|ß)en|abschütten"
)
_PACKAGE = re.compile(r"packungsa\w+")
_OVEN = re.compile(r"ofen|back|toast|grad|°|mikrowelle")
#: Too weak to say pasta, but enough to doubt a counted pastry.
_MAYBE_BOILED = re.compile(
    r"wasser|(?<!\w)(?:kochen|gekocht|garen|gegart)(?!\w)|abgegossen|abtropfen"
)
_PASTRY_HANDLED = re.compile(r"aufschneid|aufgeschnitt|waag(?:e)?recht|aufback|aufgeback|toasten")
#: Pretzel crescents are boiled in lye before they are baked.
_PASTRY_MADE = re.compile(r"natron|lauge|blech")
#: More pieces than this are rather counted pasta or potatoes.
_MOST_PIECES = 24


def settle(line: ParsedIngredient, title: str, instructions: Sequence[str]) -> str | None:
    """What a "Hörnchen" line is by its recipe; None for any other line and without a clear sign."""
    raw = line.raw.lower()
    if line.name != CRESCENT or _POTATO.search(raw) or _ICE_CREAM.search(raw):
        return None
    if _PASTA_IN_LINE.search(raw):
        return PASTA
    sentences = all_sentences(instructions)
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
    if any(_PASTA_IN_STEP.search(s) for s in sentences) or any(
        _says_pasta(c, may_be_potatoes) for c in clauses
    ):
        contradicted = counted or handled or any(_PASTRY_MADE.search(c) for c in clauses)
        return None if contradicted else PASTA
    if may_be_potatoes or any(_MAYBE_BOILED.search(c) for c in [*clauses, *beside]):
        return None
    return PASTRY if counted or handled else None


def _handling(clauses: Sequence[str]) -> list[str]:
    """The clauses that do something to the crescents, without what was cooked beside them."""
    own = [_COOKED_OTHER.sub(" ", c) for c in clauses]
    return [c for c in own if _NAMED.search(_IN_PASSING.sub(" ", c))]


def _says_pasta(clause: str, may_be_potatoes: bool) -> bool:
    clause = _NEXT_FOOD.sub("", clause)
    if _AL_DENTE.search(clause):
        return True
    by_package = _PACKAGE.search(clause) and not _OVEN.search(clause)
    return not may_be_potatoes and bool(_BOILED.search(clause) or by_package)
