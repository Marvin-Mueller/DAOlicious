"""borrowed_names.py -- Names that borrow the word of another food, for the shelf and the icon.

The twin of ``BorrowedNames.cs`` and ``Patties.cs``: the rating and the shopping list have to read
the same food. Every ``name`` here is normalized (``departments.normalize``), so hyphens are spaces.
"""

from __future__ import annotations

import re

_PATTY_RE = re.compile(
    r"(hack|fleisch|rinder|gefluegel|haehnchen|puten|fisch|lachs|forellen|krabben|garnelen"
    r"|gemuese|zucchini|brokkoli|broccoli|spinat|mangold|lauch|kohl|kohlrabi|sellerie|auberginen"
    r"|pilz|champignon|(?<!schoko)(?<!schoko )(?<!schokolade)(?<!schokolade )(?<!schokoladen)"
    r"(?<!schokoladen )(?<!kakao)(?<!kakao )linsen|erbsen|tofu|gruenkern) ?plaetzchen\b"
)
_CARROT = r"\b(karotten?|moehren?|mohren?|rueebli)"
_CARROT_SALMON_RE = re.compile(
    rf"{_CARROT} ?(?:gravlax|gravad ?lax|graved lachs)$|{_CARROT}(?:raeucher)?lachs$"
)
_JOINED_RE = re.compile(r"(erdnuss) (butter)\b|(kakao) (butter)$|(bier) (hefe)$")
_CABBAGE_RE = re.compile(r"\bochsenherz kohl\b")


def fold_borrowed_name(name: str) -> str:
    """ "Fisch-Plätzchen" is a fried patty, "Karottenlachs" the carrot, "Erdnuss-Butter" one word."""
    name = _PATTY_RE.sub(r"\1bratplaetzchen", name)
    name = _CARROT_SALMON_RE.sub(lambda m: m[1] or m[2], name)
    name = _CABBAGE_RE.sub("ochsenherzkohl", name)
    return _JOINED_RE.sub(lambda m: "".join(part for part in m.groups() if part), name)
