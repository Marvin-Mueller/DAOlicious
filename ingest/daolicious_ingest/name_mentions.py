"""name_mentions.py -- Which words of a recipe text can stand for an ingredient line.

A recipe rarely repeats the full canonical name in its title and steps. It says "die
Bouillon" for ``gemüsebouillon``, "Crevettensuppe" for ``riesencrevetten``, "Lachsbrötchen"
for ``geräucherter lachs`` and "Plätzli" for ``schweinsplätzli``. Both the heat state
(``heat_state``) and the structural role (``structural_role``) need to find such mentions,
so the words live here once.

Pure functions, no I/O. Deterministic: same input -> same output.
"""

from __future__ import annotations

import re
from collections.abc import Iterable

_UMLAUT = str.maketrans({"a": "ä", "o": "ö", "u": "ü"})

# A compound part shorter than this is not used on its own: "ei", "öl", "saft", "wein"
# and "mehl" end too many unrelated words and are too generic to stand for one line.
MIN_PART_LENGTH = 5


def mention_words(canonical_name: str, *, compound_parts: bool = False) -> list[str]:
    """The words that name the line: the name, its last word and their umlaut plural.

    With ``compound_parts`` the trailing parts of the last word count too ("bouillon" for
    ``gemüsebouillon``, "plätzli" for ``schweinsplätzli``), down to ``MIN_PART_LENGTH``
    letters. Callers match them only at the start of a word, so a part that is no real word
    ("ouillon") never matches. Sorted, lowercase, without duplicates.
    """
    name = (canonical_name or "").strip().lower()
    if not name:
        return []
    last = name.split()[-1]
    words = {name, last}
    if compound_parts:
        words |= {last[i:] for i in range(1, len(last) - MIN_PART_LENGTH + 1)}
    words |= {umlaut_last(w) for w in words}
    return sorted(words)


def head_parts(canonical_name: str, others: Iterable[str]) -> list[str]:
    """The extra words of ``mention_words`` that do not also name another line.

    The full name itself is left out (callers already match it). A part is dropped when the
    last word of another line of the same recipe starts or ends with it: "zwiebel" never
    stands for ``frühlingszwiebel`` next to a ``zwiebel`` line, "butter" never for
    ``erdnussbutter`` next to ``butter``, "bouillon" for neither of two bouillons.
    """
    name = (canonical_name or "").strip().lower()
    other_heads = {
        o.strip().lower().split()[-1] for o in others if o and o.strip().lower() != name
    }
    return [
        w
        for w in mention_words(name, compound_parts=True)
        if w != name and len(w) >= MIN_PART_LENGTH and not _names_other(w, other_heads)
    ]


def starts_a_word(words: Iterable[str]) -> list[re.Pattern[str]]:
    """Patterns that find any of ``words`` at the start of a word ("Bouillon", "Lachsbrötchen")."""
    return [re.compile(r"(?<!\w)" + re.escape(w)) for w in words]


def umlaut_last(word: str) -> str:
    """The word with its last a, o or u as umlaut: "apfel" -> "äpfel", "topf" -> "töpf"."""
    for i in range(len(word) - 1, -1, -1):
        if word[i] in "aou":
            return word[:i] + word[i].translate(_UMLAUT) + word[i + 1 :]
    return word


def _names_other(word: str, other_heads: set[str]) -> bool:
    return any(h.endswith(word) or h.startswith(word) for h in other_heads)
