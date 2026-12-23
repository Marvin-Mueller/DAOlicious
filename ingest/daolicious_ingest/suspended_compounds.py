"""Suspended compounds: "Gemüse-/Hühnerbrühe" written out as "Gemüsebrühe/Hühnerbrühe".

German shares the last part of two compounds and leaves a hyphen behind. Read as written, the
first food is lost or wrong ("Weiß-" is no wine, "Rinder-" no broth). Where a compound splits
cannot be guessed from its letters ("Schwein" ends in "wein"), so only listed heads are read.
"Zitronen- und Orangensaft" is written out as two juices; "Salz- und Pfeffermischung" names one
product and stays as it is, because a mix is no listed head.

Two colours share their noun the same way: "gelbe und rote Peperoni".
"""

from __future__ import annotations

import re

# The shared last parts, longest first: "Rinder-/Schweinehackfleisch" shares "hackfleisch",
# "Rot-/Weissweinessig" shares "weinessig", not "essig". A head that is itself a compound and
# names another food than its last part belongs here too ("dicksaft" is no "saft").
_HEAD_WORDS = """
    brühe brühwürfel bouillon fond suppe wein weinessig essig saft sirup wasser likör öl
    dicksaft kraftbrühe schmalz fett butter margarine milch buttermilch kondensmilch
    rahm sauerrahm sahne joghurt jogurt quark käse frischkäse hartkäse weichkäse leberkäse
    mehl vollkornmehl stärke griess grieß flocken kleie teig sauerteig hefeteig blätterteig
    brot brötchen vollkornbrot toastbrot knäckebrot nudeln vollkornnudeln
    zucker honig konfitüre marmelade gelee schokolade kuvertüre salz pfeffer senf
    fleisch hackfleisch trockenfleisch gehacktes hack
    filet filets brust brustfilet brustfilets keulen
    schnitzel schinken rohschinken speck wurst würstchen
    bratwurst leberwurst blutwurst trockenwurst fleischwurst
    kohl salat zwiebel zwiebeln bohnen linsen erbsen kartoffeln tomaten kürbis melone pilze
    beeren kirschen nüsse kerne körner samen sprossen schale schalen abrieb
    mark mus hummus bier weizenbier sauce soße sosse rahmsauce
    pulver milchpulver brühpulver brühepulver bouillonpulver suppenpulver saucenpulver
    puddingpulver proteinpulver eiweisspulver eiweißpulver
"""
_HEADS = sorted(_HEAD_WORDS.split(), key=len, reverse=True)
# Words that end like a head but are another word: "Rind-/Schwein" is no "Rindwein".
_NOT_A_COMPOUND = ("schwein", "alkohol")
# Only a kind of milk shares "milchpulver"; "Kakao- oder Magermilchpulver" starts with cocoa
# powder, which has no milk.
_MILK_KINDS = (
    *("voll", "mager", "halbfett", "butter", "kuh", "ziegen", "schaf", "schafs", "stuten"),
    *("kokos", "soja", "mandel", "hafer", "reis"),
)
# Without "nuss" these name no nut: "Hasel- und Walnussmehl" is hazelnut meal, and "Haselmehl"
# would pass for a flour. "Mandel-" or "Kokos-" stand on their own.
_NUT_STEMS = ("hasel", "wal", "baum", "erd", "para", "pekan", "pecan", "macadamia")
# These mean the nut whatever follows: "Hasel- und Mandelkerne".
_ALWAYS_NUTS = ("hasel", "wal", "para")
_NUT_PART_RE = re.compile(r"(?<=\w)n(?:u|ü|ue)(?:ss|ß)")
# A word that ends in one of these before the listed head has a longer, unlisted head
# ("Lammdörrfleisch" shares "dörrfleisch"): sharing only "fleisch" would name another food.
_LONGER_HEAD = (
    *("trocken", "dörr", "räucher", "koch", "brat", "roh", "leber", "blut", "streich"),
    *("schmelz", "hart", "weich", "sauer", "dick", "kondens", "kraft"),
    *("blätter", "hefe", "mürbe", "vollkorn", "toast", "knäcke"),
)
_MIN_STEM = 3
# Four letters, so "Kirsch-" does not look like the start of "schokolade".
_MIN_OVERLAP = 4

_STEM = r"[A-ZÄÖÜ][a-zäöüß]{2,}"
_SUSPENDED_RE = re.compile(
    rf"(?<![\w-])(?P<stems>{_STEM}-(?:\s*[,/]\s*{_STEM}-)*)"
    r"(?P<joiner>\s*/\s*|\s+(?:oder|bzw\.?|beziehungsweise|und(?:\s*/\s*oder)?|&)\s+)"
    r"(?P<last>[A-ZÄÖÜ][a-zäöüß]+(?:-[A-ZÄÖÜ][a-zäöüß]+)?)(?![\w-])"
)
_AND = ("und", "&")
_STEM_SPLIT_RE = re.compile(r"\s*[,/]\s*")

_COLOUR = r"(?:rot|gelb|gr(?:ü|ue)n|schwarz|wei(?:ß|ss)|braun|blau|orang|hell|dunkl)(?:e|er|es|en)"
_COLOURS_RE = re.compile(
    rf"^(?P<first>{_COLOUR}(?:\s*,\s*{_COLOUR})*)\s+(?:und|&)\s+(?P<last>{_COLOUR})"
    r"\s+(?P<noun>[A-ZÄÖÜ][\w-]+)(?![\w-])(?!\s*(?:/|(?:oder|bzw|beziehungsweise)\b))"
)


def write_out_colours(text: str) -> str:
    """Give each colour the noun: "gelbe und rote Peperoni" -> "gelbe Peperoni und rote Peperoni".

    The knowledge base rates both foods of such a line; "gelbe" alone is none it knows, and
    white and dark chocolate do not carry the same.
    """
    match = _COLOURS_RE.match(text)
    if match is None:
        return text
    colours = [*re.split(r"\s*,\s*", match["first"]), match["last"]]
    return " und ".join(f"{c} {match['noun']}" for c in colours) + text[match.end() :]


def write_out(text: str) -> str:
    """Give every suspended word in *text* the last part it shares with the word it leans on.

    "Rinder-, Gemüse- oder Hühnerbrühe" -> "Rinderbrühe oder Gemüsebrühe oder Hühnerbrühe".
    Between two foods the slash or "bzw." stays, so the choice is joined like one between
    whole words. A longer list takes "oder" (or "und") throughout: the comma rule would drop the
    rest, and mixed joiners would stay glued. An unlisted head changes nothing.
    """
    return _SUSPENDED_RE.sub(_write_out_match, text)


def _write_out_match(match: re.Match[str]) -> str:
    stems = [piece.removesuffix("-") for piece in _STEM_SPLIT_RE.split(match["stems"])]
    joiner = match["joiner"]
    if len(stems) > 1 or "oder" in joiner:
        joiner = " und " if joiner.strip() in _AND else " oder "
    written = ""
    for stem in stems:
        head = _shared_head(stem, match["last"])
        if head is None:
            return match[0]
        written += f"{stem}{head}{joiner}"
    return written + match["last"]


def _shared_head(stem: str, last: str) -> str | None:
    """The listed head *last* ends in, without what *stem* already carries of it.

    "Rotwein-/Weissweinessig" shares "essig", because "Rotwein" already ends in the "wein"
    of "weinessig". A nut's first part shares everything from "nuss" on, listed or not.
    """
    word = last.lower()
    if word.endswith(_NOT_A_COMPOUND):
        return None
    nut_part = _NUT_PART_RE.search(word)
    if nut_part and stem.lower() in _NUT_STEMS:
        return word[nut_part.start() :]
    for head in _HEADS:
        rest = word.removesuffix(head).rstrip("-")
        if rest == word or len(rest) < _MIN_STEM or _overlaps(stem, head):
            continue
        if head == "milchpulver" and stem.lower() not in _MILK_KINDS:
            continue
        # "Blut-/Leberwurst": "leber" alone is the word's own first part, not a longer head.
        unlisted = rest.endswith(_LONGER_HEAD) and rest not in _LONGER_HEAD
        if unlisted:
            return None
        return f"nuss{head}" if stem.lower() in _ALWAYS_NUTS else head
    return None


def _overlaps(stem: str, head: str) -> bool:
    return any(
        stem.lower().endswith(head[:length]) for length in range(_MIN_OVERLAP, len(head) + 1)
    )
