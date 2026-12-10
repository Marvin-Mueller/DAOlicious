"""The shopping list's unit words (C#) stay in sync with the ingest's unit patterns.

`ShoppingList.UnitWords` in the runtime drops the written unit word from a recipe line
("3 Tranchen Speck" -> "Speck"). It must know every word `_UNIT_PATTERNS` recognises,
and nothing the ingest never reads as a unit; otherwise a new pattern in the ingest
leaves the unit word in the shopping list name (idea from #329).
"""

import re
import re._constants as C
import re._parser as P
from pathlib import Path

from daolicious_ingest.parse_ingredients import _UNIT_PATTERNS, _UNIT_RE

SHOPPING_LIST = Path(__file__).resolve().parents[2] / "src" / "DAOlicious.Runtime" / "ShoppingList.cs"


def _csharp_unit_words() -> set[str]:
    source = SHOPPING_LIST.read_text(encoding="utf-8")
    block = re.search(r"HashSet<string> UnitWords = new\(\s*\[(.*?)\]", source, re.S)
    assert block, "UnitWords not found in ShoppingList.cs"
    words = re.findall(r'"([^"]+)"', block.group(1))
    assert len(words) > 20, words
    return set(words)


def _expand(items) -> set[str]:
    """Every string a finite regex (literals, classes, alternation, optional parts) matches."""
    results = {""}
    for op, arg in items:
        if op is C.LITERAL:
            options = {chr(arg)}
        elif op is C.IN:
            options = set()
            for kind, value in arg:
                if kind is C.LITERAL:
                    options.add(chr(value))
                elif kind is C.RANGE:
                    options.update(chr(c) for c in range(value[0], value[1] + 1))
                else:
                    raise AssertionError(f"unsupported class item {kind}")
        elif op is C.BRANCH:
            options = set().union(*(_expand(branch) for branch in arg[1]))
        elif op is C.SUBPATTERN:
            options = _expand(arg[-1])
        elif op is C.MAX_REPEAT and arg[1] <= 1:
            inner = _expand(arg[2])
            options = (inner if arg[0] == 1 else inner | {""})
        else:
            raise AssertionError(f"unit pattern is not finite: {op}")
        results = {r + o for r in results for o in options}
    return results


def _ingest_unit_words() -> set[str]:
    words = set()
    for pattern, _ in _UNIT_PATTERNS:
        words |= _expand(P.parse(pattern))
    # The C# side compares tokens without a trailing dot ("Pck." -> "Pck").
    return {w.rstrip(".") for w in words}


def test_every_ingest_unit_word_is_known_to_the_shopping_list():
    known = {w.casefold() for w in _csharp_unit_words()}
    missing = sorted(w for w in _ingest_unit_words() if w.casefold() not in known)
    assert not missing, f"add to ShoppingList.UnitWords: {missing}"


def test_every_shopping_list_unit_word_is_an_ingest_unit():
    stray = sorted(w for w in _csharp_unit_words() if not _UNIT_RE.fullmatch(w) and not _UNIT_RE.fullmatch(w + "."))
    assert not stray, f"not in _UNIT_PATTERNS, drop from ShoppingList.UnitWords or add a pattern: {stray}"


def test_expansion_reads_the_patterns():
    words = _ingest_unit_words()
    assert {"EL", "Esslöffel", "Essloffel", "Pck", "Päckli", "Paeckli", "Tranchen", "Zweiglein"} <= words
