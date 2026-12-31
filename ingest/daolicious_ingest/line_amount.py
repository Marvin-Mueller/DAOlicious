"""The number an ingredient line starts with: "1 ⅕", "1/2", "2-3", "je 1"."""

from __future__ import annotations

import re
import unicodedata

from daolicious_ingest.prepared_states import HOW

# Every fraction Unicode has a sign for. A sign missing here would stay in the name ("⅕ kg
# kalbsbrust") and take its amount and unit along; the value comes from Unicode itself.
_FRACTION_SIGNS = "¼½¾⅐⅑⅒⅓⅔⅕⅖⅗⅘⅙⅚⅛⅜⅝⅞"
_SIGN_RE = re.compile(rf"^([{_FRACTION_SIGNS}])")
_SLASH_RE = re.compile(r"^(\d+)/(\d+)(?!\d)")
# The EN DASH in the class is meant: recipes write ranges like "200-300 g" with it.
_NUMBER_RE = re.compile(
    r"^(\d+(?:[,\.]\d+)?)(?:\s*[-–]\s*\d+(?:[,\.]\d+)?)?"  # noqa: RUF001
)
# "1.000 g" and "2.500 ml" are thousands: nobody weighs a thousandth of a gram, while "1.250 kg"
# and "0.125 l" are decimals. A leading zero is never a thousand. The units are spelled as
# ``amount_and_unit`` reads them, so a thousand never stands without its unit.
_THOUSANDS_RE = re.compile(r"^[1-9]\d{0,2}\.\d{3}$")
_THOUSANDS_UNIT_RE = re.compile(
    r"^(?:\s*[-–]\s*\d+(?:[,\.]\d+)?)?\s*(?:g|Gramm|ml)\b"  # noqa: RUF001
)
# "je 1 rote und gelbe Peperoni": one of each. Only before a number, "je nach Grösse" is none.
_EACH_RE = re.compile(rf"^je\s+(?=[\d{_FRACTION_SIGNS}])", re.IGNORECASE)

_BRACKET_RE = re.compile(r"\([^()]*\)")
_PURPOSE_RE = re.compile(r"\s+(?:zum|zur|f(?:ü|ue)r|nach)\s.*$", re.IGNORECASE)
_AND_RE = re.compile(r"\s*(?:&|\bund\b)\s*")
# A noun, with adjectives in front: "Pfeffer", "frisch gemahlener Pfeffer".
_FOOD_RE = re.compile(rf"(?:{HOW}[a-zäöüß]+(?:e|er|es|en)\s+)*[A-ZÄÖÜ]")


def read_amount(text: str) -> tuple[float | None, str]:
    """The amount *text* starts with and the rest, or (None, text) without one.

    A range counts with its lower end. "je 1" is read as 1, see ``of_each``.
    """
    counted = _EACH_RE.sub("", text)
    if sign := _SIGN_RE.match(counted):
        return unicodedata.numeric(sign.group(1)), counted[sign.end() :].strip()
    slash = _SLASH_RE.match(counted)
    if slash and int(slash.group(2)) > 0:
        return int(slash.group(1)) / int(slash.group(2)), counted[slash.end() :].strip()
    if number := _NUMBER_RE.match(counted):
        written = number.group(1)
        if _THOUSANDS_RE.match(written) and _THOUSANDS_UNIT_RE.match(counted[number.end(1) :]):
            return float(written.replace(".", "")), counted[number.end() :].strip()
        whole = float(written.replace(",", "."))
        return _mixed_number(whole, counted[number.end() :].strip())
    return None, text


def of_each(amount: float | None, line: str, foods: str) -> float | None:
    """The amount of the whole line: "je 1 gelbe und rote Peperoni" are two peppers.

    *line* is the text as ``read_amount`` got it, *foods* what follows amount and unit, before
    the name is shortened to its first food. Any other line keeps its amount.
    """
    if amount is None or not _EACH_RE.match(line):
        return amount
    return amount * max(1, _count_foods(foods))


def _count_foods(text: str) -> int:
    """How many foods *text* joins with "und" or "&": "Salz, Pfeffer und Zucker" are three.

    Commas list foods only in front of the first joiner; behind it they start the preparation
    ("Orange und Zitrone, Saft und Schale" are two).
    """
    listed = _PURPOSE_RE.sub("", _BRACKET_RE.sub("", text)).strip()
    first, *joined = _AND_RE.split(listed, maxsplit=1)
    if not joined:
        return 1
    pieces = [*first.split(","), *_AND_RE.split(joined[0].split(",")[0])]
    if listed.islower():
        return len(pieces)
    return sum(bool(_FOOD_RE.match(piece.strip())) for piece in pieces)


def _mixed_number(whole: float, rest: str) -> tuple[float, str]:
    """ "1 ½ EL" and "1 1/2 TL": the fraction after the whole number belongs to the amount."""
    if not whole.is_integer():
        return whole, rest
    if sign := _SIGN_RE.match(rest):
        return whole + unicodedata.numeric(sign.group(1)), rest[sign.end() :].strip()
    slash = _SLASH_RE.match(rest)
    if slash and 0 < int(slash.group(1)) < int(slash.group(2)):
        return whole + int(slash.group(1)) / int(slash.group(2)), rest[slash.end() :].strip()
    return whole, rest
