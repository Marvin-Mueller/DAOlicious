"""Canonical names of product label lines (ADR 0032, item 2).

A label names an additive by its class and then by its name or E number ("Säuerungsmittel:
Citronensäure", "Emulgator E 322"); Regulation (EU) No 1169/2011, Annex VII Part C, lists the
classes. The class says what the additive does, not what it is, so the canonical name is the
part after it, and an E number is written without a space ("e322"). The printed line stays as
it is, so nothing the label says is lost.
"""

from __future__ import annotations

import re

# Annex VII Part C in German, singular and plural, "ss" for the Swiss "ß".
_CLASSES = (
    r"säuerungsmittel|säureregulatore?n?|trennmittel|schaumverhüter|antioxidationsmittel|"
    r"füllstoffe?|farbstoffe?|emulgatore?n?|schmelzsalze?|festigungsmittel|"
    r"geschmacksverstärker|mehlbehandlungsmittel|schaummittel|geliermittel|überzugsmittel|"
    r"feuchthaltemittel|konservierungsstoffe?|konservierungsmittel|treibgase?|"
    r"backtriebmittel|komplexbildner|stabilisatore?n?|sü(?:ß|ss)ungsmittel|verdickungsmittel"
)
# The class, then a colon or a space, then the additive itself.
_CLASS_PREFIX = re.compile(rf"^(?:{_CLASSES})\s*(?::\s*|\s+)(?=\S)", re.IGNORECASE)
_E_NUMBER = re.compile(r"^e\s*-?\s*(\d{3,4}[a-z]?)$", re.IGNORECASE)


def additive_name(name: str) -> str:
    """The canonical name without a leading additive class; E numbers without a space.

    "säuerungsmittel: citronensäure" -> "citronensäure", "e 330" -> "e330". A line that is
    only the class ("Emulgator" before its bracket) keeps its name.
    """
    stripped = _CLASS_PREFIX.sub("", name.strip()).strip(" :")
    e_number = _E_NUMBER.match(stripped)
    return f"e{e_number.group(1).lower()}" if e_number else stripped
