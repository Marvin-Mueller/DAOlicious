"""parse_ingredients.py -- Parse a German recipe ingredient line.

Converts a raw German ingredient line like:
    "200 g Creme fraiche"
    "2 EL Olivenoel"
    "1 Dose Tomaten (gewuerfelt)"
    "Salz"

into a ``ParsedIngredient`` with four fields:
    amount (float | None), unit (str | None), name (str), raw (str)

Rules
-----
- Amounts may be integers, decimals (dot or comma), or vulgar fractions (1/2 1/4 3/4).
- Units are normalised to lowercase (g, kg, ml, l, el, tl, dose, prise, ...).
- Canonical name = lowercase, trimmed; parenthetical text removed;
  comma-separated qualifiers (", gehackt") removed; Umlauts kept.
- ``raw`` always mirrors the original input, unmodified.
"""

from __future__ import annotations

import re
from dataclasses import dataclass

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
    (r"Packung(?:en)?|Pck\.?", "packung"),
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

# Vague amounts and fillers at the start ("etwas", "n. B.", "evtl.", "ca."), then
# measuring qualifiers right after a unit ("TL, gestr.", "EL, gehäuft") and size
# adjectives ("kleine", "große"). Without this, "2 TL, gestr. Hühnerbrühepulver"
# lost its whole name to the comma rule and "n. B. Butterschmalz" was not found.
_LEADING_NOISE_RE = re.compile(
    # "gut", "knapp", "leicht", "voll" only as amount words ("gut 200 g", "1 TL, voll"),
    # never as the start of a product name ("Leicht & Cremig").
    r"^(?:,\s*(?:gut|knapp|leicht|voll)(?=[\s,.]|$)"
    r"|(?:gut|knapp)\s+(?=\d)"
    r"|[,.;:/\s]+"
    r"|(?:etwas|einige|wenig|reichlich|ein\s+paar|ca\.?|circa|evtl\.?|eventuell|n\.\s*b\.?|nach\s+belieben)(?=[\s,.]|$)"
    r"|(?:gestr\.?|gestrichen(?:e|er|es)?|geh(?:ä|ae)uft(?:e|er|es)?)(?=[\s,.]|$)"
    r"|(?:klein|gro(?:ß|ss)|mittelgro(?:ß|ss)|mittel)(?:e|er|es|en)?(?=\s))+",
    re.IGNORECASE,
)

# Cleanup patterns applied to the ingredient name
_PARENS_RE = re.compile(r"\(.*?\)")  # remove (...)
_COMMA_QUAL_RE = re.compile(r",.*$")  # remove ", gehackt" etc.
# A bracketed alternative: "Rahm (oder Milch)", "Zitrone (oder 2 Limetten)".
_BRACKET_OR_RE = re.compile(r"\(\s*oder\s+([^()]+?)\s*\)", re.IGNORECASE)
# Words that start a bracket "(oder …)" that names no food: "(oder mehr)", "(oder nach
# Belieben)", "(oder ähnliches)". Such a bracket stays a note and is dropped as before.
_NOT_A_FOOD = frozenset(
    {
        "ähnlich",
        "ähnliche",
        "ähnlicher",
        "ähnliches",
        "andere",
        "anderer",
        "anderes",
        "beliebig",
        "beliebige",
        "beliebiges",
        "entsprechend",
        "etwas",
        "ganz",
        "halb",
        "je",
        "mehr",
        "mit",
        "nach",
        "ohne",
        "selbstgemacht",
        "selbstgemachte",
        "so",
        "weniger",
        "z.b.",
        "zum",
        "zur",
    }
)
# A last word that names a kind, not a food: "(oder vegane Alternative)", "(oder
# glutenfreie Mischung)". The knowledge base cannot rate it, so joining it would only turn a
# known line into an unknown one.
_VAGUE_HEADS = frozenset(
    {"alternative", "ersatz", "mischung", "produkt", "sorte", "sorten", "variante", "version"}
)
# More words than this in an alternative is a sentence, not a food.
_MAX_ALTERNATIVE_WORDS = 3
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
    remainder = _strip_leading_noise(line.strip())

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

    # 2. Extract optional unit
    unit: str | None = None
    unit_match = _UNIT_RE.match(remainder)
    if unit_match:
        # Find which named group matched and look up the canonical unit
        for i, (_, canonical) in enumerate(_UNIT_PATTERNS):
            if unit_match.group(f"u{i}") is not None:
                unit = canonical
                break
        remainder = remainder[unit_match.end() :].strip()

    # Fillers and measuring qualifiers between unit and name ("TL, gestr. Salz").
    remainder = _strip_leading_noise(remainder)

    # 3. Canonicalise the ingredient name; a bracketed alternative "(oder B)" joins it
    # as "A oder B", the same line the knowledge base splits for "A oder B" (#499).
    name = _canonicalise(remainder)
    alternative = _bracket_alternative(remainder)
    if name and alternative and alternative != name:
        name = f"{name} oder {alternative}"

    return ParsedIngredient(amount=amount, unit=unit, name=name, raw=raw)


# --- Helpers -----------------------------------------------------------------


def _bracket_alternative(text: str) -> str | None:
    """The canonical name of a bracketed "(oder B)" alternative, or None.

    "Rahm (oder Milch)" -> "milch", "Zitrone (oder 2 Limetten)" -> "limette" (the amount is
    the alternative's own and is dropped). None for no such bracket, for a bracket that names
    no food ("(oder mehr)", "(oder nach Belieben)"), for more than one alternative bracket and
    for an alternative that is itself an either-or or a sentence.
    """
    matches = _BRACKET_OR_RE.findall(text)
    if len(matches) != 1:
        return None
    words = matches[0].lower().split()
    if not words or words[0] in _NOT_A_FOOD:
        return None
    name = parse_ingredient(matches[0]).name
    if (
        not name
        or " oder " in f" {name} "
        or len(name.split()) > _MAX_ALTERNATIVE_WORDS
        or name.split()[-1] in _VAGUE_HEADS
    ):
        return None
    return name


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
    4. Remove comma-separated qualifiers: ", gehackt".
    5. Strip, lowercase.
    6. Normalize plural -> singular using curated map.
    """
    text = _PARENS_RE.sub("", text)
    text = _NACH_RE.sub("", text)
    text = _PURPOSE_QUALIFIER_RE.sub("", text)
    text = _FOR_QUALIFIER_RE.sub("", text)
    text = _skip_adjective_parts(text)
    text = _COMMA_QUAL_RE.sub("", text)
    text = _CUT_QUALIFIER_RE.sub("", text.strip())
    name = text.strip().lower()
    # Plural -> Singular normalization (curated, no heuristics)
    return _PLURAL_TO_SINGULAR.get(name, name)
