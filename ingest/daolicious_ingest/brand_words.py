"""brand_words.py -- Drop shop and product brands from the start of an ingredient name.

Recipe portals name the product they sell: "Betty Bossi Pesto alla Genovese", "Fine Food
Sablé pur beurre", "Coop Naturaplan Milch". A brand in brackets already goes with the
parser's bracket rule; a brand in front stayed in the canonical name, so whole-name lookups
(histamine list, plural map, knowledge-base heads) missed the food. The hand-kept list lives
in ``brand_words.json``; only whole words at the start go, and only when a food word is left.
"""

from __future__ import annotations

import json
import re
from functools import cache
from pathlib import Path

_BRANDS = Path(__file__).with_name("brand_words.json")
# Trademark signs that portals print after a brand.
_MARKS_RE = re.compile(r"[®™]")


@cache
def _brand_re() -> re.Pattern[str]:
    data = json.loads(_BRANDS.read_text(encoding="utf-8"))
    brands = sorted({b.strip().lower() for b in data["brands"] if b.strip()}, key=len, reverse=True)
    # A brand only as whole words at the start, followed by a space ("karma" never in "karmakuchen").
    return re.compile(r"^(?:" + "|".join(re.escape(b) for b in brands) + r")\s+")


def drop_brands(name: str) -> str:
    """*name* (lower case) without leading brands; unchanged when nothing but a brand is left."""
    text = _MARKS_RE.sub("", name).strip()
    pattern = _brand_re()
    while True:
        rest = pattern.sub("", text, count=1).strip()
        if rest == text or not any(ch.isalpha() for ch in rest):
            return text
        text = rest
