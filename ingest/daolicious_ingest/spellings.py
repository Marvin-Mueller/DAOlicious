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
# depends on the noun's gender and number, so only listed pairs are rewritten; other foods keep
# the plain comma rule.
_FORM_AFTER_RE = re.compile(
    r"^([^\W\d_][\w-]*)\s*,\s*(?:"
    # "frisch mariniert" is fresh fish the cook marinates, "frisch gebeizt" is still cured.
    r"(?:(?:kalt|hei(?:ß|ss)|sauer|luft|haus|selbst|frisch|mild|leicht)[-\s]*)*"
    r"(?P<cured>ger(?:ä|ae)uchert|gebeizt|grav[ae]d)"
    r"|(?:(?:kalt|hei(?:ß|ss)|sauer|luft)[-\s]*)?"
    r"(?P<kept>getrocknet|ged(?:ö|oe)rrt|eingelegt|gesalzen|gep(?:ö|oe)kelt|mariniert)"
    r")(?:e|er|es|en)?(?=[\s,;]|$)",
    re.IGNORECASE,
)


_FISH_CUTS = ("", "filet", "filets", "seite", "seiten", "scheiben", "rücken")


def _fish(names: tuple[str, ...], entry: str) -> dict[str, str]:
    """The fish, its plural and its cuts under one entry."""
    return {f"{name}{cut}": entry for name in names for cut in _FISH_CUTS}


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
    "gebeizt": {
        **_fish(("lachs",), "gebeizter lachs"),
        **_fish(("wildlachs",), "gebeizter wildlachs"),
        **_fish(("forelle", "forellen"), "gebeizte forelle"),
        **_fish(("lachsforelle", "lachsforellen"), "gebeizte lachsforelle"),
        **_fish(("saibling", "saiblings", "saiblinge"), "gebeizter saibling"),
        **_fish(("zander",), "gebeizter zander"),
        **_fish(("felchen",), "gebeizte felchen"),
        **_fish(("makrele", "makrelen"), "gebeizte makrele"),
        **_fish(("heilbutt",), "gebeizter heilbutt"),
        **_fish(("kabeljau",), "gebeizter kabeljau"),
        **_fish(("dorsch",), "gebeizter dorsch"),
        **_fish(("thunfisch",), "gebeizter thunfisch"),
        **_fish(("wolfsbarsch",), "gebeizter wolfsbarsch"),
        **_fish(("fisch",), "gebeizter fisch"),
    },
    "gesalzen": {"fisch": "gesalzene fische"},
    "gepökelt": {"fleisch": "gepökeltes fleisch"},
    "mariniert": {"fisch": "marinierte fische", "fleisch": "mariniertes fleisch"},
}
_FORMS["graved"] = _FORMS["gravad"] = _FORMS["gebeizt"]
_FORMS["gedörrt"] = _FORMS["getrocknet"]
_FORM_SPELLINGS = {"geraeuchert": "geräuchert", "gedoerrt": "gedörrt", "gepoekelt": "gepökelt"}


def form_in_front(text: str) -> str:
    """Name a listed food by its preserved form ("Lachs, geräuchert" -> "räucherlachs").

    Anything after the method ("getrocknet, in Öl") goes, as the comma rule would drop it.
    """
    match = _FORM_AFTER_RE.match(text)
    if match is None:
        return text
    method = (match["cured"] or match["kept"]).lower()
    food = match.group(1).lower()
    return _FORMS[_FORM_SPELLINGS.get(method, method)].get(food, text)


def colour_in_front(text: str) -> str:
    """Move an inflected colour from after the noun in front of it ("weißer Pfeffer")."""
    return _COLOUR_AFTER_RE.sub(r"\2 \1", text)


# Names after normalize(): "Gravlax-Senf-Dill-Sauce", "Graved Lachsgewürz". What goes with cured
# fish holds none of it, the same rule as CuredFishSauces.cs has for the rating.
_CURED_FISH = r"(?:grav(?:ed|ad)? ?(?:lachs|lax)|beizlachs)"
_CURED_FISH_SAUCE = (
    rf"\b{_CURED_FISH}(?: ?(?:honig|senf|dill))* ?"
    r"(?:(?P<sauce>saucen?|sossen?|dressings?)|gewuerz(?:e|mischung(?:en)?|zubereitung)?|beize)\b"
)
_CURED_FISH_SAUCE_RE = re.compile(_CURED_FISH_SAUCE)
# Behind another food neither the fish nor its sauce says what is bought.
_BESIDE_A_FOOD_RE = re.compile(
    rf"(?<=\w) (?:(?:fuer|zum?) (?:(?:den|einen) )?{_CURED_FISH}"
    rf"|(?:mit|in)(?: \w+)? {_CURED_FISH_SAUCE})$"
)


def fold_cured_fish_sauce(name: str) -> str:
    """The sauce or spice mix named after cured fish as "gravlaxsauce" or "gewuerz"; "dill fuer
    gravlax" and "lachs mit gravlaxsauce" keep only the food in front. ``name`` is normalized."""
    food = _BESIDE_A_FOOD_RE.sub("", name)
    return _CURED_FISH_SAUCE_RE.sub(lambda m: "gravlaxsauce" if m["sauce"] else "gewuerz", food)


def fold_spelling(name: str) -> str:
    """Fold a known spelling at the start of ``name``; the rest of the name stays.

    Prefix folds, so "nori blätter geröstet" keeps its tail and still meets the alias.
    """
    for pattern, canonical in _SPELLINGS:
        if pattern.match(name):
            return pattern.sub(canonical, name, count=1)
    return name
