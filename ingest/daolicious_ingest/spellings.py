"""Spellings of one food folded onto the form the knowledge base knows."""

import re

# Every spelling shares its alias and swaps: "Nori-Blätter" and "Nori Blätter" are
# "noriblätter", the cabbage "Pack Choi" is "pak choi". Swiss
# names count as spellings too: "Gschwellti" are potatoes boiled in their skin, "Cervelas" the
# sausage "Cervelat". "Klementinen" only lose their plural: folded onto the C spelling, they
# would no longer match a title ("Klementinenkuchen") or a person's own word.
_SPELLINGS: list[tuple[re.Pattern[str], str]] = [
    (re.compile(r"^nori[-\s]*bl(?:ä|ae)tter\b"), "noriblätter"),
    (re.compile(r"^nori[-\s]*blatt\b"), "noriblatt"),
    (re.compile(r"^klementinen$"), "klementine"),
    (re.compile(r"^pa(?:c?ks?)[-\s]*cho[iy]\b"), "pak choi"),
    (re.compile(r"^cervelas?\b"), "cervelat"),
    (re.compile(r"^gschwellti\b"), "kartoffel"),
    (re.compile(r"^vanille[-\s]+extrakt\b"), "vanilleextrakt"),
]

# A colour written after a one-word noun, inflected to fit it: "Pfeffer, weißer". White and
# black pepper are different entries, so the colour moves in front instead of being dropped.
_COLOUR_AFTER_RE = re.compile(
    r"^([^\W\d_][\w-]*)\s*,\s*((?:wei(?:ß|ss)|schwarz|bunt|gr(?:ü|ue)n|rot)er)(?=\s*(?:,|$))",
    re.IGNORECASE,
)


# A preserving method written after a one-word food: "Lachs, geräuchert", "Tomaten, getrocknet".
# Smoked, dried, pickled, salted or cured food is another entry on the histamine list than the
# fresh one, so the line keeps its form instead of losing the comma part. The entry's wording
# depends on the noun's gender and number, so only listed pairs and the meats of _MEAT_RE are
# rewritten; other foods keep the plain comma rule. Minced meat is an entry too.
_FORM_AFTER_RE = re.compile(
    r"^([^\W\d_][\w-]*)\s*,\s*(?:(?:kalt|hei(?:ß|ss)|sauer|luft)[-\s]*|(?:fein|grob|frisch)\s+)?"
    r"(ger(?:ä|ae)uchert|getrocknet|ged(?:ö|oe)rrt|eingelegt|gesalzen|gep(?:ö|oe)kelt|mariniert"
    r"|gehackt|gemahlen)(?:e|er|es|en)?(?=[\s,;]|$)",
    re.IGNORECASE,
)


# Meat by its animal or cut: "Kokosfleisch" and "Krebsfleisch" end the same way and are none.
_MEAT_RE = re.compile(
    r"(?:bio-?)?(?:(?:jung)?rind(?:er|s)?|kalb|kalbs|schwein(?:e|s)?|(?:milch)?lamm|hammel|schaf|ziegen|zicklein|pferde?"
    r"|wild|hirsch|reh|wildschwein|gefl(?:ü|ue)gel|h(?:ä|ae)hnchen|h(?:ü|ue)hner|huhn|poulet|puten|pute|truthahn|truten"
    r"|enten|g(?:ä|ae)nse|kaninchen|hack|suppen|sied|gulasch|braten|schmor)?-?fleisch"
)


def _fish(names: tuple[str, ...], entry: str) -> dict[str, str]:
    """The fish, its plural and its fillets under one entry."""
    return {f"{name}{cut}": entry for name in names for cut in ("", "filet", "filets")}


#: Preserving method -> food as written (lower case) -> the name the knowledge base lists.
_FORMS: dict[str, dict[str, str]] = {
    "geräuchert": {
        **_fish(("lachs",), "räucherlachs"),
        **_fish(("forelle", "forellen"), "räucherforelle"),
        **_fish(("makrele", "makrelen"), "makrelenfilet geräuchert"),
        "fisch": "räucherfisch",
        "speck": "räucherspeck",
        "fleisch": "räucherfleisch",
    },
    "getrocknet": {
        "tomate": "getrocknete tomate",
        "tomaten": "getrocknete tomaten",
        "feige": "getrocknete feige",
        "feigen": "getrocknete feigen",
        "dattel": "datteln getrocknet",
        "datteln": "datteln getrocknet",
        "pflaume": "dörrpflaume",
        "pflaumen": "dörrpflaumen",
        "zwetschge": "dörrzwetschge",
        "zwetschgen": "dörrzwetschgen",
        "basilikum": "getrocknetes basilikum",
        "fleisch": "getrocknetes fleisch",
        "fisch": "getrocknete fische",
        "schinken": "luftgetrockneter schinken",
    },
    "eingelegt": {
        "gemüse": "eingelegtes gemüse",
        "gurke": "essiggurke",
        "gurken": "essiggurken",
    },
    "gesalzen": {"fisch": "gesalzene fische"},
    "gepökelt": {"fleisch": "gepökeltes fleisch"},
    "mariniert": {"fisch": "marinierte fische", "fleisch": "mariniertes fleisch"},
}
_FORMS["gedörrt"] = _FORMS["getrocknet"]
_FORM_SPELLINGS = {"geraeuchert": "geräuchert", "gedoerrt": "gedörrt", "gepoekelt": "gepökelt"}


def form_in_front(text: str) -> str:
    """Name a listed food by its preserved form ("Lachs, geräuchert" -> "räucherlachs").

    Anything after the method ("getrocknet, in Öl") goes, as the comma rule would drop it.
    """
    match = _FORM_AFTER_RE.match(text)
    if match is None:
        return text
    method = match.group(2).lower()
    method = _FORM_SPELLINGS.get(method, method)
    food = match.group(1).lower()
    # Salt behind a meat is seasoning ("Rindfleisch, gesalzen und gepfeffert"), no curing.
    if method != "gesalzen" and _MEAT_RE.fullmatch(food):
        return _FORMS.get(method, {}).get(food, f"{method}es {food}")
    return _FORMS.get(method, {}).get(food, text)


def colour_in_front(text: str) -> str:
    """Move an inflected colour from after the noun in front of it ("weißer Pfeffer")."""
    return _COLOUR_AFTER_RE.sub(r"\2 \1", text)


def fold_spelling(name: str) -> str:
    """Fold a known spelling at the start of ``name``; the rest of the name stays.

    Prefix folds, so "nori blätter geröstet" keeps its tail and still meets the alias.
    """
    for pattern, canonical in _SPELLINGS:
        if pattern.match(name):
            return pattern.sub(canonical, name, count=1)
    return name
