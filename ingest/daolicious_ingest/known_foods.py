"""Whether the knowledge base has a food of this name: "Kimchi", "Prosciutto", "Mandelmus".

The parser only asks whether a word names a food at all, so that "Reis, Kimchi" keeps both; what
the food holds stays with the C# side. The names are read from the public data files of
DAOlicious.Knowledge, which the Docker image carries for this, so a food added there is known here
without a second list. The histamine list is private (ADR 0016) and not asked.
"""

from __future__ import annotations

import json
import re
from collections.abc import Iterable
from functools import cache
from pathlib import Path
from typing import Any

from daolicious_ingest.departments import PLURAL_ENDINGS, WHOLE_WORD_MAX, normalize

#: Next to the scorer's own copies, which are embedded in its assembly.
DATA_DIR = Path(__file__).resolve().parents[2] / "src/DAOlicious.Knowledge/data"
#: A string is kept, so "https://…" inside one is no comment.
_STRING = r'("(?:\\.|[^"\\])*")'
_COMMENT_RE = re.compile(_STRING + r"|//[^\n]*")
_LAST_COMMA_RE = re.compile(_STRING + r"|,(?=\s*[\]}])")
#: How a key sits in a word (header of traits.json, "match"), as a pattern.
_PLACES = {"part": "{}", "prefix": r"\b{}", "suffix": r"{}\b", "name": "^{}$"}
_WHOLE_WORD = r"\b{}\b"
#: Alone these words mean something else ("Köhler" is a fish only in front of a cut).
_ONLY_BEFORE_A_CUT = "beforeCut"
#: Behind another food these say how it is packed or what is done with it: "Tomaten, Konserve",
#: "Speck, Knochen entfernt", "Kartoffeln, Kochwasser aufheben". "Stücke" would hold an "Ecke".
_HANDLING_RE = re.compile(
    r"\b(?:(?:koch)?wasser|fett|knochen|konserven?|teig|boden|ecken?|rahmstufe)\b|stuecken?\b"
    # The shop: "Käse, Käserei". No ending for all of them, "Metzgereiwurst" is a food.
    r"|\b\w*(?:kaeserei|baeckerei|fleischerei|metzgerei|molkerei)(?:en)?\b"
)
#: "Butter, baumnussgross", "Joghurt, rahmig", "Schokolade, Kakaoanteil", "Lachs, Fischtheke": how a
#: food is or where it is from, whatever food is in the word. Told by the ending, because a food
#: caught by mistake is only not known here ("Honig" has a department).
_DESCRIBES_RE = re.compile(
    r"\b\w+(?:gross|groesse|anteil|gehalt|theke|abteilung|markt|haendler|sorte|dick|arm|reich|frei|los|farben|foermig|ig"
    r"|iert|buttert|mehlt|suess|gelb|gruen|(?<!b)rot)(?:e[mnrs]?|n)?\b"
)
_CARRIES = ("contains", "may", "lactose")


def is_known_food(name: str, *, besides: frozenset[str] = frozenset()) -> bool:
    """Whether a word of *name* is a food the public knowledge data names.

    *besides* are names that do not count where the caller knows they mean something else.
    """
    words = _DESCRIBES_RE.sub("", _HANDLING_RE.sub("", normalize(name)))
    listed, phrases, carrying, neutral = _names()
    if any(_is_listed(word, listed) for word in words.split()) or phrases.search(words):
        return True
    # "mehligkochend" holds no flour: an entry without traits hides the shorter one inside it.
    found = carrying.finditer(neutral.sub("_", words))
    return any(match[0] not in besides for match in found)


def _is_listed(word: str, listed: frozenset[str]) -> bool:
    """As the head of a compound too, like ``departments.word_matches``: "Hartweizengriess"."""
    singulars = [word.removesuffix(ending) for ending in PLURAL_ENDINGS]
    return any(
        singular[start:] in listed
        for singular in singulars
        for start in range(max(1, len(singular) - WHOLE_WORD_MAX))
    )


@cache
def _names() -> tuple[frozenset[str], re.Pattern[str], re.Pattern[str], re.Pattern[str]]:
    """Listed foods of one word and of several, words that carry a trait, words that hide them."""
    listed = {normalize(row["canonicalName"]) for row in read_data("lactose.json")}
    listed |= {normalize(row["fromCanonical"]) for row in read_data("substitutions.json")}
    groups = read_data("allergen-free.json")["groups"]
    listed |= {normalize(food) for group in groups for food in group["foods"]}
    carrying: set[str] = set()
    neutral: set[str] = set()
    for entry in read_data("traits.json")["entries"]:
        match = entry["match"]
        if match == _ONLY_BEFORE_A_CUT or entry.get("coating"):
            continue
        carries = any(field in entry for field in _CARRIES)
        place = _PLACES.get(match, _WHOLE_WORD)
        if carries and place == _WHOLE_WORD:
            place = rf"\b{{}}(?:{'|'.join(PLURAL_ENDINGS)})\b"
        (carrying if carries else neutral).add(place.format(re.escape(normalize(entry["key"]))))
    phrases = {_WHOLE_WORD.format(re.escape(food)) for food in listed if " " in food}
    return frozenset(listed), _any_of(phrases), _any_of(carrying), _any_of(neutral)


def _any_of(patterns: Iterable[str]) -> re.Pattern[str]:
    # The longest first: "eierschwaemm" before "eierschwamm" hides more.
    return re.compile("|".join(sorted(patterns, key=lambda p: (-len(p), p))))


def read_data(name: str) -> Any:  # noqa: ANN401 -- a list or an object, by file
    text = (DATA_DIR / name).read_text(encoding="utf-8")
    for left_out in (_COMMENT_RE, _LAST_COMMA_RE):
        text = left_out.sub(lambda m: m[1] or "", text)
    return json.loads(text)
