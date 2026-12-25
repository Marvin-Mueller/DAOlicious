"""A state behind the comma belongs to a food in front of it: "Kartoffeln und Forelle, geräuchert".

The comma rule drops what stands behind the first comma. For a line of one word the state is read
before (``form_in_front``); with more words in front ("Wilder Lachs", "Forelle mit Kopf",
"Kartoffeln und Forelle") it was lost, and the smoked fish rated like the fresh one.
"""

import re

from daolicious_ingest.bracket_forms import is_plant_version, kept_name
from daolicious_ingest.patted_dry import steps_in_brackets

_COMMA_RE = re.compile(r",(?![^(\[]*[)\]])")
_BRACKET_RE = re.compile(r"\([^()]*\)|\[[^\[\]]*\]")
_WORD_RE = re.compile(r"(?<![\w-])[^\W\d_][\w-]*")
_PART = r"(?:haut|kopf|knochen|gr(?:ä|ae)ten?|schwanz|schwarte|fettrand)"
_MEAT_OR_FISH = r"[\w-]*(?:fleisch|fisch|gefl(?:ü|ue)gel|wild)"
# Words that may stand between the opening word and the food: "statt von frischem Lachs".
_BETWEEN = r"(?:\s+(?!(?:und|sowie|mit|in|auf|zu|dazu|dann|plus)(?!\w))[^\W\d_][\w-]*)"
_AND = r"\s+(?:und|sowie)(?!\w)"
# Words that open what the dish does without or what the food is for: nothing is said of it. The
# rating leaves out both foods of "ohne Ei und Lachs" too, but behind "für" only another meat or
# fish belongs together with this one ("Gewürz für Fleisch und Fisch").
_NOT_IN_THE_DISH_RE = re.compile(
    rf"(?<![\w-])(?:(?:(?:ohne|(?:an)?statt|anstelle|kein\w*)(?!\s+{_PART}{_AND})(?:{_BETWEEN}+{_AND})*"
    rf"|f(?:ü|ue)r(?:{_BETWEEN}*\s+{_MEAT_OR_FISH}{_AND})*){_BETWEEN}{{0,3}}|(?:zum?|zur){_BETWEEN}?)\s+$",
    re.IGNORECASE,
)
# "Tofu Typ Lachs", "Tofu nach Art Lachs": named after the fish, not made of it.
_NAMED_AFTER_RE = re.compile(r"(?<![\w-])(?:typ|art|wie)\s+$", re.IGNORECASE)
# "Lachs aus Karotten", "Lachs auf Sojabasis".
_MADE_OF_PLANTS_RE = re.compile(
    r"\s+(?:aus\s+(?:[\w-]+\s+)?|(?=auf\s+[\w-]*basis(?!\w))auf\s+)"
    r"(?:tofu|seitan|tempeh|soja|karotten?|m(?:ö|oe)hren?|r(?:ü|ue)e?bli|erbsen?|weizen|lupinen?"
    r"|jackfruit|kohlrabi|auberginen?|(?:wasser)?melonen?|papayas?|pflanzen)"
    r"(?:-?(?:proteine?n?|eiwei(?:ß|ss)|basis))?(?!\w)",
    re.IGNORECASE,
)
# Ham, bacon and meat as such, listed with a name in front ("Parma Schinken", "Bündner Fleisch"):
# a word in between would hide the listed name, and those are cured or air-dried anyway.
_NAMED_CURED_RE = re.compile(r"schinken|speck|fleisch", re.IGNORECASE)
_NAME_IN_FRONT_RE = re.compile(
    r"(?<![\w-])(?!(?:und|sowie|mit|in|an|auf|zu|vo[mn]|plus|scheiben?|tranchen?|st(?:ü|ue)cke?)\s)"
    r"[^\W\d_][\w-]*\s+$",
    re.IGNORECASE,
)
# "Getrocknete Feige, luftgetrocknet" says it already.
_KEPT_IN_FRONT_RE = re.compile(
    r"(?:ger(?:ä|ae)uchert|gebeizt|getrocknet|ged(?:ö|oe)rrt|gesalzen|gep(?:ö|oe)kelt)e[rsnm]?\s+$",
    re.IGNORECASE,
)
# "1/2 Zitrone" is an amount, no choice.
_CHOICE_RE = re.compile(
    r"(?<!\w)(?:oder|bzw\.?|beziehungsweise)(?!\w)|(?<!\d)/|/(?!\d)", re.IGNORECASE
)
# Smoke and a cure are said of every fish and meat of a line, whatever is named last ("Lachs mit
# Dill, gebeizt", "Forelle und Lachs, geräuchert"): one read too strictly is the safer mistake.
# Salt, drying and a marinade are said of the food right in front of the comma.
_CURED_RE = re.compile(r"ger(?:ä|ae)uchert|gebeizt|grav[ae]d", re.IGNORECASE)
_COOKED_ON = (
    r"(?:holzkohle|(?:back|holz)?ofen|(?:holzkohle|elektro|kugel|tisch)?grill|(?:back)?blech"
    r"|rost|smoker|spie(?:ß|ss)|(?:grill)?pfanne|wok|topf|dampf|sud)"
)
_CUTS = r"(?:st(?:ü|ue)cke?n?|scheiben|streifen|w(?:ü|ue)rfeln?|tranchen|filets)"
# Where the fish is from and how it is cut, not what it is cooked in ("in Butter", "vom Grill").
_SAME_FOOD_RE = re.compile(
    rf"(?:\s+(?:(?:mit|ohne)\s+{_PART}(?!\w)|in\s+{_CUTS}(?!\w)"
    rf"|(?:aus|vom|von)\s+(?:(?:dem|der)\s+)?(?!(?:dem|der|{_COOKED_ON})(?!\w))[\w-]+"
    r"|(?:am|im)\s+(?:st(?:ü|ue)ck|ganzen)(?!\w)))*\s*",
    re.IGNORECASE,
)
# Pickled vegetables have rules of their own (``pickled_lines``); food that is dried first
# ("gewaschen, getrocknet und in Öl eingelegt") is none.
_PICKLED_RE = re.compile(r"(?:(?!getrocknet|ged(?:ö|oe)rrt).)*eingelegt", re.IGNORECASE)
# "ohne" would open what the dish does without, which ends the reading of a note.
_WITHOUT_PART_RE = re.compile(rf"ohne\s+{_PART}(?!\w)\s*(?:,|und\b)?\s*", re.IGNORECASE)
# "Wilder Lachs, geräucherte Forelle": inflected in front of a noun, the state is said of that one.
_OF_THE_NEXT_RE = re.compile(
    r"(?:ger(?:ä|ae)uchert|gebeizt|getrocknet|ged(?:ö|oe)rrt|gesalzen|mariniert|gep(?:ö|oe)kelt)"
    r"e[rsnm]?\s+(?!(?:und|oder|in|im|am|mit|ohne|aus|vom?|von)\b)[^\W\d_]",
    re.IGNORECASE,
)


def state_to_its_food(text: str) -> str:
    """ "Kartoffeln und Forelle, geräuchert" as "Kartoffeln und Räucherforelle, geräuchert".

    A choice ("Reis oder Lachs, geräuchert") is read by ``kept_choice``, food by food.
    """
    comma = _COMMA_RE.search(text)
    if comma is None:
        return text
    of_the_next = _OF_THE_NEXT_RE.search(text, comma.end())
    note = text[comma.end() : of_the_next.start() if of_the_next else len(text)]
    note = _WITHOUT_PART_RE.sub("", note.strip())
    # Brackets keep their length, so that the places in the line stay the same.
    front = _BRACKET_RE.sub(lambda bracket: " " * len(bracket[0]), text[: comma.start()])
    if _CHOICE_RE.search(front):
        return text
    is_cured = _CURED_RE.search(note) is not None
    if not is_cured and _PICKLED_RE.match(note):
        return text
    # From the back, so that a longer name moves no word that is still to be read.
    for word in reversed(list(_WORD_RE.finditer(front))):
        before = front[: word.start()]
        same_food = _SAME_FOOD_RE.match(front, word.end())
        own_end = same_food.end() if same_food else word.end()
        is_meant = is_cured or own_end == len(front)
        if not is_meant or _NOT_IN_THE_DISH_RE.search(before) or _KEPT_IN_FRONT_RE.search(before):
            continue
        if _NAMED_AFTER_RE.search(before) or _MADE_OF_PLANTS_RE.match(front, word.end()):
            continue
        if _NAMED_CURED_RE.fullmatch(word[0]) and _NAME_IN_FRONT_RE.search(before):
            continue
        own = _BRACKET_RE.findall(text[word.end() : own_end])
        if any(is_plant_version(bracket[1:-1]) for bracket in own):
            continue
        said = steps_in_brackets(text[word.end() : own_end])
        if named := kept_name(word[0], note, before, text[word.end() : comma.start()], said):
            text = f"{text[: word.start()]}{named}{text[word.end() :]}"
            if not is_cured:
                break
    return text
