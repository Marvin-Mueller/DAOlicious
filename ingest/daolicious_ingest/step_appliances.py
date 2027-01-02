"""step_appliances.py -- Which kitchen appliance a step needs (docs/features/one-field.md).

Ingest-side, deterministic and offline, like ``kids_steps.py``: a step that cooks in the oven gets
the tag ``oven`` in ``step_tags_json``, so the recipe search can answer "ohne Ofen" from a stored
value. Tags are plain device ids; further appliances belong in this file.

When in doubt a step counts as one that needs the oven: a recipe missing from "ohne Ofen" costs
little, one that then asks for an oven breaks the promise. German says "backen" for the cake in the
oven and the pancake in the pan, so the bare verb only counts without a word for a pan, hot fat or a
waffle iron in the recipe's step, or for what is only ever baked there.
"""

from __future__ import annotations

import re
from collections.abc import Sequence
from typing import Any

OVEN = "oven"

#: The oven by name, what stands in it, or what only it does. "Ofenfrisches Brot", an ovenproof
#: dish and baking paper, which also lines a mould for the fridge, need none by themselves.
_OVEN = re.compile(
    r"ofen(?!fest|frisch|warm|kartoffel|gemüse)|\bofe\b|umluft|heißluft|heissluft|ober-?\s?(?:/|und)\s?unterhitze"
    r"|\bunterhitze|\boberhitze|überback|gratinier|\b(?:back)?blech(?:e|en|s|es)?\b"
    r"|springform|kastenform|gugelhupfform|muffinform|muffinblech|auflaufform|tarteform|backform"
    r"|\boven(?!proof|-proof)|\bbak(?:e|ing)\b(?! powder| soda)"
    r"|baking (?:sheet|tray|tin|dish)|\bbroil"
    r"|(?<!papel de )\bhorno|\bhorne|\bgratina|bandeja",
)
#: An air fryer is no oven, whatever it is called.
_AIR_FRYER = re.compile(r"hei(?:ß|ss)luftfritteuse|air ?fryer|freidora de aire")
_BAKES = re.compile(r"\b(?:ge|aus|auf|fertig)?back(?:en|t|e)?\b")
_ELSEWHERE = re.compile(
    r"pfanne|\bfett\b|(?:\bin|im) (?:\w+ )?(?:\w*butter|\w*öl|\w*fett|\w*schmalz)\b"
    r"|ausback|frittier|waffel|pfannkuchen|pfannenkuchen|eierkuchen|crêpe|crepe|omelett|puffer|rösti|blini"
    r"|brotbackautomat|raclette"
)


def needs_oven(step: object) -> bool:
    """Whether a step cooks in the oven or gets it hot."""
    if not isinstance(step, str):
        return False
    text = _AIR_FRYER.sub(" ", step.lower())
    return _OVEN.search(text) is not None or (
        _BAKES.search(text) is not None and _ELSEWHERE.search(text) is None
    )


def tag(steps: Sequence[Any]) -> list[list[str]]:
    """The appliances of each step, parallel to ``steps``."""
    tags: list[list[str]] = []
    in_pan = False
    for step in steps:
        text = step.lower() if isinstance(step, str) else ""
        bakes = _BAKES.search(text) is not None
        # "3 Minuten fertig backen" goes on in the pan the step before baked in.
        oven = needs_oven(step) and not (in_pan and bakes and _OVEN.search(text) is None)
        tags.append([OVEN] if oven else [])
        in_pan = in_pan or (bakes and _ELSEWHERE.search(text) is not None)
    return tags
