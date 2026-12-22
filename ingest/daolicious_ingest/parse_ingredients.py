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

from daolicious_ingest.brand_words import drop_brands
from daolicious_ingest.either_or import NOT_A_FOOD, alternatives, join_choice, names_one_food
from daolicious_ingest.ice_cream import flavoured_ice
from daolicious_ingest.spellings import colour_in_front, fold_spelling, form_in_front
from daolicious_ingest.suspended_compounds import write_out

# --- Vulgar-fraction map -----------------------------------------------------

_VULGAR_FRACTIONS: dict[str, float] = {
    "½": 0.5,  # 1/2
    "⅓": 1 / 3,  # 1/3
    "⅔": 2 / 3,  # 2/3
    "¼": 0.25,  # 1/4
    "¾": 0.75,  # 3/4
    "⅛": 0.125,  # 1/8
    "⅜": 0.375,  # 3/8
    "⅝": 0.625,  # 5/8
    "⅞": 0.875,  # 7/8
}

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
    (r"Handvoll", "handvoll"),
    (r"Glas|Gl\.?", "glas"),
    (r"Schuss|Spritzer", "schuss"),
]

# Unit regex: built from _UNIT_PATTERNS, each anchored with word-boundary
_UNIT_RE = re.compile(
    r"^(?:" + "|".join(f"(?P<u{i}>{pat})" for i, (pat, _) in enumerate(_UNIT_PATTERNS)) + r")\b",
    re.UNICODE,
)

# What follows "Schale" when it means peel, not a punnet: a preposition or article
# ("Schale von 1 Zitrone", "Schale einer Orange"), a citrus fruit ("1 Schale (Bio-)Zitrone"),
# a cut ("Schale, abgerieben") or nothing at all.
_PEEL_AFTER_SCHALE_RE = re.compile(
    r"^(?:$|[,;(]?\s*(?:\(?Bio-?\)?\s*-?)?"
    r"(?:Zitrone|Limette|Orange|Mandarine|Clementine|Grapefruit|Pomelo|Kumquat|Yuzu|Zitrus)"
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
    r"|kl\.(?=\s))+",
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
# "Eglifilets ohne Haut",
# "Bundzwiebel mit dem Grün", "Pfeffer aus der Mühle"
_CUT_QUALIFIER_RE = re.compile(
    r"\s+(?:in\s+(?:tranchen|scheiben|w(?:ü|ue)rfel\w*|st(?:ü|ue)cken)"
    r"|(?:mit|ohne)\s+haut"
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
    "zucchini": "zucchini",  # invariant (singular = plural)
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
    "innereien": "innereien",  # invariant
    # Legumes / grains
    "linsen": "linse",
    "kichererbsen": "kichererbse",
    # Spices / herbs
    "kräuter": "kräuter",  # invariant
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
    amount: float | None = None
    frac_match = re.match(
        r"^\s*([½⅓⅔¼¾⅛⅜⅝⅞])",
        remainder,
    )
    slash_match = re.match(r"^(\d+)/(\d+)(?!\d)", remainder)
    if frac_match:
        amount = _VULGAR_FRACTIONS[frac_match.group(1)]
        remainder = remainder[frac_match.end() :].strip()
    elif slash_match and int(slash_match.group(2)) > 0:
        amount = int(slash_match.group(1)) / int(slash_match.group(2))
        remainder = remainder[slash_match.end() :].strip()
    else:
        # The EN DASH (U+2013) inside the regex is intentional: German recipes use it
        # in amount ranges like "200-300 g". The noqa: RUF001 suppresses the
        # ambiguous-unicode-character warning for that pattern literal.
        num_match = re.match(
            r"^(\d+(?:[,\.]\d+)?)(?:\s*[-–]\s*\d+(?:[,\.]\d+)?)?",  # noqa: RUF001
            remainder,
        )
        if num_match:
            amount_str = num_match.group(1).replace(",", ".")
            amount = float(amount_str)
            remainder = remainder[num_match.end() :].strip()
            amount, remainder = _mixed_number(amount, remainder)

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
    remainder = write_out(_strip_leading_noise(remainder))

    # 3. Canonicalise the ingredient name; a bracketed alternative "(oder B)" joins it
    # as "A oder B", the same line the knowledge base splits for "A oder B" (#499), and
    # so does a choice written "A/B" or "A bzw. B".
    name = flavoured_ice(_canonicalise(remainder), remainder)
    alternative = _bracket_alternative(remainder)
    if name and alternative and alternative != name:
        name = f"{name} oder {alternative}"
    elif choice := _written_choice(remainder):
        name = choice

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
    words = matches[0].lower().split()
    if not words or words[0] in NOT_A_FOOD:
        return None
    name = parse_ingredient(matches[0]).name
    # "(oder Gemüse-/Hühnerbrühe)" is one alternative of two foods: each must be a food.
    names = [name] if " oder " in matches[0] else alternatives(name)
    return name if all(names_one_food(n) for n in names) else None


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


def _mixed_number(whole: float, remainder: str) -> tuple[float, str]:
    """ "1 ½ EL" and "1 1/2 TL": the fraction after the whole number belongs to the amount."""
    if not whole.is_integer():
        return whole, remainder
    vulgar = re.match(r"^([½⅓⅔¼¾⅛⅜⅝⅞])", remainder)
    if vulgar:
        return whole + _VULGAR_FRACTIONS[vulgar.group(1)], remainder[vulgar.end() :].strip()
    slash = re.match(r"^(\d+)/(\d+)(?!\d)", remainder)
    if slash and 0 < int(slash.group(1)) < int(slash.group(2)):
        fraction = int(slash.group(1)) / int(slash.group(2))
        return whole + fraction, remainder[slash.end() :].strip()
    return whole, remainder


def _drop_parens(text: str) -> str:
    """Remove bracketed text, nested brackets too ("Milch (ca. 250-500 ml (je nach Sauce))")."""
    while (stripped := _INNER_PARENS_RE.sub("", text)) != text:
        text = stripped
    return text.replace("(", "").replace(")", "")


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
    5. Strip, lowercase, drop shop brands in front ("Betty Bossi Pesto" -> "pesto").
    6. Normalize plural -> singular using curated map.
    """
    text = _drop_parens(text)
    text = _NACH_RE.sub("", text)
    text = _PURPOSE_QUALIFIER_RE.sub("", text)
    text = _FOR_QUALIFIER_RE.sub("", text)
    text = form_in_front(colour_in_front(_skip_adjective_parts(text).strip()))
    text = _COMMA_QUAL_RE.sub("", text)
    text = _CUT_QUALIFIER_RE.sub("", text.strip())
    name = drop_brands(text.strip().lower())
    name = fold_spelling(name)
    # Plural -> Singular normalization (curated, no heuristics)
    return _PLURAL_TO_SINGULAR.get(name, name)
