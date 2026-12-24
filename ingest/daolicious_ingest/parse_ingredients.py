"""parse_ingredients.py -- Parse a German recipe ingredient line.

Converts a raw German ingredient line like:
    "1 Dose Tomaten (gewuerfelt)"

into a ``ParsedIngredient`` with four fields:
    amount (float | None), unit (str | None), name (str), raw (str)

Rules
-----
- Amounts may be integers, decimals (dot or comma), or vulgar fractions (1/2 1/4 3/4).
- Units are normalised to lowercase (g, kg, ml, l, el, tl, dose, prise, ...).
- Canonical name = lowercase, trimmed; parenthetical text and comma qualifiers (", gehackt")
  removed unless a listed preserved form ("Lachs, geräuchert"); brands removed; Umlauts kept.
- ``raw`` always mirrors the original input, unmodified.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, replace
from functools import lru_cache
from itertools import chain

from daolicious_ingest.amount_and_unit import UNIT_RE, strip_leading_noise, take_amount
from daolicious_ingest.beer_names import beer_written_out
from daolicious_ingest.bracket_forms import forms_out_of_brackets
from daolicious_ingest.brand_words import drop_brands
from daolicious_ingest.comma_lists import (
    alternative_mark,
    alternative_name,
    listed_foods,
)
from daolicious_ingest.either_or import join_choice, names_one_food
from daolicious_ingest.ice_cream import flavoured_ice
from daolicious_ingest.joining_words import joined_with_und
from daolicious_ingest.lactose_free_notes import (
    mark_lactose_free,
)
from daolicious_ingest.left_out_words import with_left_out, without_bare_numbers
from daolicious_ingest.line_amount import of_each
from daolicious_ingest.pickled_lines import name_of_pickled_line, with_foods_left_out
from daolicious_ingest.pickled_vegetables import (
    joined_with_and,
    offers_another_medium,
    pickles_only_the_choice,
)
from daolicious_ingest.prepared_states import drop_trailing_state
from daolicious_ingest.spellings import colour_in_front, fold_spelling, form_in_front
from daolicious_ingest.suspended_compounds import write_out, write_out_colours

# The first word behind the amount, with more behind it: a unit in lower case ("1 dose thunfisch").
_FIRST_WORD_RE = re.compile(r"(?P<front>[^a-zA-ZäöüßÄÖÜ]*)(?P<word>[a-zäöüß]{3,})(?=\s+\S)")

# Cleanup patterns applied to the ingredient name
_INNER_PARENS_RE = re.compile(r"\([^()]*\)")
_COMMA_QUAL_RE = re.compile(r",.*$")  # remove ", gehackt" etc.
# A bracketed alternative: "Rahm (oder Milch)", "Zitrone (oder 2 Limetten)", "Rahm (bzw.
# Milch)", "Rahm (alternativ Milch)".
_BRACKET_OR_RE = re.compile(
    r"\(\s*(?:oder|bzw\.?|beziehungsweise|alternativ)\s+([^()]+?)\s*\)", re.IGNORECASE
)
_OR_RE = re.compile(r"\s+oder\s+", re.IGNORECASE)
_JOINED_RE = re.compile(r"\s+(?:und|&)\s+(?![^()]*\))", re.IGNORECASE)
# A plural ending after a slash ("Zehe/n", "Dose/n", "Ei/er", "Zweig/e") is no alternative.
_PLURAL_SLASH_RE = re.compile(r"(?<=[a-zäöüß])/(?:n|en|e|er|s|se|r)(?![a-zäöüß])")
# A choice written with a slash or "bzw." between foods: "Rahm/Milch", "Rahm bzw. Milch".
_CHOICE_SPLIT_RE = re.compile(r"\s*/\s*|\s+(?:bzw\.?|beziehungsweise)\s+", re.IGNORECASE)
# A capitalised word: a German noun, so the part names a food, not only an adjective
# ("rote/gelbe Paprika" is one food in two colours and stays as it is).
_NOUN_RE_START = re.compile(r"(?:^|[\s-])[A-ZÄÖÜ]")
_NACH_RE = re.compile(r"\s+nach\s+\w+.*$", re.IGNORECASE)  # "nach Belieben" etc.
# "zum Garnieren", "zur Deko", "zum Bestreuen", etc. at end of string
_PURPOSE_QUALIFIER_RE = re.compile(r"\s+zu[mr]\s+\w+.*$", re.IGNORECASE)
# "für die Form", "für das Blech", "fürs Topping" etc. at end of string
_FOR_QUALIFIER_RE = re.compile(r"\s+f(?:ü|ue)r(?:s|\s+(?:die|den|das|dem))\s+\w+.*$", re.IGNORECASE)
# How the piece is cut, skinned or served, at the end: "Bratspeck in Tranchen",
# "Eglifilets ohne Haut", also as the second choice ("im Stück oder in Tranchen"),
# "Bundzwiebel mit dem Grün", "Pfeffer aus der Mühle"
_CUT_QUALIFIER_RE = re.compile(
    r"\s+(?:(?:oder\s+)?in\s+(?:tranchen|scheiben|w(?:ü|ue)rfel\w*|st(?:ü|ue)cken)"
    r"|(?:(?:mit|ohne)\s+oder\s+)?(?:mit|ohne)\s+haut"
    r"|mit\s+dem\s+gr(?:ü|ue)n|aus\s+der\s+m(?:ü|ue)hle)$",
    re.IGNORECASE,
)
# A first comma part of lower-case adjectives only, before a noun: "gesalzene, geröstete Pistazien"
_ADJECTIVE_RE = re.compile(r"[a-zäöüß]+(?:e|en|er|es|em)")  # one word, fullmatch
_NOUN_RE = re.compile(r"[A-ZÄÖÜ]")

# --- Plural -> Singular normalization ----------------------------------------
# Curated map for domain-relevant German plural forms.
# Explicit entries only -- no heuristics, to avoid false matches.
# Keys: lowercase plural form -> Value: lowercase singular form (SIGHI canonical).
_PLURAL_TO_SINGULAR: dict[str, str] = {
    # Vegetables (data strings kept in German as domain data)
    "tomaten": "tomate",
    "zwiebeln": "zwiebel",
    "kartoffeln": "kartoffel",
    "karotten": "karotte",
    "möhren": "möhre",
    "auberginen": "aubergine",
    "erbsen": "erbse",
    "bohnen": "bohne",
    "oliven": "olive",
    "pilze": "pilz",
    "champignons": "champignon",
    "steinpilze": "steinpilz",
    "morcheln": "morchel",
    "essiggurken": "essiggurke",
    "gewürzgurken": "gewürzgurke",
    "cornichons": "cornichon",
    "salzgurken": "salzgurke",
    "senfgurken": "senfgurke",
    # Fruits / nuts
    "erdbeeren": "erdbeere",
    "bananen": "banane",
    "äpfel": "apfel",
    "birnen": "birne",
    "kirschen": "kirsche",
    "pflaumen": "pflaume",
    "aprikosen": "aprikose",
    "pfirsiche": "pfirsich",
    "orangen": "orange",
    "mandarinen": "mandarine",
    "clementinen": "clementine",
    "kiwis": "kiwi",
    "zitronen": "zitrone",
    "himbeeren": "himbeere",
    "heidelbeeren": "heidelbeere",
    "brombeeren": "brombeere",
    "johannisbeeren": "johannisbeere",
    "walnüsse": "walnuss",
    "haselnüsse": "haselnuss",
    "cashewnüsse": "cashewnuss",
    "mandeln": "mandel",
    "erdnüsse": "erdnuss",
    "nüsse": "nuss",
    # Animal products
    "eier": "ei",
    "garnelen": "garnele",
    "crevetten": "crevette",
    "sardinen": "sardine",
    "sardellen": "sardelle",
    "shrimps": "shrimp",
    "muscheln": "muschel",
    "krabben": "krabbe",
    # Legumes / grains
    "linsen": "linse",
    "kichererbsen": "kichererbse",
    # Spices / herbs
    "gewürze": "gewürz",
    # Miscellaneous
    "konserven": "konserve",
}


# --- Data type ---------------------------------------------------------------


@dataclass(frozen=True)
class ParsedIngredient:
    """Result of parsing one raw ingredient line.

    Attributes
    ----------
    amount: Numeric quantity, or ``None`` if not specified.
    unit:   Normalised unit string (lowercase), or ``None`` if absent.
    name:   Canonical ingredient name: lowercase, trimmed, qualifiers removed.
    raw:    The original unmodified input line.
    """

    amount: float | None
    unit: str | None
    name: str
    raw: str


# --- Public API --------------------------------------------------------------


def parse_ingredient(line: str) -> ParsedIngredient:
    """Parse a German recipe ingredient line into its components.

    Parameters
    ----------
    line:
        Raw ingredient line as it appears in the recipe, e.g. "200 g Creme fraiche".

    Returns
    -------
    ParsedIngredient
        Structured representation. ``raw`` always equals the original ``line``.
    """
    # Only the whole line tells a beer from an adjective, so its pieces are read without this.
    return replace(_parse(beer_written_out(line)), raw=line)


# --- Helpers -----------------------------------------------------------------


def _parse(line: str) -> ParsedIngredient:
    remainder = strip_leading_noise(_PLURAL_SLASH_RE.sub("", line.strip()))

    # 1. Amount and unit in front of the name, then the joining words and shared word parts.
    counted = remainder
    amount, unit, remainder = take_amount(counted)
    written = remainder
    joined = joined_with_und(written)
    remainder = forms_out_of_brackets(write_out_colours(write_out(joined)))

    # 2. Canonicalise the ingredient name; a bracketed alternative "(oder B)" joins it
    # as "A oder B", the same line the knowledge base splits for "A oder B" (#499), and
    # so does a choice written "A/B" or "A bzw. B".
    name = flavoured_ice(_canonicalise(remainder), remainder)
    # Its commas are read in one place, whatever joins the last food.
    listed = _listed(written)
    # On a rewritten line each food can have a bracket of its own: "Butter (oder Öl) + Wasser".
    # A line left as it is was rated by its whole text when it offers several choices.
    # Naming only those the parser can read would hide the others: "Öl (oder Fett oder ein
    # kleines Stück Butter)".
    if joined != written and _JOINED_RE.search(name):
        per_food = map(_bracket_alternatives, _JOINED_RE.split(remainder))
        alternative = " oder ".join(chain.from_iterable(per_food))
    else:
        alternative = _bracket_alternative(remainder) or ""
    pickled = _pickled_line(written)
    if pickled and not (alternative and pickles_only_the_choice(remainder)):
        name = pickled
    elif listed:
        name = listed
    elif offers_another_medium(remainder, name):
        pass
    elif name and alternative and alternative != name:
        name = f"{name} oder {alternative}"
    elif choice := _written_choice(remainder):
        name = choice
    if name and joined != written:
        complete = with_foods_left_out if name == pickled else with_left_out
        name = complete(written, name, _name_of, is_list=listed is not None)
    name = without_bare_numbers(name)
    amount = of_each(amount, counted, remainder)

    return ParsedIngredient(amount=amount, unit=unit, name=name, raw=line)


_MIN_CHOICE_PARTS = 2
_MAX_CHOICE_PARTS = 3


def _bracket_alternative(text: str) -> str | None:
    """The canonical name of a bracketed "(oder B)" alternative, or None.

    "Rahm (oder Milch)" -> "milch", "Zitrone (oder 2 Limetten)" -> "limetten" (the amount is
    the alternative's own and is dropped). None for no such bracket, for a bracket that names
    no food ("(oder mehr)", "(oder 1 Prise mehr)", "(oder nach Belieben)"), for the same food
    in another state ("(oder getrocknet)", "(oder TK)"), for more than one alternative bracket
    and for an alternative with an "oder" of its own or a sentence.
    """
    matches = _BRACKET_OR_RE.findall(text)
    return alternative_name(matches[0], _name_of) if len(matches) == 1 else None


def _bracket_alternatives(text: str) -> list[str]:
    """Every alternative in the brackets of one food of a rewritten joined line.

    Such a line lost the amount that left a gap, so more than one alternative ("(oder Rotwein
    oder Essig)") is no mere note here: each is named.
    """
    written = chain.from_iterable(map(_OR_RE.split, _BRACKET_OR_RE.findall(text)))
    names = (alternative_name(one, _name_of) for one in written)
    return list(dict.fromkeys(filter(None, names)))


def _listed(text: str) -> str | None:
    """The joined name of a line that lists foods with commas, or None."""
    text = forms_out_of_brackets(write_out_colours(write_out(text)))
    marked = _BRACKET_OR_RE.sub(lambda b: alternative_mark(b[1], _name_of), text)
    return listed_foods(_drop_parens(mark_lactose_free(marked)), _name_in_list)


def _pickled_line(text: str) -> str | None:
    """The name of a line with a pickled or soaked vegetable, or None.

    Reads the line as written: joined_with_und() would take the states of the vegetable away.
    """
    joined = joined_with_and(forms_out_of_brackets(write_out_colours(write_out(text))))
    in_list = _drop_parens(mark_lactose_free(joined))
    return name_of_pickled_line(in_list, joined, _name_in_list, _canonicalise)


def _name_of(text: str) -> str:
    return _parse(text).name


def _written_choice(text: str) -> str | None:
    """The joined name of a choice written "A/B" or "A bzw. B", or None.

    "Rahm/Milch" -> "rahm oder milch", "Öl/Butter zum Braten" -> "öl oder butter", seasonings
    used together "Salz/Pfeffer" -> "salz und pfeffer". None for no such choice, for more than
    three parts, a part with a number, a suspended word write_out() left, a part without a
    noun ("rote/gelbe Paprika"), a part that names no single food or two equal parts.
    """
    pieces = [p.strip() for p in _CHOICE_SPLIT_RE.split(_drop_parens(text))]
    if not _MIN_CHOICE_PARTS <= len(pieces) <= _MAX_CHOICE_PARTS or any(
        not p or p.endswith("-") or any(c.isdigit() for c in p) or not _NOUN_RE_START.search(p)
        for p in pieces
    ):
        return None
    names = [_canonicalise(p) for p in pieces]
    if len(set(names)) < len(names) or not all(names_one_food(n) for n in names):
        return None
    return join_choice(names)


# Every note of a list asks again for the food with all notes so far; without the cache a line with
# twelve notes takes most of a minute.
@lru_cache(maxsize=4096)
def _name_in_list(piece: str) -> str:
    """The canonical name of one piece of a comma list, without its own amount and unit.

    In a line typed without capitals "1 dose thunfisch" gets the capital its unit is known by.
    """
    if first := _FIRST_WORD_RE.match(piece):
        unit = first["word"].capitalize()
        if UNIT_RE.fullmatch(unit):
            piece = first["front"] + unit + piece[first.end() :]
    return _parse(piece).name


def _drop_parens(text: str) -> str:
    """Remove bracketed text, nested brackets too ("Milch (ca. 250-500 ml (je nach Sauce))")."""
    while (stripped := _INNER_PARENS_RE.sub("", text)) != text:
        text = stripped
    return " ".join(text.replace("(", "").replace(")", "").split())


def _skip_adjective_parts(text: str) -> str:
    """Drop leading comma parts of adjectives before a noun ("gesalzene, geröstete Pistazien")."""
    while "," in text:
        first, rest = text.split(",", 1)
        words = first.split()
        adjectives = bool(words) and all(_ADJECTIVE_RE.fullmatch(w) for w in words)
        if not (adjectives and _NOUN_RE.search(rest.split(",", 1)[0])):
            break
        text = rest.strip()
    return text


def _canonicalise(text: str) -> str:
    """Produce a canonical ingredient name from the leftover text.

    Steps:
    1. Remove parenthetical text: "(gewuerfelt)".
    2. Remove "nach Belieben" qualifiers.
    3. Remove "zum/zur ..." and "für die/das ..." qualifiers at end:
       "zum Garnieren", "zur Deko", "für die Form".
    4. Remove comma-separated qualifiers (", gehackt"); a listed preserved form names the food.
       The same without a comma for plain preparation ("Eglifilets entgrätet").
    5. Strip, lowercase, drop shop brands in front ("Betty Bossi Pesto" -> "pesto").
    6. Normalize plural -> singular using curated map.
    """
    written = text
    text = _drop_parens(text)
    text = _NACH_RE.sub("", text)
    text = _PURPOSE_QUALIFIER_RE.sub("", text)
    text = _FOR_QUALIFIER_RE.sub("", text)
    text = form_in_front(colour_in_front(_skip_adjective_parts(text).strip()), written)
    text = _COMMA_QUAL_RE.sub("", text)
    text = drop_trailing_state(_CUT_QUALIFIER_RE.sub("", text.strip()))
    name = drop_brands(text.strip().lower())
    name = fold_spelling(name)
    # Plural -> Singular normalization (curated, no heuristics)
    return _PLURAL_TO_SINGULAR.get(name, name)
