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

# Form, cut and container words end many compound names ("speckwürfel", "brotscheiben",
# "zitronenschale", "backpulver") but in the steps they describe how any ingredient is cut
# ("Zwiebel in Würfel schneiden", "Kartoffeln schälen"). They never stand for one line.
FORM_WORDS = frozenset(
    {
        "blätter",
        "blättchen",
        "flocken",
        "hälften",
        "körner",
        "kugeln",
        "pulver",
        "raspel",
        "raspeln",
        "ringe",
        "schale",
        "scheibe",
        "scheiben",
        "schnitze",
        "spalten",
        "sprossen",
        "stange",
        "stangen",
        "stängel",
        "streifen",
        "stücke",
        "stückchen",
        "würfel",
        "würfeli",
        "zweige",
    }
)

# Trailing qualifiers in a canonical name ("gemüse allgemein", "petersilie gehackt") are no
# head word; the word before them is.
QUALIFIERS = frozenset(
    {
        "allgemein",
        "fein",
        "frisch",
        "frische",
        "gefroren",
        "gehackt",
        "gekocht",
        "gemahlen",
        "gerieben",
        "geschält",
        "getrocknet",
        "grob",
        "roh",
        "tiefgekühlt",
    }
)

# A German inflection ending after a head word: "Crevetten", "Äpfeln", "Bouillons".
_INFLECTION = r"(?:e|n|en|s|es|er|ern)?(?!\w)"

# Common German words that a short name plus an inflection ending spells by accident: the
# article "ein" and "Eis" for ``ei``, "Reise" for ``reis``, "Rahmen" for ``rahm``, "Rinde"
# for ``rind``, "lange" for ``lang``, "wilder" for ``wild``. ``whole_words`` never counts them.
OTHER_WORDS = frozenset(
    {
        "ein",
        "eis",
        "lange",
        "langen",
        "langer",
        "langes",
        "rahmen",
        "reise",
        "reisen",
        "rinde",
        "rinden",
        "wilde",
        "wilden",
        "wilder",
        "wildes",
    }
)
_NOT_OTHER_WORD = r"(?!(?:" + "|".join(sorted(OTHER_WORDS)) + r")(?!\w))"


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
    last = head_word(name)
    words = {name, last, *_bare_colour(name)}
    if compound_parts:
        words |= {last[i:] for i in range(1, len(last) - MIN_PART_LENGTH + 1)}
        words = {w for w in words if w == name or w not in FORM_WORDS}
    words |= {umlaut_last(w) for w in words}
    return sorted(words)


def head_word(canonical_name: str) -> str:
    """The last word of the name that is no qualifier: "gemüse" for ``gemüse allgemein``."""
    words = (canonical_name or "").strip().lower().split()
    if not words:
        return ""
    for w in reversed(words):
        if w not in QUALIFIERS:
            return w
    return words[-1]


def head_parts(canonical_name: str, others: Iterable[str]) -> list[str]:
    """The extra words of ``mention_words`` that do not also name another line.

    The full name itself is left out (callers already match it). A part is dropped when the
    last word of another line of the same recipe starts or ends with it: "zwiebel" never
    stands for ``frühlingszwiebel`` next to a ``zwiebel`` line, "butter" never for
    ``erdnussbutter`` next to ``butter``, "bouillon" for neither of two bouillons.
    """
    name = (canonical_name or "").strip().lower()
    other_heads = {head_word(o) for o in others if o and o.strip() and o.strip().lower() != name}
    other_heads |= {umlaut_last(h) for h in other_heads}
    return [
        w
        for w in mention_words(name, compound_parts=True)
        if w != name and len(w) >= MIN_PART_LENGTH and not _names_other(w, other_heads)
    ]


def starts_a_word(words: Iterable[str]) -> list[re.Pattern[str]]:
    """Patterns that find any of ``words`` at the start of a word ("Bouillon", "Lachsbrötchen")."""
    return [re.compile(r"(?<!\w)" + re.escape(w)) for w in words]


def whole_words(words: Iterable[str]) -> list[re.Pattern[str]]:
    """Patterns that find any of ``words`` as a whole word, with a usual inflection ending.

    For the steps: "die Bouillon", "die Crevetten", but not "Lachsscheiben" for "lachs",
    and never one of ``OTHER_WORDS`` ("ein" is no egg, "Reisen" no rice).
    """
    return [re.compile(r"(?<!\w)" + _NOT_OTHER_WORD + re.escape(w) + _INFLECTION) for w in words]


def names_line(canonical_name: str) -> list[re.Pattern[str]]:
    """Patterns that find the full canonical name in a step on word boundaries.

    A plain substring test lets "ei" count in "beiseite", "zwei" and "Teig", and "reis" in
    "Preis", so a small egg line looked load-bearing. The name must start a word; a short
    name (under ``MIN_PART_LENGTH`` letters, such as "ei", "öl", "rahm") must also end it,
    with a usual inflection ending ("Eier", "Rahms"), since "ein", "eine" and "Ölbad" start
    with it. A longer name may start a compound ("Tomatensauce" for ``tomate``) as before.
    """
    name = (canonical_name or "").strip().lower()
    if not name:
        return []
    words = sorted({name, umlaut_last(name), *_bare_colour(name)})
    if len(name) < MIN_PART_LENGTH:
        return whole_words(words)
    return starts_a_word(words)


def _bare_colour(name: str) -> list[str]:
    """ "helles" for ``helles bier``: the steps say "Helles angiessen", as the line did."""
    return [name.removesuffix(" bier")] if name in {"helles bier", "dunkles bier"} else []


def umlaut_last(word: str) -> str:
    """The word with its last a, o or u as umlaut: "apfel" -> "äpfel", "topf" -> "töpf"."""
    for i in range(len(word) - 1, -1, -1):
        if word[i] in "aou":
            return word[:i] + word[i].translate(_UMLAUT) + word[i + 1 :]
    return word


def _names_other(word: str, other_heads: set[str]) -> bool:
    return any(h.endswith(word) or h.startswith(word) for h in other_heads)
