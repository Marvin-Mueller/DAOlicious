"""ice_cream.py -- Read "Eis (Vanille)" as the ice cream it names.

Chefkoch writes the flavour of ice cream in brackets ("Eis (Vanille)", "Eis (Schoko)"). The
parser drops bracketed text, so the line became plain "eis", which may be ice cubes and only
"may contain" milk. A bracket that is exactly one ice cream flavour turns the name into the
compound the knowledge base rates as ice cream ("vanilleeis", with milk and high lactose;
"erdbeereis", which may hold milk). Only flavours whose compound the knowledge base reads
(`FlavouredIces.cs`, `traits.json`); any other bracket stays a note.

"Fruchteis (Sorbet)" is a sorbet: that bracket settles the milk, so the name keeps it.
"""

from __future__ import annotations

import re

from daolicious_ingest.spellings import fold_flavoured_ice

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

#: Ice without milk.
_NO_MILK = frozenset({"sorbet", "wassereis"})
_PLAIN = frozenset({"eis", "speiseeis"})

_BRACKET_RE = re.compile(r"\(\s*([^()]+?)\s*\)")


def flavoured_ice(name: str, text: str) -> str:
    """The ice a bracket names: "eis (Vanille)" -> "vanilleeis", "fruchteis (Sorbet)" ->
    "fruchtsorbet"; else ``name``."""
    if not name.endswith("eis"):
        return name
    brackets = _BRACKET_RE.findall(text)
    if len(brackets) != 1:
        return name
    bracket: str = brackets[0].lower()
    if bracket in _NO_MILK:
        if name in _PLAIN:
            return bracket
        # The last word: "gemischtes fruchteis" is a fruit ice as well.
        if fold_flavoured_ice(name).split(" ")[-1] == "fruchteis":
            return f"{name.removesuffix('eis')}sorbet"
    return _FLAVOURED.get(bracket, name) if name == "eis" else name
