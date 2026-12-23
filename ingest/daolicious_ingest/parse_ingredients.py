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
from dataclasses import dataclass
from functools import lru_cache

from daolicious_ingest.brand_words import drop_brands
from daolicious_ingest.comma_lists import (
    alternative_mark,
    alternative_name,
    listed_foods,
    mark_lactose_free,
)
from daolicious_ingest.either_or import join_choice, names_one_food
from daolicious_ingest.ice_cream import flavoured_ice
from daolicious_ingest.line_amount import of_each, read_amount
from daolicious_ingest.pickled_vegetables import (
    is_understood,
    joined_with_and,
    offers_another_medium,
    pickle_in_a_list,
)
from daolicious_ingest.prepared_states import drop_trailing_state
from daolicious_ingest.spellings import colour_in_front, fold_spelling, form_in_front
from daolicious_ingest.suspended_compounds import write_out, write_out_colours

# --- Known units (normalised to lowercase) -----------------------------------
# Ordering matters: longer patterns must precede shorter ones so 'EL' isn't
# matched as just 'E' before 'L'.

_UNIT_PATTERNS: list[tuple[str, str]] = [
    # metric weight
    (r"kg", "kg"),
    (r"g", "g"),
    # metric volume
    (r"ml", "ml"),
    (r"dl", "dl"),
    (r"cl", "cl"),
    (r"Liter(?:n)?", "l"),
    (r"l", "l"),
    # culinary spoons
    (r"EL|el|Essl[öo]ffel", "el"),
    (r"TL|tl|Teel[öo]ffel", "tl"),
    # containers / vague
    (r"Dose[n]?", "dose"),
    (r"Prise[n]?", "prise"),
    # "Pack" too ("1 Pack Blätterteig"), but not the cabbage "Pack Choi" (_not_a_unit).
    (r"Packung(?:en)?|Packs?|Pck\.?", "packung"),
    (r"Becher", "becher"),
    (r"Bund", "bund"),
    (r"Zweig(?:lein|/e|e)?", "zweig"),
    (r"Msp\.?|Messerspitze[n]?", "msp"),
    (r"Kugel[n]?", "kugel"),
    (r"Stange[n]?|Stängel", "stange"),
    (r"Stiel(?:e)?", "stiel"),
    (r"Tasse[n]?", "tasse"),
    (r"Tüte[n]?", "tüte"),
    (r"Beutel", "beutel"),
    (r"Flasche[n]?", "flasche"),
    (r"Knolle[n]?", "knolle"),
    (r"Kopf|Köpfe", "kopf"),
    (r"Würfel", "würfel"),
    (r"Rolle[n]?", "rolle"),
    (r"Blatt", "blatt"),
    (r"Tropfen", "tropfen"),
    (r"Päckchen|P(?:ä|ae)ckli|Briefchen", "packung"),  # Swiss "Päckli", "Briefchen Safran"
    (r"Kistchen|Kistli", "kistchen"),  # Swiss punnet: "1 Kistchen Erdbeeren"
    # A small bowl or punnet: "1 Schälchen Himbeeren", "1 Schale Erdbeeren". "Schale" is
    # also peel ("1 Schale einer Zitrone"): _not_a_unit() keeps those lines as they were.
    (r"Sch(?:ä|ae)lchen|Schale[n]?", "schale"),
    (r"Tranche[n]?", "scheibe"),  # Swiss "Tranchen Bratspeck"
    (r"cm", "cm"),  # "2 cm Ingwer"
    (r"Scheibe[n]?", "scheibe"),
    (r"Stück|Stk\.?", "stück"),
    (r"Zehe[n]?", "zehe"),
    (r"Schnitze?", "schnitz"),  # a wedge: "2 Schnitze Bio-Limetten"
    (r"Handvoll", "handvoll"),
    (r"Glas|Gl\.?", "glas"),
    (r"Schuss|Spritzer", "schuss"),
]

# Unit regex: built from _UNIT_PATTERNS, each anchored with word-boundary
_UNIT_RE = re.compile(
    r"^(?:" + "|".join(f"(?P<u{i}>{pat})" for i, (pat, _) in enumerate(_UNIT_PATTERNS)) + r")\b",
    re.UNICODE,
)

# The first word behind the amount, with more behind it: a unit in lower case ("1 dose thunfisch").
_FIRST_WORD_RE = re.compile(r"(?P<front>[^a-zA-ZäöüßÄÖÜ]*)(?P<word>[a-zäöüß]{3,})(?=\s+\S)")

# What follows "Schale" when it means peel, not a punnet: a preposition or article
# ("Schale von 1 Zitrone", "Schale einer Orange"), a citrus fruit ("1 Schale (Bio-)Zitrone"),
# a cut ("Schale, abgerieben") or nothing at all.
_PEEL_AFTER_SCHALE_RE = re.compile(
    r"^(?:$|[,;(]?\s*(?:\d+\s+)?(?:\(?Bio-?\)?\s*-?)?"
    r"(?:Zitrone|Limette|Orange|Mandarine|[CK]lementine|Grapefruit|Pomelo|Kumquat|Yuzu|Zitrus)"
    r"|[,;]|(?:von|vom|einer|eines|der|des|davon|abgerieben\w*|unbehandelt\w*|fein)\b)",
    re.IGNORECASE,
)

# What follows "Pack" when it is the cabbage "Pack Choi", not a pack.
_CHOI_RE = re.compile(r"^-?\s*cho[iy]\b", re.IGNORECASE)

# Vague amounts and fillers at the start ("etwas", "n. B.", "evtl.", "ca."), then
# measuring qualifiers right after a unit ("TL, gestr.") and sizes ("große", "m.-große", "kl.").
# Without this, "2 TL, gestr. Hühnerbrühepulver" lost its whole name to the comma rule
# and "n. B. Butterschmalz" was not found.
_LEADING_NOISE_RE = re.compile(
    # "gut", "knapp", "leicht", "voll" only as amount words ("gut 200 g", "1 TL, voll"),
    # never as the start of a product name ("Leicht & Cremig").
    r"^(?:,\s*(?:gut|knapp|leicht|voll)(?=[\s,.]|$)"
    r"|(?:gut|knapp)\s+(?=\d)"
    r"|[,.;:/\s]+"
    r"|(?:etwas|einige|wenig|reichlich|ein\s+paar|ca\.?|circa|evtl\.?|eventuell|n\.\s*b\.?|nach\s+belieben)(?=[\s,.]|$)"
    r"|(?:gestr\.?|gestrichen(?:e|er|es)?|geh(?:ä|ae)uft(?:e|er|es)?)(?=[\s,.]|$)"
    r"|(?:klein|gro(?:ß|ss)|mittelgro(?:ß|ss)|mittel|m\.-\s?gro(?:ß|ss))(?:e|er|es|en)?(?=\s)"
    r"|kl\.(?=\s)"
    # Set aside in another line or step: "beiseite gestellte Zwetschgen" are plums.
    r"|beiseite\s?(?:gestellt|gelegt)(?:e|er|es|en)(?=\s))+",
    re.IGNORECASE,
)

# Cleanup patterns applied to the ingredient name
_INNER_PARENS_RE = re.compile(r"\([^()]*\)")
_COMMA_QUAL_RE = re.compile(r",.*$")  # remove ", gehackt" etc.
# A bracketed alternative: "Rahm (oder Milch)", "Zitrone (oder 2 Limetten)", "Rahm (bzw.
# Milch)", "Rahm (alternativ Milch)".
_BRACKET_OR_RE = re.compile(
    r"\(\s*(?:oder|bzw\.?|beziehungsweise|alternativ)\s+([^()]+?)\s*\)", re.IGNORECASE
)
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
    raw = line
    remainder = _strip_leading_noise(_PLURAL_SLASH_RE.sub("", line.strip()))

    # 1. Extract optional amount (vulgar fraction or numeric)
    counted = remainder
    amount, remainder = read_amount(counted)

    # 2. Extract optional unit, after a size word in front of it ("1 kl. Dose").
    remainder = _strip_leading_noise(remainder)
    unit: str | None = None
    unit_match = _UNIT_RE.match(remainder)
    if unit_match:
        # Find which named group matched and look up the canonical unit
        for i, (_, canonical) in enumerate(_UNIT_PATTERNS):
            if unit_match.group(f"u{i}") is not None:
                unit = canonical
                break
        if _not_a_unit(unit_match.group(0), remainder[unit_match.end() :]):
            unit = None
        else:
            remainder = remainder[unit_match.end() :].strip()

    # Fillers and measuring qualifiers between unit and name ("TL, gestr. Salz").
    remainder = write_out_colours(write_out(_strip_leading_noise(remainder)))

    # 3. Canonicalise the ingredient name; a bracketed alternative "(oder B)" joins it
    # as "A oder B", the same line the knowledge base splits for "A oder B" (#499), and
    # so does a choice written "A/B" or "A bzw. B".
    name = flavoured_ice(_canonicalise(remainder), remainder)
    alternative = _bracket_alternative(remainder)
    marked = _BRACKET_OR_RE.sub(lambda b: alternative_mark(b[1], _name_of), remainder)
    in_list = _drop_parens(mark_lactose_free(marked))
    joined = joined_with_and(remainder)
    text = _drop_parens(mark_lactose_free(joined))
    pickled = pickle_in_a_list(text, joined, _name_in_list)
    listed = listed_foods(pickled or in_list, _name_in_list)
    if pickled and not is_understood(joined, listed or _canonicalise(joined), _name_in_list):
        pickled, listed = None, listed_foods(in_list, _name_in_list)
    if listed:
        name = listed
    elif pickled:
        # As a choice each option would be rated by its name alone, without what it lies in.
        name = _canonicalise(joined)
    elif offers_another_medium(remainder, name):
        pass
    elif name and alternative and alternative != name:
        name = f"{name} oder {alternative}"
    elif choice := _written_choice(remainder):
        name = choice
    amount = of_each(amount, counted, remainder)

    return ParsedIngredient(amount=amount, unit=unit, name=name, raw=raw)


# --- Helpers -----------------------------------------------------------------

_MIN_CHOICE_PARTS = 2
_MAX_CHOICE_PARTS = 3


def _not_a_unit(word: str, rest: str) -> bool:
    """True when the unit word before ``rest`` is part of the food's name.

    "Schale" is citrus peel, not a punnet ("Schälchen" never is), and "Pack Choi" is the
    cabbage (usually "Pak Choi"), not a pack of it.
    """
    word = word.lower()
    if word.startswith("schale"):
        return bool(_PEEL_AFTER_SCHALE_RE.match(rest.strip()))
    return word in ("pack", "packs") and bool(_CHOI_RE.match(rest.strip()))


def _bracket_alternative(text: str) -> str | None:
    """The canonical name of a bracketed "(oder B)" alternative, or None.

    "Rahm (oder Milch)" -> "milch", "Zitrone (oder 2 Limetten)" -> "limetten" (the amount is
    the alternative's own and is dropped). None for no such bracket, for a bracket that names
    no food ("(oder mehr)", "(oder 1 Prise mehr)", "(oder nach Belieben)"), for the same food
    in another state ("(oder getrocknet)", "(oder TK)"), for more than one alternative bracket
    and for an alternative with an "oder" of its own or a sentence.
    """
    matches = _BRACKET_OR_RE.findall(text)
    if len(matches) != 1:
        return None
    return alternative_name(matches[0], _name_of)


def _name_of(text: str) -> str:
    return parse_ingredient(text).name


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
        if _UNIT_RE.fullmatch(unit):
            piece = first["front"] + unit + piece[first.end() :]
    return parse_ingredient(piece).name


def _drop_parens(text: str) -> str:
    """Remove bracketed text, nested brackets too ("Milch (ca. 250-500 ml (je nach Sauce))")."""
    while (stripped := _INNER_PARENS_RE.sub("", text)) != text:
        text = stripped
    return " ".join(text.replace("(", "").replace(")", "").split())


def _strip_leading_noise(text: str) -> str:
    """Remove vague amounts, measuring qualifiers and size adjectives at the start."""
    return _LEADING_NOISE_RE.sub("", text).strip()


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
