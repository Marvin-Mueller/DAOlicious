"""How much of something a food holds: "Schokolade, 70 % Kakao", "Käse, 45 % Fett i. Tr."."""

from __future__ import annotations

import re

# "Schokolade, 70 % Kakao" says what its food holds; "35% Rahm" and "3,5%ige Milch" are foods.
_NUMBER = r"\d+(?:[.,]\d+)?\s*"
_SHARE = (
    r"(?:(?:mindestens\s|maximal\s|(?:mind|min|max)\.)\s*)?"
    rf"(?:(?:{_NUMBER}[-\u2013]\s*)?{_NUMBER})?%(?:ige[mnrs]?)?"
)
_HELD = (
    r"(?:\w*(?:anteil|gehalt)|[kc]a[kc]ao(?:masse|bestandteile)?|(?:milch)?fett|f\.?\s*i\.?\s*tr?"
    r"|trockenmasse|säure|frucht|alkohol|vol)\b"
)
_DRY_MATTER = r"(?:\s*(?:i\.\s*(?:d\.\s*)?T(?:r\b)?\.?|in\s+(?:der\s+)?Trockenmasse\b))?"
#: The same as a pattern: "45 % Fett i. Tr.", "3,5 %", never the start of "3,5%ige Milch".
SHARE_NOTE = rf"{_SHARE}(?!\w)(?:\s*{_HELD}\.?{_DRY_MATTER})?"
#: What the food in front holds: "70 % Kakao".
SHARE_OF_FRONT_RE = re.compile(rf"\s*{_SHARE}\s*{_HELD}", re.IGNORECASE)
#: Only a number in front of a food: "35% Rahm".
SHARE_RE = re.compile(rf"\s*{_SHARE}(?:$|\s+(?!{_HELD}))", re.IGNORECASE)
