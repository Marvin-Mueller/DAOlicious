"""Joining words read as "und": "Fett + Paniermehl", "Tomaten sowie Gurken", "Salz u. Pfeffer".

The knowledge base rates every food of an "und" line. Joined any other way the line was one
unknown name, rated by its last word alone, so the tomatoes of "Tomaten + Kartoffeln" were lost.
"""

from __future__ import annotations

import re

_BEHIND_A_FOOD = r"(?:(?<=[^\W_])|(?<=[-).%]))"
# "u. a." and "u. U." are abbreviations of their own. Without spaces only a plus between two
# words joins foods, not the one of a name like "B12+D3".
_JOINER = (
    r"(?:\s+(?:\+|plus|sowie|u)\s+|(?<!\bu\.)\s+u\.(?!\s*[a-zäöü]\.)\s*"
    r"|(?<=[^\W\d_]{3})\+(?=[^\W\d_]{3}))"
)
_JOINER_RE = re.compile(_BEHIND_A_FOOD + _JOINER, re.IGNORECASE)

_AMOUNT = (
    r"(?:(?:ca\.?|etwa|circa)\s*)?[\d.,/½¼¾⅓⅔⅛-]*[\d½¼¾⅓⅔⅛]"
    r"(?:\s*(?:kg|g|ml|dl|cl|l|el|tl|esslöffel|teelöffel|prisen?|stück|stk\.?|msp\.?)(?![\w-]))?"
)
# "Butter + 1 TL für die Form", "Mehl plus etwas mehr": more of the same food, no second one.
_MORE_OF_IT_RE = re.compile(
    rf"{_BEHIND_A_FOOD}(?:{_JOINER}|\s+(?:und|&)\s+)"
    rf"(?:{_AMOUNT}|(?:etwas|noch|ein\s+wenig|ein\s+bisschen)(?:\s+(?:mehr|extra))?|mehr|extra)"
    r"(?=\s*$|\s+(?:für|zum|zur)\s)",
    re.IGNORECASE,
)


def joined_with_und(text: str) -> str:
    """Write every joining word between two foods of *text* as "und".

    More of the first food ("Butter + 1 TL") goes.
    """
    return _JOINER_RE.sub(" und ", _MORE_OF_IT_RE.sub("", text))
