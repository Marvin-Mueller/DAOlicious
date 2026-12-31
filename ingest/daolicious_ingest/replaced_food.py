"""The food a line replaces: "Salami statt Poulet" is salami, and no chicken goes in.

A name that kept both foods was rated by its last word, the one that is not in the dish.
"""

from __future__ import annotations

import re

from daolicious_ingest.amount_and_unit import take_amount
from daolicious_ingest.departments import OTHER, department_of
from daolicious_ingest.known_foods import is_known_food

# Up to the end of the line, a comma or a bracket. Behind "und", "oder" or "mit" the line may go on
# with a food that is in ("Tofu statt Poulet und Butter"), so such a line stays as written.
_INSTEAD_RE = re.compile(
    r"(?<=[^\s,;:(])\s+(?:(?:an)?statt|anstelle(?:\s+vo[nm])?)\s+(?P<replaced>[^,;:()/+&]+?)\s*(?=$|[,;(])",
    re.IGNORECASE,
)
# "Tofu statt sahne oder Butter": a word that joins is no adjective, even in small letters.
_ONE_FOOD_RE = re.compile(
    r"(?!.*\b(?:und|oder|sowie|mit|ohne|plus|samt|dazu)\b)"
    r"(?:(?:der|des|dem|den|die|das|eine[mnrs]?|vo[nm])\s+)?(?:(?-i:[a-zäöüß])[\w-]*e[mnrs]?\s+){0,2}[^\W\d][\w-]*",
    re.IGNORECASE,
)
# "Vollmilch statt Zartbitterschokolade" is chocolate, not milk.
_KIND_OF_CHOCOLATE_RE = re.compile(r"(?:vollmilch|zartbitter|edelbitter|halbbitter)", re.IGNORECASE)
_CHOCOLATE_RE = re.compile(r"(?:schokolade|kuvert(?:ü|ue)re)\b", re.IGNORECASE)
_PIECE_START_RE = re.compile(r"[,;:(/+&]|\b(?:und|oder|sowie|mit|plus)\s", re.IGNORECASE)


def without_replaced_food(text: str) -> str:
    """*text* without "statt <food>", when that names one food and nothing follows it."""

    def dropped(match: re.Match[str]) -> str:
        replaced = take_amount(match["replaced"])[2]
        whole = _ends_with_a_food(match.string[: match.start()], replaced)
        return "" if whole and _ONE_FOOD_RE.fullmatch(replaced) else match.group(0)

    return _INSTEAD_RE.sub(dropped, text)


def _ends_with_a_food(front: str, replaced: str) -> bool:
    """Not "griechischer statt normaler Joghurt", "Hafer- statt Kuhmilch" or "2 statt 3 Eier".

    Nor "Vollmilch statt Zartbitterschokolade". There the word behind "statt"
    belongs to both sides, and without it the line has no food left.
    """
    words = take_amount(_PIECE_START_RE.split(front)[-1].strip())[2].split()
    if not words or words[-1].endswith("-"):
        return False
    if _KIND_OF_CHOCOLATE_RE.fullmatch(words[-1]) and _CHOCOLATE_RE.search(replaced):
        return False
    name = " ".join(words)
    return department_of(name) != OTHER or is_known_food(name)
