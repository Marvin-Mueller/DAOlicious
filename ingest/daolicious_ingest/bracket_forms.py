"""How a food is kept, written in brackets: "Lachs (geräuchert)" is "Lachs, geräuchert".

Brackets are dropped from a name, so the smoked fish would rate like the fresh one.
"""

import re

from daolicious_ingest.comma_lists import OTHERWISE
from daolicious_ingest.kept_fish import is_seasoned_or_cooked
from daolicious_ingest.pickled_vegetables import names_a_second_pickle, says_only_soaked
from daolicious_ingest.spellings import form_in_front

_FOOD_WITH_NOTE_RE = re.compile(
    r"(?<![\w-])(?P<food>[^\W\d_][\w-]*)\s*(?:\((?P<round>[^()]*)\)|\[(?P<square>[^\[\]]*)\])"
)
_STEP_RE = re.compile(r"\s*(?:[,;/]|\bund\b|&|\+)\s*", re.IGNORECASE)
# "z. B. geräuchert": the recipe means this form.
_ADVICE_RE = re.compile(
    r"(?:z\.?\s*b\.?|zum beispiel|am (?:besten|liebsten)|vorzugsweise|m(?:ö|oe)glichst|idealerweise"
    r"|gerne?|bereits|schon|fertig)\s+",
    re.IGNORECASE,
)
_SMOKED_OVER_RE = re.compile(
    r"(?:(?:ü|ue)ber|auf|mit|im|in)\s+(?:\w+\s+)?[\w-]*(?:holz|sp(?:ä|ae)nen|rauch|heu|ofen)\s+(?=ger(?:ä|ae)uchert)",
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
    r"(?:(?:(?:aus|vom?|von)\s+)?[A-ZÄÖÜ][\w-]*(?:\s+[A-ZÄÖÜ][\w-]*)*"
    r"|(?:luft)?(?:getrocknet|ged(?:ö|oe)rrt)|gep(?:ö|oe)kelt)?"
)
# "Gewaschen und getrocknet" is patted dry in the kitchen. "Gedörrt" and "luftgetrocknet" never are.
_PATTED_DRY_RE = re.compile(r"(?:[^\W\d_]+\s+)?getrocknet(?!\w)", re.IGNORECASE)
_WASHED = (
    r"(?<!\w)(?:(?:ab|aus)?ge(?:waschen|sp(?:ü|ue)lt|braust|putzt)|ges(?:ä|ae)ubert|gereinigt"
    r"|ausgenommen|(?:ent|ge)schuppt)"
)
_WASHED_RE = re.compile(rf"{_WASHED}(?!\w)", re.IGNORECASE)
_WASHED_IN_FRONT_RE = re.compile(rf"{_WASHED}e[rsnm]?\s+$", re.IGNORECASE)
_STEP_IN_CAPITALS_RE = re.compile(r"\b(?:GE|ENT|AB|ZER)[A-ZÄÖÜ]+(?:T|EN)\b")
_PLANT = r"\b(?:vegan|vegetarisch|veggie|pflanzlich)"
_PLANT_NOTE_RE = re.compile(_PLANT, re.IGNORECASE)
# "Veganer Lachs (geräuchert)", "Lachs (geräuchert), vegan"; "vegane Butter und Lachs" is fish.
_PLANT_IN_FRONT_RE = re.compile(
    rf"{_PLANT}\w*(?:\s+(?!(?:und|oder|mit|zu|auf|in)\b)[\w-]+)*\s+$", re.IGNORECASE
)
_PLANT_BEHIND_RE = re.compile(rf"\s*[,(\[]?\s*{_PLANT}(?!\w)", re.IGNORECASE)


# "Lachs (Tofu)", "Lachs (aus Karotten)"; "Lachs (oder Tofu)" and "(mit Tofu)" are fish.
_PLANT_FOOD_RE = re.compile(
    r"(?!(?:mit|oder|auf|zu)\b)(?:aus\s+)?(?:[\w-]+\s+)?(?:r(?:ä|ae)ucher)?"
    r"(?:tofu|seitan|tempeh|soja|karotten?|m(?:ö|oe)hren?|r(?:ü|ue)e?bli)(?:-?basis)?",
    re.IGNORECASE,
)


def is_plant_version(note: str) -> bool:
    """Whether the bracket of a food says that it is made of plants: "vegan", "Tofu"."""
    if _OPEN_NOTE_RE.search(note):
        return False
    steps = _STEP_RE.split(note.strip())
    return any(_PLANT_NOTE_RE.search(step) or _PLANT_FOOD_RE.fullmatch(step) for step in steps)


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
    before = _STEP_IN_CAPITALS_RE.sub(lambda step: step[0].lower(), before)
    return all(_BEFORE_KEEPING_SALT_RE.fullmatch(step) for step in _STEP_RE.split(before))


def kept_name(food: str, note: str, before: str, behind: str) -> str | None:
    """The name of ``food`` when ``note`` says how it is kept, or None.

    ``before`` and ``behind`` are what the line says around the food and its note.
    """
    if (
        _PLANT_NOTE_RE.search(note)
        or names_a_second_pickle(note)
        or _PLANT_IN_FRONT_RE.search(before)
        or _PLANT_BEHIND_RE.match(behind)
    ):
        return None
    for step in _STEP_RE.finditer(f",{note}"):
        rest = f",{note}"[step.end() :]
        said = note[: len(note) - len(rest)]
        if _OPEN_NOTE_RE.search(said):
            break
        if _SALTED_RE.match(rest) and (is_seasoned_or_cooked(note) or not _keeps(said)):
            continue
        washed = _WASHED_RE.search(said) or _WASHED_IN_FRONT_RE.search(before)
        if washed and _PATTED_DRY_RE.match(rest):
            continue
        line = f"{food}, {_SMOKED_OVER_RE.sub('', _ADVICE_RE.sub('', rest, count=1), count=1)}"
        # The rest of the note is dropped: a food in there must not leave a milder name.
        soaking = says_only_soaked(note, behind)
        if (named := form_in_front(line, soaking=soaking)) != line:
            return _spelled_like(food, named)
    return None


def _named(match: re.Match[str]) -> str:
    note = (match["round"] or match["square"] or "").strip()
    before, behind = match.string[: match.start()], match.string[match.end() :]
    return kept_name(match["food"], note, before, behind) or match[0]


def forms_out_of_brackets(text: str) -> str:
    """ "Lachs (kalt geräuchert) und Gurke" as "räucherlachs und Gurke"; other notes stay."""
    return _FOOD_WITH_NOTE_RE.sub(_named, text)
