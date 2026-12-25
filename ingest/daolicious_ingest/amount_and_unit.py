"""The amount and unit an ingredient line, or a later food of a joined line, starts with."""

from __future__ import annotations

import re

from daolicious_ingest.kept_fish import names_fish
from daolicious_ingest.line_amount import read_amount

# --- Known units (normalised to lowercase) -----------------------------------
# Ordering matters: longer patterns must precede shorter ones so 'EL' isn't
# matched as just 'E' before 'L'.

UNIT_PATTERNS: list[tuple[str, str]] = [
    # metric weight
    (r"kg", "kg"),
    (r"g|Gramm", "g"),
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
    (r"Dose[n]?|B(?:ü|ue)chse[n]?", "dose"),
    (r"Prise[n]?", "prise"),
    # "Pack" too ("1 Pack Blätterteig"), but not the cabbage "Pack Choi" (_not_a_unit).
    (r"Packung(?:en)?|Packs?|Pck\.?|Pkt\.?", "packung"),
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

# Unit regex: built from UNIT_PATTERNS, each anchored with word-boundary
UNIT_RE = re.compile(
    r"^(?:" + "|".join(f"(?P<u{i}>{pat})" for i, (pat, _) in enumerate(UNIT_PATTERNS)) + r")\b",
    re.UNICODE,
)

#: The same words anywhere in a pattern, without the groups.
UNIT_WORD = "(?:" + "|".join(pattern for pattern, _ in UNIT_PATTERNS) + ")"

#: Written numbers that are read as an amount; "ein" is an article and read on its own.
NUMBER_WORDS = ("zwei", "drei", "vier", "fünf", "sechs")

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
# Not "mind. 3,5 % Milch" or "mindestens 12 Monate gereifter Parmesan": share and age belong to the
# food.
_NUMBER = r"[\d½¼¾⅓⅔][\d½¼¾⅓⅔.,/]*"
_SHARE_OR_AGE = (
    r"(?:%|prozent|(?:tage?n?|wochen?|monate?n?|jahre?n?|stunden?|std|minuten?|min)\b"
    r"|(?:tägig|wöchig|monatig|jährig|stündig|minütig))"
)
_ROUGH = (
    r"(?:etwa|ungef(?:ä|ae)hr|rund|maximal|max\.?|mindestens|mind\.?|jeweils)"
    rf"\s+(?=[\d½¼¾⅓⅔])(?!{_NUMBER}(?:\s*(?:-|\u2013|bis)\s*{_NUMBER})?[\s-]*{_SHARE_OR_AGE})"
)
# "Etwa 200 g (Lachs oder Butter)": without its amount the line has no name left.
_ROUGH_ONLY_RE = re.compile(
    rf"{_ROUGH}{_NUMBER}\s*(?:{UNIT_WORD}\.?\s*)?(?:\(.*\)\s*)?", re.IGNORECASE | re.DOTALL
)
# All that follows the can may name the fish: "Etwa 1 Dose (150 g, abgetropft) Lachs".
_ROUGH_CAN_RE = re.compile(
    rf"{_ROUGH}.*?(?:dosen?|konserven?|b(?:ü|ue)chsen?)\b(?P<food>.*)",
    re.IGNORECASE | re.DOTALL,
)
# "Rund 1 Dose (150 g), Tomaten": behind the comma stands the food, no note on it.
_ROUGH_SIZE_RE = re.compile(
    rf"(?P<amount>{_ROUGH}[^\s(,]+(?:,\d+)?(?:\s+[^\s(,]+)?)\s*\([^()]*\d[^()]*\)\s*,\s*(?=\S)",
    re.IGNORECASE,
)
_WORD_RE = re.compile(r"[^\W\d_][\w-]*")
_LEADING_NOISE_RE = re.compile(
    # "gut", "knapp", "leicht", "voll" only as amount words ("gut 200 g", "1 TL, voll"),
    # never as the start of a product name ("Leicht & Cremig").
    r"^(?:,\s*(?:gut|knapp|leicht|voll)(?=[\s,.]|$)"
    r"|(?:gut|knapp)\s+(?=\d)"
    rf"|{_ROUGH}"
    r"|[,.;:/\s]+"
    r"|(?:etwas|einige|wenig|reichlich|ein\s+paar|ca\.?|circa|evtl\.?|eventuell|n\.\s*b\.?|nach\s+belieben)(?=[\s,.]|$)"
    r"|(?:gestr\.?|gestrichen(?:e|er|es)?|geh(?:ä|ae)uft(?:e|er|es)?)(?=[\s,.]|$)"
    r"|(?:klein|gro(?:ß|ss)|mittelgro(?:ß|ss)|mittel|m\.-\s?gro(?:ß|ss))(?:e|er|es|en)?(?=\s)"
    r"|kl\.(?=\s)"
    # Set aside in another line or step: "beiseite gestellte Zwetschgen" are plums.
    r"|beiseite\s?(?:gestellt|gelegt)(?:e|er|es|en)(?=\s))+",
    re.IGNORECASE,
)


def take_amount(text: str) -> tuple[float | None, str | None, str]:
    """Amount, unit and the rest of *text*: "ca. 2 kl. Dosen Mais" is 2, "dose", "Mais"."""
    amount, rest = read_amount(strip_leading_noise(text))
    # A size word may stand in front of the unit ("1 kl. Dose").
    rest = strip_leading_noise(rest)
    unit: str | None = None
    if match := UNIT_RE.match(rest):
        behind = rest[match.end() :]
        if not _not_a_unit(match.group(0), behind):
            unit = next(
                u for i, (_, u) in enumerate(UNIT_PATTERNS) if match.group(f"u{i}") is not None
            )
            # Fillers and measuring qualifiers between unit and name ("TL, gestr. Salz").
            rest = strip_leading_noise(behind.strip())
    return amount, unit, rest


def with_capital_unit(text: str) -> str:
    """In a line typed without capitals "1 dose thunfisch" gets the capital its unit is known by."""
    if first := _FIRST_WORD_RE.match(text):
        unit = first["word"].capitalize()
        if UNIT_RE.fullmatch(unit):
            return first["front"] + unit + text[first.end() :]
    return text


def _not_a_unit(word: str, rest: str) -> bool:
    """True when the unit word before ``rest`` is part of the food's name.

    "Schale" is citrus peel, not a punnet ("Schälchen" never is), and "Pack Choi" is the
    cabbage (usually "Pak Choi"), not a pack of it. "Büchsen-Forelle" is one word.
    """
    word = word.lower()
    if word.startswith(("büchse", "buechse")) and rest.startswith("-"):
        return True
    if word.startswith("schale"):
        return bool(_PEEL_AFTER_SCHALE_RE.match(rest.strip()))
    return word in ("pack", "packs") and bool(_CHOI_RE.match(rest.strip()))


def strip_leading_noise(text: str) -> str:
    """Remove vague amounts, measuring qualifiers and size adjectives at the start.

    "Etwa 1 Dose Lachs" stays whole: its name keeps the can, which is rated stricter than the fish.
    """
    if _ROUGH_ONLY_RE.fullmatch(text.strip()):
        return text.strip()
    can = _ROUGH_CAN_RE.match(text.lstrip())
    if can and any(names_fish(word.lower()) for word in _WORD_RE.findall(can["food"])):
        return text.strip()
    return without_rough_amount(_ROUGH_SIZE_RE.sub(r"\g<amount> ", text.lstrip(), count=1))


def without_rough_amount(text: str) -> str:
    """The same, also in front of a can of fish, for a name that gets its can another way."""
    return _LEADING_NOISE_RE.sub("", text).strip()
