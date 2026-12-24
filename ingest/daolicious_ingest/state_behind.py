"""A state behind the comma belongs to a food in front of it: "Kartoffeln und Forelle, geräuchert".

The comma rule drops what stands behind the first comma. For a line of one word the state is read
before (``form_in_front``); with more words in front ("Wilder Lachs", "Forelle mit Kopf",
"Kartoffeln und Forelle") it was lost, and the smoked fish rated like the fresh one.
"""

import re

from daolicious_ingest.bracket_forms import kept_name

_COMMA_RE = re.compile(r",(?![^(\[]*[)\]])")
_BRACKET_RE = re.compile(r"\([^()]*\)|\[[^\[\]]*\]")
_WORD_RE = re.compile(r"(?<![\w-])[^\W\d_][\w-]*")
# Words that open what the dish does without or what the food is for: nothing is said of it.
_NOT_IN_THE_DISH_RE = re.compile(
    r"(?<![\w-])(?:ohne|statt|anstatt|anstelle|f(?:ü|ue)r|zum?|zur)(?:\s+[\w-]+)?\s+$",
    re.IGNORECASE,
)
_CHOICE_RE = re.compile(r"(?<!\w)(?:oder|bzw\.?|beziehungsweise)(?!\w)|/", re.IGNORECASE)
# Smoke and a cure are said of every fish and meat of a line, whatever is named last ("Lachs mit
# Dill, gebeizt", "Forelle und Lachs, geräuchert"): one read too strictly is the safer mistake.
# Salt, drying and a marinade are said of the food right in front of the comma.
_CURED_RE = re.compile(r"ger(?:ä|ae)uchert|gebeizt|grav[ae]d", re.IGNORECASE)
_PART = r"(?:haut|kopf|knochen|gr(?:ä|ae)ten?|schwanz|schwarte|fettrand)"
_SAME_FOOD_RE = re.compile(
    rf"(?:\s+(?:(?:mit|ohne)\s+{_PART}"
    r"|(?:aus|vom|von)\s+(?:dem\s+|der\s+)?[\w-]+|in\s+[\w-]+|(?:am|im)\s+[\w-]+))*\s*",
    re.IGNORECASE,
)
# Pickled vegetables have rules of their own (``pickled_lines``).
_PICKLED_RE = re.compile(r"eingelegt", re.IGNORECASE)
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
    if comma is None or _OF_THE_NEXT_RE.search(text, comma.end()):
        return text
    note = _WITHOUT_PART_RE.sub("", text[comma.end() :].strip())
    # Brackets keep their length, so that the places in the line stay the same.
    front = _BRACKET_RE.sub(lambda bracket: " " * len(bracket[0]), text[: comma.start()])
    if _CHOICE_RE.search(front):
        return text
    is_cured = _CURED_RE.search(note) is not None
    if not is_cured and _PICKLED_RE.search(note):
        return text
    # From the back, so that a longer name moves no word that is still to be read.
    for word in reversed(list(_WORD_RE.finditer(front))):
        before = front[: word.start()]
        is_meant = is_cured or _SAME_FOOD_RE.fullmatch(front, word.end())
        if not is_meant or _NOT_IN_THE_DISH_RE.search(before):
            continue
        if named := kept_name(word[0], note, before, ""):
            text = f"{text[: word.start()]}{named}{text[word.end() :]}"
            if not is_cured:
                break
    return text
