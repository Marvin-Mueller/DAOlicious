"""Suspended compounds: "Gemüse-/Hühnerbrühe" written out as "Gemüsebrühe/Hühnerbrühe".

German shares the last part of two compounds and leaves a hyphen behind. Read as written, the
first food is lost or wrong ("Weiß-" is no wine, "Rinder-" no broth). Where a compound splits
cannot be guessed from its letters ("Schwein" ends in "wein"), so only listed heads are read.
"Salz- und Pfeffermischung" names one product, not a choice, and stays as it is.
"""

from __future__ import annotations

import re

# The shared last parts, longest first: "Rinder-/Schweinehackfleisch" shares "hackfleisch",
# "Rot-/Weissweinessig" shares "weinessig", not "essig".
_HEAD_WORDS = """
    brühe brühwürfel bouillon fond suppe wein weinessig essig saft sirup wasser likör öl
    schmalz fett butter margarine milch rahm sahne joghurt jogurt quark käse frischkäse
    mehl vollkornmehl stärke griess grieß flocken kleie teig brot brötchen nudeln
    zucker honig konfitüre marmelade gelee schokolade kuvertüre salz pfeffer senf
    fleisch hackfleisch gehacktes hack filet filets brust brustfilet brustfilets keulen
    schnitzel schinken speck wurst würstchen
    kohl salat zwiebel zwiebeln bohnen linsen erbsen kartoffeln tomaten kürbis melone pilze
    beeren kirschen nüsse kerne samen sprossen schale schalen abrieb
"""
_HEADS = sorted(_HEAD_WORDS.split(), key=len, reverse=True)
# Words that end like a head but are another word: "Rind-/Schwein" is no "Rindwein".
_NOT_A_COMPOUND = ("schwein",)
_MIN_STEM = 3
# Four letters, so "Kirsch-" does not look like the start of "schokolade".
_MIN_OVERLAP = 4

_STEM = r"[A-ZÄÖÜ][a-zäöüß]{2,}"
_SUSPENDED_RE = re.compile(
    rf"(?<![\w-])(?P<stems>{_STEM}-(?:\s*[,/]\s*{_STEM}-)*)"
    r"(?P<joiner>\s*/\s*|\s+(?:oder|bzw\.?|beziehungsweise)\s+)"
    r"(?P<last>[A-ZÄÖÜ][a-zäöüß]+(?:-[A-ZÄÖÜ][a-zäöüß]+)?)(?![\w-])"
)
_STEM_SPLIT_RE = re.compile(r"\s*([,/])\s*")


def write_out(text: str) -> str:
    """Give every suspended word in *text* the last part it shares with the word it leans on.

    "Rinder-, Gemüse- oder Hühnerbrühe" -> "Rinderbrühe oder Gemüsebrühe oder Hühnerbrühe".
    The slash or "bzw." stays, so the choice is joined like one between whole words. A comma
    becomes "oder", or the comma rule would drop the rest. An unlisted head changes nothing.
    """
    return _SUSPENDED_RE.sub(_write_out_match, text)


def _write_out_match(match: re.Match[str]) -> str:
    # ["Rinder-", ",", "Gemüse-"]: the stems with their separators in between.
    pieces = _STEM_SPLIT_RE.split(match["stems"])
    joiners = [" oder " if separator == "," else "/" for separator in pieces[1::2]]
    joiners.append(match["joiner"])
    written = ""
    for piece, joiner in zip(pieces[::2], joiners, strict=True):
        stem = piece.removesuffix("-")
        head = _shared_head(stem, match["last"])
        if head is None:
            return match[0]
        written += f"{stem}{head}{joiner}"
    return written + match["last"]


def _shared_head(stem: str, last: str) -> str | None:
    """The listed head *last* ends in, without what *stem* already carries of it.

    "Rotwein-/Weissweinessig" shares "essig", because "Rotwein" already ends in the "wein"
    of "weinessig".
    """
    word = last.lower()
    if word.endswith(_NOT_A_COMPOUND):
        return None
    for head in _HEADS:
        rest = word.removesuffix(head)
        if rest != word and len(rest.rstrip("-")) >= _MIN_STEM and not _overlaps(stem, head):
            return head
    return None


def _overlaps(stem: str, head: str) -> bool:
    return any(
        stem.lower().endswith(head[:length]) for length in range(_MIN_OVERLAP, len(head) + 1)
    )
