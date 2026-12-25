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
# The shape of a participle: what else was done to the food, by any verb. How it was caught, grown
# or sold is nothing done to it, and "Gewicht", "gesamt" and "Angebot" only look like one.
_OTHER_PARTICIPLE = (
    r"(?<![\w-])(?!un|verschieden|(?:ins)?gesamt|angebot|belieb|\w*(?:gewicht|geeignet|fangen|angelt|fischt"
    r"|z(?:ü|ue)chtet|erntet|zupft|lesen|pfl(?:ü|ue)ckt|kauft|stellt|packt|wachsen|zertifiziert|vakuumiert))"
    r"[a-zäöüß]*(?:ge[a-zäöüß]{2,}(?:t|en)|iert"
    r"|(?:ent|ver|zer|be|ab|auf|aus|ein|an)[a-zäöüß]{3,}(?:t|en))"
)
_OTHER_ADJECTIVE_RE = re.compile(rf"{_OTHER_PARTICIPLE}e[rsnm]?(?!\w)", re.IGNORECASE)
# What a bracket says was done to the food, or that it is a dried product. Everything else there
# names its amount, kind or quality ("à 300 g", "Sushi-Qualität", "Rückenfilet").
_DONE_IN_BRACKET_RE = re.compile(
    rf"{_OTHER_PARTICIPLE}(?!\w)|ohne\s+(?:stein|kern)|(?<!\w)soft|trocken|d(?:ö|oe)rr|backpflaum|stockfisch|klippfisch|jerky"
    r"|(?<!\w)in\s+(?:[\w-]+\s+)*[\w-]*(?:streifen|scheiben|w(?:ü|ue)rfeln?|st(?:ü|ue)cke?n?|ringen?"
    r"|h(?:ä|ae)lften|spalten|flocken)(?!\w)|(?:flocken|pulver|chips)(?!\w)"
    r"|(?<!\w)mit\s+(?:[\w-]+\s+)*[\w-]*(?:salz|zucker|honig|sirup|pfeffer|gew(?:ü|ue)rz\w*|marinade)(?!\w)",
    re.IGNORECASE,
)
# What a note says of the food without doing anything to it. Dried figs are "handverlesen" and dried
# basil is "gezupft" too, so neither says that the food was washed.
_NO_STEP = (
    r"(?:(?:bio|msc|tk|frisch|roh|wild|ganz|klein|(?:mittel)?gro(?:ß|ss)|reif|innen|au(?:ß|ss)en|am\s+st(?:ü|ue)ck|im\s+ganzen)(?:e[rsnm]?)?"
    r"|(?:ohne|mit|von|vom)\s+(?:der\s+|den\s+)?"
    r"(?:haut|gr(?:ä|ae)ten?|kopf|k(?:ö|oe)pfen?|schuppen|innereien|sehnen|fett|knochen|schwanz)"
    r"|(?:bl(?:ä|ae)tt(?:er|chen)\s+)?(?:von\s+den\s+stielen\s+)?[a-zäöüß]*(?:zupft|lesen)"
    r"|aus\s+(?!de[rmn]\b)(?:[a-zäöüß]+e[rsnm]\s+)?[a-zäöüß-]+"
    r"|(?:ca\.?\s*|je\s+|(?:à|á|a)\s*)*\d[\d.\s-]*+(?:g|gr|gramm|kg|kilo|st(?:ü|ue)cke?)?"
    r"(?:\s+(?:pro|je)\s+(?:st(?:ü|ue)ck|filet|person))?)"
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
# A dried product by its own name; "trocken" alone is how fresh food is patted ("trocken getupft").
_DRIED_PRODUCT = (
    r"(?:trocken(?:pflaum|fr(?:u|ü|ue)cht|obst|fleisch|fisch|tomat|pilz)|d(?:ö|oe)rr|backpflaum"
    r"|stockfisch|klippfisch|jerky)"
)
# Only dried food is soaked, rubbed or ground, or kept in oil or alcohol: "gewaschen, getrocknet,
# in Öl". What the cook does with fresh food too ("halbiert", "in Öl angebraten") says nothing.
_OF_DRIED_FOOD_RE = re.compile(
    r"[a-zäöüß]*(?:w(?:ä|ae)ssert|weicht|weichen|qu(?:o|e)llen|tr(?:ä|ae)nkt|rehydriert|eingelegt|rebelt|mahlen|m(?:ö|oe)rsert|br(?:ö|oe)selt|pulverisiert"
    r"|konserviert)(?!\w)"
    r"|(?<!\w)in\s+(?:[\w-]+\s+)?(?:(?:[\w-]*(?:(?:ö|oe)l|lake)|essig|sirup|honig|wasser)\s*$"
    r"|(?:rum|alkohol|\w*schnaps|\w*wein|\w*brand|cognac|lik(?:ö|oe)r|grappa|wodka|vodka|amaretto"
    r"|whiske?y|calvados|kirsch(?:wasser)?|sherry|gin|obstler|marsala)(?:\s+mariniert)?\s*$)"
    rf"|^(?!.*(?<!\w)(?:kein\w*|nicht|ohne|statt|oder|mit|dazu)(?!\w)).*(?<!\w){_DRIED_PRODUCT}",
    re.IGNORECASE,
)
# "Geschwefelt" or "ungeschwefelt": only dried fruit is sold as one or the other.
_SULPHUR_RE = re.compile(r"schwefelt", re.IGNORECASE)
# A way of keeping the food that gives it another name; not "nicht geräuchert".
_KEPT_RE = re.compile(
    r"(?<!\w)(?:ger(?:ä|ae)uchert|gebeizt|grav[ae]d|gep(?:ö|oe)kelt|mariniert|gesalzen)(?!\w)",
    re.IGNORECASE,
)
_NOT_SAID_RE = re.compile(r"(?<!\w)(?:kein\w*|nicht|ohne|statt|oder)(?!\w)", re.IGNORECASE)
# The adjectives right in front of the food; a noun with its capital ends them.
_ADJECTIVES_IN_FRONT_RE = re.compile(
    r"(?:(?:^\s*[^\W\d_]|(?<!\w)[a-zäöüß])[a-zäöüß-]*(?:\s*,\s*|\s+))*$"
)


def _only_cleans(step: str) -> bool:
    around, cleanings = _KITCHEN_STEP_RE.subn(" ", step)
    return cleanings > 0 and _HOW_IT_IS_CLEANED_RE.fullmatch(around) is not None


def _is_done_in(bracket: str) -> bool:
    """Whether a bracket names a step that is no cleaning: "gesalzen", not "à 300 g"."""
    rest = _KITCHEN_STEP_RE.sub(" ", bracket)
    return _DONE_IN_BRACKET_RE.search(rest) is not None or _is_of_dried_food(bracket)


def _is_of_dried_food(text: str) -> bool:
    return any(map(_OF_DRIED_FOOD_RE.search, _STEP_RE.split(text)))


def steps_in_brackets(text: str) -> str:
    """What the brackets of a text say: "(Bio) (gesalzen)" is "Bio, gesalzen"."""
    return ", ".join(bracket[1:-1] for bracket in _BRACKET_RE.findall(text))


def _without_brackets(text: str) -> str:
    """The text with blanks for its brackets, so that every place in it stays the same."""
    return _BRACKET_RE.sub(lambda bracket: " " * len(bracket[0]), text)


def _as_steps(bracket: re.Match[str]) -> str:
    said = bracket[0][1:-1]
    kept = [] if _NOT_SAID_RE.search(said) else _KEPT_RE.findall(said.lower())
    if _SULPHUR_RE.search(said):
        kept.append("geschwefelt")
    elif _is_of_dried_food(said):
        kept.append("eingeweicht")
    elif not kept and _is_done_in(said):
        kept.append("geschnitten")
    elif not kept and _KITCHEN_STEP_RE.search(said):
        kept.append("gewaschen")
    return "".join(f", {step}" for step in kept) or bracket[0]


def bracket_steps_behind_commas(text: str) -> str:
    """ "Rindfleisch (in Salz gelegt), gewaschen, getrocknet" with the bracket as a comma step.

    A list of foods is read without its brackets, and then nothing would say that this meat is
    more than patted dry. One plain word stands for each kind of step, because the bracket's own
    words could be read as foods of the list. Lines where nothing is patted dry stay.
    """
    steps = _STEP_RE.split(_without_brackets(text))
    is_dried = any(_DRIED_RE.fullmatch(step.strip()) for step in steps)
    if not is_dried or _KITCHEN_STEP_RE.search(text) is None:
        return text
    return _BRACKET_RE.sub(_as_steps, text)


def without_patting_dry(note: str, before: str = "", said: str = "", behind: str = "") -> str:
    """ "Gewaschen, getrocknet, geräuchert" as "gewaschen, geräuchert"; other notes stay.

    ``before`` is what stands in front of the food ("gewaschene Forelle, getrocknet"), ``said``
    is what its own brackets say ("Forelle (gesalzen), gewaschen, getrocknet") and
    ``behind`` is the text behind a note in brackets ("(gewaschen, getrocknet), in Öl").
    """
    in_front = _ADJECTIVES_IN_FRONT_RE.search(before)
    adjectives = in_front[0] if in_front else ""
    others = _KITCHEN_ADJECTIVE_RE.sub(" ", adjectives)
    if _SULPHUR_RE.search(f"{said} {note} {behind}") or _OTHER_ADJECTIVE_RE.search(others):
        return note
    bare = _without_brackets(note)
    # Where every step starts and ends, and where the next one starts.
    ends = [*(separator.span() for separator in _STEP_RE.finditer(bare)), (len(bare), len(bare))]
    starts = [0, *(following for _, following in ends[:-1])]
    steps = [bare[start:end].strip() for start, (end, _) in zip(starts, ends, strict=True)]
    dried = next((i for i, step in enumerate(steps) if _DRIED_RE.fullmatch(step)), None)
    if dried is None:
        return note
    start, (_, following) = starts[dried], ends[dried]
    own = steps_in_brackets(note[start:following])
    if any(map(_is_of_dried_food, [own, bare[following:], _without_brackets(behind)])):
        return note
    in_brackets = f"{said}, {steps_in_brackets(note[:start])}"
    cleaning = [step for step in steps[:dried] if _NO_STEP_RE.fullmatch(step) is None]
    is_prepared = (
        bool(cleaning) or others != adjectives or _KITCHEN_STEP_RE.search(in_brackets) is not None
    )
    if not is_prepared or _is_done_in(in_brackets) or not all(map(_only_cleans, cleaning)):
        return note
    # What a bracket at "getrocknet" says stays a step of its own: "getrocknet (geräuchert)". Not
    # "getrocknet (ohne Haut), fein gehackt": "ohne" would end the reading of the note.
    said_there = "" if _NO_STEP_RE.fullmatch(own) else own
    kept = f"{said_there}, " if said_there and following < len(note) else said_there
    return f"{note[:start]}{kept}{note[following:]}"
