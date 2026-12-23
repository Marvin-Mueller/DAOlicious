"""ice_cream.py -- Read "Eis (Vanille)" as the ice cream it names.

Chefkoch writes the flavour of ice cream in brackets ("Eis (Vanille)", "Eis (Schoko)"). The
parser drops bracketed text, so the line became plain "eis", which may be ice cubes and only
"may contain" milk. A bracket that is exactly one ice cream flavour turns the name into the
compound the knowledge base rates as ice cream ("vanilleeis", with milk and high lactose;
"erdbeereis", which may hold milk). Only flavours whose compound the knowledge base reads
(`FlavouredIces.cs`, `traits.json`); any other bracket stays a note.
"""

from __future__ import annotations

import re

_FLAVOURED: dict[str, str] = {
    "vanille": "vanilleeis",
    "schokolade": "schokoladeneis",
    "schoko": "schokoeis",
    "sahne": "sahneeis",
    "milch": "milcheis",
    "stracciatella": "stracciatellaeis",
    "erdbeer": "erdbeereis",
    "erdbeere": "erdbeereis",
    "erdbeeren": "erdbeereis",
    "himbeer": "himbeereis",
    "himbeere": "himbeereis",
    "himbeeren": "himbeereis",
    "zitrone": "zitroneneis",
    "mango": "mangoeis",
    "banane": "bananeneis",
    "kirsch": "kirscheis",
    "kirsche": "kirscheis",
    "frucht": "fruchteis",
    "kaffee": "kaffeeeis",
    "karamell": "karamelleis",
}

_BRACKET_RE = re.compile(r"\(\s*([^()]+?)\s*\)")


def flavoured_ice(name: str, text: str) -> str:
    """The flavoured ice cream compound for ``name`` "eis" with a flavour bracket, else ``name``."""
    if name != "eis":
        return name
    brackets = _BRACKET_RE.findall(text)
    if len(brackets) != 1:
        return name
    return _FLAVOURED.get(brackets[0].lower(), name)
