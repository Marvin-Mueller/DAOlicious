"""The number an ingredient line starts with: "1 ⅕", "1/2", "2-3", "je 1"."""

from __future__ import annotations

import re
import unicodedata

# Every fraction Unicode has a sign for. A sign missing here would stay in the name ("⅕ kg
# kalbsbrust") and take its amount and unit along; the value comes from Unicode itself.
_FRACTION_SIGNS = "¼½¾⅐⅑⅒⅓⅔⅕⅖⅗⅘⅙⅚⅛⅜⅝⅞"
_SIGN_RE = re.compile(rf"^([{_FRACTION_SIGNS}])")
_SLASH_RE = re.compile(r"^(\d+)/(\d+)(?!\d)")
# The EN DASH in the class is meant: recipes write ranges like "200-300 g" with it.
_NUMBER_RE = re.compile(
    r"^(\d+(?:[,\.]\d+)?)(?:\s*[-–]\s*\d+(?:[,\.]\d+)?)?"  # noqa: RUF001
)
# "je 1 rote und gelbe Peperoni": one of each. Only before a number, "je nach Grösse" is none.
_EACH_RE = re.compile(rf"^je\s+(?=[\d{_FRACTION_SIGNS}])", re.IGNORECASE)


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
        whole = float(number.group(1).replace(",", "."))
        return _mixed_number(whole, counted[number.end() :].strip())
    return None, text


def of_each(amount: float | None, text: str, name: str) -> float | None:
    """The amount of the whole line: "je 1 gelbe und rote Peperoni" are two peppers.

    *text* is the line as ``read_amount`` got it, *name* the canonical name with its foods
    joined by "und". Any other line keeps its amount.
    """
    if amount is None or not _EACH_RE.match(text):
        return amount
    return amount * (name.count(" und ") + 1)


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
