"""How the cook prepares a food, written behind it without a comma: "Eglifilets entgrätet".

The comma rule drops such a state ("Zwiebeln, fein gehackt"). Without the comma it stayed in
the name, and the knowledge base no longer found the food's histamine entry ("salami am stück",
"tomaten halbiert"). Only states that leave the food what it is are listed. Not listed, because
they name another food: "getrocknet", "geräuchert", "gekocht", "eingelegt", "geröstet", "roh".
"""

from __future__ import annotations

import re

_HOW = (
    r"(?:(?:sehr|ganz|fein|grob|klein|frisch|l(?:ä|ae)ngs|quer|gut|leicht|d(?:ü|ue)nn|dick)\s+)*"
)
_STATE = (
    r"(?:entgr(?:ä|ae)tet|entkernt|entsteint|ger(?:ü|ue)stet|geputzt|gewaschen|gesch(?:ä|ae)lt"
    r"|halbiert|geviertelt|gew(?:ü|ue)rfelt|aufgeschnitten|geschnitten|gehobelt|geraspelt"
    r"|gerieben|zerdr(?:ü|ue)ckt|abgetropft|abgezupft|verquirlt|zimmerwarm|k(?:ü|ue)chenfertig"
    r"|in\s+(?:[\w-]+\s+){1,2}geschnitten|(?:am|im|an\s+einem)\s+st(?:ü|ue)ck)"
)
_TRAILING_STATE_RE = re.compile(rf"\s+{_HOW}{_STATE}(?:\s+und\s+{_HOW}{_STATE})*$", re.IGNORECASE)

# States that change some foods: minced meat has a histamine entry of its own, freshly pressed
# juice and cold-pressed oil too, and a soft cheese is another cheese.
_NOT_MINCED_RE = re.compile(
    rf"(?<!fleisch)(?<!rind)(?<!kalb)(?<!lamm)(?<!schwein)(?<!poulet)(?<!huhn)(?<!fisch)"
    rf"(?<!lachs)(?<!filet)(?<!filets)\s+{_HOW}(?:gehackt|gemahlen)$",
    re.IGNORECASE,
)
_ONE_FOOD_RE = re.compile(
    rf"(?:(?<=knoblauch)|(?<=zehe)|(?<=zehen))\s+{_HOW}gepresst$"
    r"|(?<=butter)\s+(?:weich|kalt|fl(?:ü|ue)ssig)$",
    re.IGNORECASE,
)
_ONLY_HOW_RE = re.compile(rf"{_HOW}", re.IGNORECASE)


def drop_trailing_state(text: str) -> str:
    """*text* without the preparation written behind the food; a bare state stays as it is."""
    while True:
        shorter = text
        for pattern in (_TRAILING_STATE_RE, _NOT_MINCED_RE, _ONE_FOOD_RE):
            shorter = pattern.sub("", shorter)
        if shorter == text or _ONLY_HOW_RE.fullmatch(f"{shorter} "):
            return text
        text = shorter
