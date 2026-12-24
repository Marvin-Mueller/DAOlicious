"""crescents.py -- Tell pasta from pastry where a line only says "Hörnchen".

The word means both, and only the recipe tells which: pasta is cooked al dente, a pastry is
counted, warmed up or cut open. The settled name decides which gluten-free swap fits
(``Crescents.cs``). A potato variety carries the name too, so a recipe that speaks of potatoes
needs the word "al dente" or "Nudeln". Without a sign the name stays as it is, and the line
gets no swap.

Pure function, no I/O.
"""

from __future__ import annotations

import re
from collections.abc import Sequence

from daolicious_ingest.step_sentences import all_sentences

CRESCENT = "hörnchen"
PASTA = "hörnchennudeln"
PASTRY = "frühstückshörnchen"

_NAMED = re.compile(r"(?<![\w-])hörnchen(?![\w-])")
_POTATO = re.compile(r"kartoffel|bamberger|erdäpfel")
_PASTA_COOKED = re.compile(r"al dente|bissfest|nudelwasser|\bnudeln?\b|\bteigwaren\b|\bpasta\b")
_BOILED = re.compile(r"salzwasser|gesalzene\w* wasser|packungsa\w+")
_PASTRY_HANDLED = re.compile(r"aufschneid|aufgeschnitt|waag(?:e)?recht|aufback|aufgeback|toasten")
#: More pieces than this are rather counted pasta or potatoes.
_MOST_PIECES = 24


def settle(  # noqa: PLR0913 -- the parts of one line and of its recipe
    name: str,
    raw: str,
    amount: float | None,
    unit: str | None,
    title: str,
    instructions: Sequence[str],
) -> str:
    """The name of a "Hörnchen" line as the recipe settles it, any other name as it is."""
    if name != CRESCENT or _POTATO.search(raw.lower()):
        return name
    sentences = [s for s in all_sentences(instructions) if _NAMED.search(s)]
    everything = " ".join([title.lower(), *all_sentences(instructions)])
    may_be_potatoes = _POTATO.search(everything) is not None
    pasta = any(
        _PASTA_COOKED.search(s) or (_BOILED.search(s) and not may_be_potatoes) for s in sentences
    )
    pastry = any(_PASTRY_HANDLED.search(s) for s in sentences) or (
        unit in (None, "stück") and amount is not None and amount <= _MOST_PIECES
    )
    if pasta:
        # Cooked and cut open: the signs disagree, so nothing is settled.
        return CRESCENT if any(_PASTRY_HANDLED.search(s) for s in sentences) else PASTA
    return PASTRY if pastry and not may_be_potatoes else CRESCENT
