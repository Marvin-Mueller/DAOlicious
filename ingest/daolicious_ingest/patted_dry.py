"""Food that is only patted dry: "Lachsfilet, aufgetaut und getrocknet" is fresh fish.

"Getrocknet" names the dried product, which is another entry on the histamine list. Behind steps
that only get fresh food ready to cook it is one more of those steps.
"""

import re

_STEP_RE = re.compile(r"\s*(?:[,;/&+]|\bund\b)\s*", re.IGNORECASE)
_BRACKET_RE = re.compile(r"\([^()]*\)|\[[^\[\]]*\]")
# Words like "schonend", "Ofen" or "geschwefelt" in front of "getrocknet" name the dried product.
_DRIED_RE = re.compile(
    r"(?:(?:dann|danach|anschlie(?:ß|ss)end|wieder|gut|sehr gut|gr(?:ü|ue)ndlich|sorgf(?:ä|ae)ltig"
    r"|vorsichtig|kurz)\s+)*(?:(?:mit|auf)\s+(?:etwas\s+)?k(?:ü|ue)chen\w+\s+)?getrocknet(?:e[rsnm]?)?",
    re.IGNORECASE,
)
# Only steps that clean, thaw or trim fresh food, whatever stands in front of the stem ("abgespült",
# "tiefgekühlt"); "abgekühlt" follows cooking. Dried food is sulphured, sweetened, cooked, rolled
# or sorted too, and washed before that, so one other step leaves it dried, the stricter reading.
_KITCHEN_WORD = (
    r"(?<![\w-])(?!un|(?:ab|aus)gek(?:ü|ue)hlt)"
    r"(?:[a-zäöüß]*(?:waschen|sp(?:ü|ue)lt|braust|putzt|s(?:ä|ae)ubert|reinigt|taut"
    r"|froren|k(?:ü|ue)hlt|tupft|tropft|gr(?:ä|ae)tet|h(?:ä|ae)utet|schuppt|k(?:ö|oe)pft|pariert"
    r"|filetiert)|ausgenommen|k(?:ü|ue)chenfertig"
    r"|(?:gr(?:ä|ae)ten?|haut|schuppen|innereien|sehnen)\s+befreit){ending}(?!\w)"
)
_KITCHEN_STEP_RE = re.compile(_KITCHEN_WORD.format(ending=""), re.IGNORECASE)
_KITCHEN_ADJECTIVE_RE = re.compile(_KITCHEN_WORD.format(ending="e[rsnm]?"), re.IGNORECASE)
# The shape of a participle in front of the food: what else was done to it, by any verb.
_OTHER_ADJECTIVE_RE = re.compile(
    r"(?<![\w-])(?!verschieden)[a-zäöüß]*(?:ge[a-zäöüß]{2,}(?:t|en)|iert"
    r"|(?:ent|ver|zer|be|ab|auf|aus|ein|an)[a-zäöüß]{3,}(?:t|en))e[rsnm]?(?!\w)",
    re.IGNORECASE,
)
# What a note says of the food without doing anything to it.
_NO_STEP = (
    r"(?:(?:bio|msc|tk|frisch|roh|wild|ganz|klein|(?:mittel)?gro(?:ß|ss)|reif|innen|au(?:ß|ss)en|am\s+st(?:ü|ue)ck|im\s+ganzen)(?:e[rsnm]?)?"
    r"|(?:ohne|mit|von|vom)\s+(?:der\s+|den\s+)?"
    r"(?:haut|gr(?:ä|ae)ten?|kopf|k(?:ö|oe)pfen?|schuppen|innereien|sehnen|fett|knochen|schwanz)"
    r"|aus\s+(?!de[rmn]\b)(?:[a-zäöüß]+e[rsnm]\s+)?[a-zäöüß-]+"
    r"|(?:ca\.?\s*|je\s+)*\d[\d.\s-]*(?:g|kg|st(?:ü|ue)cke?)?)"
)
_NO_STEP_RE = re.compile(rf"(?:{_NO_STEP})?", re.IGNORECASE)
# How and with what fresh food is cleaned or thawed. Any other word next to the cleaning
# ("gewaschen in Scheiben", "gewaschen ohne Stein") counts as another step.
_WATER = r"(?:(?:flie(?:ß|ss)|lauf)endem|(?:eis|lau)?(?:kalt|warm)em|klarem|viel|etwas)"
_HOW_IT_IS_CLEANED_RE = re.compile(
    rf"(?:\s*(?:{_NO_STEP}|sehr|gut|gr(?:ü|ue)ndlich|sorgf(?:ä|ae)ltig|vorsichtig|kurz|schonend"
    r"|leicht|von(?:\s+de[rn])?|bereits|schon|trocken|kalt|warm|hei(?:ß|ss)|dann|danach|anschlie(?:ß|ss)end|(?:ü|ue)ber\s+nacht"
    rf"|(?:unter|mit|in)\s+(?:{_WATER}\s+)*(?:wasser|k(?:ü|ue)hlschrank)|im\s+k(?:ü|ue)hlschrank"
    r"|(?:mit|auf)\s+(?:etwas\s+)?k(?:ü|ue)chen\w+"
    r"|(?:vom|beim)\s+(?:metzger|fleischer|fisch\w+))(?!\w))*\s*",
    re.IGNORECASE,
)
# Only dried food is soaked, rubbed or ground, or kept in oil or alcohol: "gewaschen, getrocknet,
# in Öl". What the cook does with fresh food too ("halbiert", "in Öl angebraten") says nothing.
_OF_DRIED_FOOD_RE = re.compile(
    r"[a-zäöüß]*(?:weicht|quollen|eingelegt|rebelt|mahlen|m(?:ö|oe)rsert|br(?:ö|oe)selt|pulverisiert"
    r"|konserviert)(?!\w)"
    r"|(?<!\w)in\s+(?:[\w-]+\s+)?(?:[\w-]*(?:(?:ö|oe)l|lake)|rum|alkohol|schnaps|\w*wein|\w*brand"
    r"|cognac|lik(?:ö|oe)r|essig|sirup|honig|wasser)\s*$",
    re.IGNORECASE,
)
# "Geschwefelt" or "ungeschwefelt": only dried fruit is sold as one or the other.
_SULPHUR_RE = re.compile(r"schwefelt", re.IGNORECASE)
# The adjectives right in front of the food; a noun with its capital ends them.
_ADJECTIVES_IN_FRONT_RE = re.compile(
    r"(?:(?:^\s*[^\W\d_]|(?<!\w)[a-zäöüß])[a-zäöüß-]*(?:\s*,\s*|\s+))*$"
)


def _only_cleans(step: str) -> bool:
    around, cleanings = _KITCHEN_STEP_RE.subn(" ", step)
    return cleanings > 0 and _HOW_IT_IS_CLEANED_RE.fullmatch(around) is not None


def _steps(note: str) -> list[str]:
    return [step.strip() for step in _STEP_RE.split(note)]


def steps_in_brackets(text: str) -> str:
    """The brackets of a food as steps: "(Bio) (gesalzen)" is "Bio, gesalzen"."""
    return ", ".join(bracket[1:-1] for bracket in _BRACKET_RE.findall(text))


def without_patting_dry(note: str, before: str = "", said: str = "", behind: str = "") -> str:
    """ "Gewaschen, getrocknet, geräuchert" as "gewaschen, geräuchert"; other notes stay.

    ``before`` is what stands in front of the food ("gewaschene Forelle, getrocknet"), ``said``
    are the steps read before the note ("Forelle (gesalzen), gewaschen, getrocknet") and
    ``behind`` is the text behind a note in brackets ("(gewaschen, getrocknet), in Öl").
    """
    in_front = _ADJECTIVES_IN_FRONT_RE.search(before)
    adjectives = in_front[0] if in_front else ""
    others = _KITCHEN_ADJECTIVE_RE.sub(" ", adjectives)
    if _SULPHUR_RE.search(f"{said} {note} {behind}") or _OTHER_ADJECTIVE_RE.search(others):
        return note
    # Every step and the separator behind it; the groups of the split alternate.
    parts = re.split(f"({_STEP_RE.pattern})", note, flags=re.IGNORECASE)
    steps = [step.strip() for step in parts[::2]]
    dried = next((i for i, step in enumerate(steps) if _DRIED_RE.fullmatch(step)), None)
    if dried is None:
        return note
    if any(map(_OF_DRIED_FOOD_RE.search, [*steps[dried + 1 :], *_steps(behind)])):
        return note
    in_front_of_it = [*_steps(said), *steps[:dried]]
    cleaning = [step for step in in_front_of_it if _NO_STEP_RE.fullmatch(step) is None]
    is_prepared = bool(cleaning) or others != adjectives
    if not is_prepared or not all(map(_only_cleans, cleaning)):
        return note
    return "".join(parts[: 2 * dried] + parts[2 * dried + 2 :])
