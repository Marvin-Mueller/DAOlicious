"""How a food is kept, written in brackets: "Lachs (geräuchert)" is "Lachs, geräuchert".

Brackets are dropped from a name, so the smoked fish would rate like the fresh one.
"""

import re

from daolicious_ingest.comma_lists import OTHERWISE
from daolicious_ingest.spellings import form_in_front, is_seasoned

_FOOD_WITH_NOTE_RE = re.compile(
    r"(?<![\w-])(?P<food>[^\W\d_][\w-]*)\s*(?:\((?P<round>[^()]*)\)|\[(?P<square>[^\[\]]*)\])"
)
_STEP_RE = re.compile(r"\s*(?:[,;/]|\bund\b|&|\+)\s*", re.IGNORECASE)
# "z. B. geräuchert": the recipe means this form.
_ADVICE_RE = re.compile(
    r"(?:z\.?\s*b\.?|zum beispiel|am besten|vorzugsweise|gerne?|bereits|schon|fertig)\s+",
    re.IGNORECASE,
)
# In front of the form: takes it back, leaves it to the cook or says it of another food
# ("Speck (alternativ Tofu, geräuchert)").
_OPEN_NOTE_RE = re.compile(
    rf"\b(?:{OTHERWISE}|nicht|kein\w*|ohne|(?:an)?statt|stattdessen|anstelle|beziehungsweise"
    r"|alternative\w*|ersatz|wahlweise|notfalls)(?!\w)",
    re.IGNORECASE,
)
_SALTED_RE = re.compile(r"(?:\w+\s+)?gesalzen", re.IGNORECASE)
# Salt behind a kitchen step ("gewaschen, gesalzen", "mit Zitrone beträufelt, gesalzen") is one more
# of them. Only what the fish is ("Bio", "aus Norwegen") or another way of keeping it may stand
# in front of salt that keeps the fish.
_BEFORE_KEEPING_SALT_RE = re.compile(
    r"(?:(?:(?:aus|vom?|von)\s+)?(?:[A-ZÄÖÜ][\w-]*\s*)+"
    r"|(?:luft)?(?:getrocknet|ged(?:ö|oe)rrt)|gep(?:ö|oe)kelt)?"
)
_PLANT_NOTE_RE = re.compile(r"\b(?:vegan|vegetarisch|pflanzlich)", re.IGNORECASE)


def _spelled_like(food: str, named: str) -> str:
    """The noun of ``named`` with the capital of ``food``: in "Tomate, Lachs (geräuchert)" only a
    word that looks like a noun is read as a second food."""
    if not food[0].isupper():
        return named
    front, _, last = named.rpartition(" ")
    if last.endswith(("getrocknet", "geräuchert")):
        return named[0].upper() + named[1:]
    return f"{front} {last.capitalize()}".strip()


def _keeps(before: str) -> bool:
    """Whether salt behind these steps of a note can still be how the fish is kept."""
    return all(_BEFORE_KEEPING_SALT_RE.fullmatch(step) for step in _STEP_RE.split(before))


def _named(match: re.Match[str]) -> str:
    note = (match["round"] or match["square"] or "").strip()
    if _PLANT_NOTE_RE.search(note):
        return match[0]
    for step in _STEP_RE.finditer(f",{note}"):
        rest = f",{note}"[step.end() :]
        before = note[: len(note) - len(rest)]
        if _OPEN_NOTE_RE.search(before):
            break
        if _SALTED_RE.match(rest) and (is_seasoned(note) or not _keeps(before)):
            continue
        line = f"{match['food']}, {_ADVICE_RE.sub('', rest, count=1)}"
        if (named := form_in_front(line)) != line:
            return _spelled_like(match["food"], named)
    return match[0]


def forms_out_of_brackets(text: str) -> str:
    """ "Lachs (kalt geräuchert) und Gurke" as "räucherlachs und Gurke"; other notes stay."""
    return _FOOD_WITH_NOTE_RE.sub(_named, text)
