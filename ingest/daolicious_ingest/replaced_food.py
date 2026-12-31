"""The food a line replaces: "Salami statt Poulet" is salami, and no chicken goes in.

A name that kept both foods was rated by its last word, the one that is not in the dish.
"""

from __future__ import annotations

import re

from daolicious_ingest.amount_and_unit import take_amount

# Up to the end of the line, a comma or a bracket. Behind "und", "oder" or "mit" the line may go on
# with a food that is in ("Tofu statt Poulet und Butter"), so such a line stays as written.
_INSTEAD_RE = re.compile(
    r"(?<=[^\s,;:(])\s+(?:(?:an)?statt|anstelle(?:\s+vo[nm])?)\s+(?P<replaced>[^,;:()/+&]+?)\s*(?=$|[,;(])",
    re.IGNORECASE,
)
_ONE_FOOD_RE = re.compile(
    r"(?:(?:der|des|dem|den|die|das|eine[mnrs]?|vo[nm])\s+)?(?:(?-i:[a-zäöüß])[\w-]*e[mnrs]?\s+){0,2}[^\W\d][\w-]*",
    re.IGNORECASE,
)


def without_replaced_food(text: str) -> str:
    """*text* without "statt <food>", when that names one food and nothing follows it."""

    def dropped(match: re.Match[str]) -> str:
        replaced = take_amount(match["replaced"])[2]
        return "" if _ONE_FOOD_RE.fullmatch(replaced) else match.group(0)

    return _INSTEAD_RE.sub(dropped, text)
