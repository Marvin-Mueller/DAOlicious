"""products.py -- Barcodes and Open Food Facts product data, pure (wish 13b, ADR 0032).

A product is rated like a recipe whose every line is load-bearing: this module turns the
product JSON of Open Food Facts into such lines. It never touches the network or the DB;
``product_import`` fetches, scores and stores.

Design rules (ADR 0032):
  - Only the German ingredient text is rated; a product with ingredients only in another
    language gets the state ``other-language``, never a traffic light.
  - Only percentages printed on the label count; Open Food Facts' estimates are ignored.
  - A lactose-free claim (label, name or lactase in the list) marks the dairy lines like the
    ``laktosefrei`` qualifier of a recipe line; nothing else changes.
  - "May contain" (traces) is kept apart as trait names and never changes the light.
  - A line is ``heated`` when the product's category is heated when made (compote, canned
    tomato products) or the line names such a food ("Tomatenmark"), from the same list as a
    recipe line (``heated_products.json``, ADR 0071); anything else stays ``unknown``.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field, replace
from typing import Any

from daolicious_ingest.heat_state import HEATED, UNKNOWN, is_heated_category, is_heated_product
from daolicious_ingest.label_names import additive_name
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.product_doses import serving_grams

# Product states stored in ``products.state`` (ADR 0032, item 3).
STATE_OK = "ok"
STATE_NO_INGREDIENTS = "no-ingredients"
STATE_OTHER_LANGUAGE = "other-language"
STATE_NOT_FOUND = "not-found"

# Barcode lengths a shop shelf carries: EAN-8, UPC-A, EAN-13, GTIN-14.
_BARCODE_LENGTHS = (8, 12, 13, 14)
_GTIN13 = 13
_UPCE_LENGTH = 8
_EAN8_PADDING = "00000"

# Open Food Facts trace tags -> our trait names (FoodTraits in the domain). Tags we do not
# rate are dropped; the label still says them.
_TRACE_TRAITS = {
    "en:gluten": "Gluten",
    "en:crustaceans": "Crustaceans",
    "en:eggs": "Egg",
    "en:fish": "Fish",
    "en:peanuts": "Peanut",
    "en:soybeans": "Soy",
    "en:milk": "Milk",
    "en:nuts": "TreeNuts",
    "en:celery": "Celery",
    "en:mustard": "Mustard",
    "en:sesame-seeds": "Sesame",
    "en:sulphur-dioxide-and-sulphites": "Sulphites",
    "en:lupin": "Lupin",
    "en:molluscs": "Molluscs",
}
#: Open Food Facts trace tag -> trait name, for sources that name traits (label photo).
TRACE_TAGS = dict(_TRACE_TRAITS)
#: The trait names a "may contain" list can name, as the app reads them (label photo answer).
TRACE_TRAIT_NAMES = sorted(set(_TRACE_TRAITS.values()))

_LACTOSE_FREE_LABELS = frozenset({"en:no-lactose", "en:lactose-free"})
# In the product name both words count; in the list only the enzyme does, because a single
# "laktosefreier Mozzarella" says nothing about the cream next to it.
_LACTOSE_FREE_WORDS = re.compile(r"la[kc]tosefrei|la[kc]tase", re.IGNORECASE)
_LACTASE = re.compile(r"la[kc]tase", re.IGNORECASE)
_LACTOSE_FREE_LINE = re.compile(r"la[kc]tosefrei", re.IGNORECASE)
# What a lactose-free claim adds to each line; the trait matcher reads it as the qualifier
# that removes the lactose load (traits.json "laktosefrei"), exactly as in a recipe line.
LACTOSE_FREE_MARK = " (laktosefrei)"

# "Tomaten 60 %" is a share of the product, "Milch (3,5 % Fett)" is not: only a percentage
# directly after the name, before any bracket, counts.
_PERCENT = re.compile(r"(\d+(?:[.,]\d+)?)\s*%")
# A bracket part that starts with a percentage qualifies its parent ("3,5 % Fett", "mind. 30 %
# Kakao") instead of naming an ingredient; it becomes no line and no share.
_QUALIFIER = re.compile(
    r"^\s*(?:mind(?:estens|\.)?|min\.|ca\.)?\s*\d+(?:[.,]\d+)?\s*%", re.IGNORECASE
)
# "Tomaten (90 %)": a bracket that holds nothing but a percentage is the parent's share. "mind."
# or "ca." in front makes it no exact share, so it stays a qualifier without a share.
_BRACKET_SHARE = re.compile(r"^\s*(\d+(?:[.,]\d+)?)\s*%\s*$")
# A percentage in front of which "mind."/"min."/"ca." stands is a lower or rough value, no share.
_NOT_EXACT = re.compile(r"(?:mind(?:estens|\.)?|min\.|ca\.)\s*$", re.IGNORECASE)
# Dairy and fats print their fat content as a bare bracket percentage ("Joghurt (3,5 %)",
# "Sahne (30 %)"); there it is no share of the product (13d).
_FAT_BEARING = re.compile(
    r"milch|joghurt|jogurt|sahne|rahm|quark|k(?:ä|ae)se|butter|creme|crème|schmand|kefir|"
    r"buttermilch|molke|mascarpone|ricotta|frischk|fett|(?:ö|oe)l\b",
    re.IGNORECASE,
)
_LEAD_IN = re.compile(r"^\s*(zutaten|ingredients)\s*:\s*", re.IGNORECASE)
_SEPARATORS = ",;"


@dataclass(frozen=True)
class ProductLine:
    """One label ingredient as a load-bearing recipe line."""

    raw: str
    canonical_name: str
    #: Share printed on the label, in percent; None when the label gives none.
    percent: float | None = None
    #: True for an ingredient inside the brackets of another ("Gewürze (Pfeffer, …)").
    nested: bool = False
    #: Raw or heated in the product (ADR 0071): ``heated`` or ``unknown`` (counts as raw).
    heat: str = UNKNOWN

    def to_dict(self) -> dict[str, Any]:
        return {
            "raw": self.raw,
            "canonical_name": self.canonical_name,
            "percent": self.percent,
            "nested": self.nested,
            "heat": self.heat,
        }


@dataclass(frozen=True)
class ParsedProduct:
    """What the ingest keeps of one Open Food Facts product before scoring."""

    barcode: str
    state: str
    name: str = ""
    brand: str = ""
    quantity: str = ""
    lines: list[ProductLine] = field(default_factory=list)
    traces: list[str] = field(default_factory=list)
    lactose_free_claim: bool = False
    source_modified: str | None = None
    #: Grams of one serving as the producer gives it; None when not given in grams (13d).
    serving_grams: float | None = None


# ---------------------------------------------------------------------------
# Barcodes
# ---------------------------------------------------------------------------


def normalise_barcode(code: str) -> str:
    """Digits of a valid EAN-8, UPC-A, EAN-13 or GTIN-14, as GTIN-13 or GTIN-14.

    UPC-A and EAN-8 are padded with leading zeros (the same number in GTIN form), so a
    product scanned as UPC-A and typed as EAN-13 is one row. Raises ValueError for anything
    else: wrong length, letters, or a wrong check digit.
    """
    digits = re.sub(r"[\s-]", "", code or "")
    if not digits.isdigit() or len(digits) not in _BARCODE_LENGTHS:
        raise ValueError(f"not a barcode: {code!r}")
    if not has_valid_check_digit(digits):
        raise ValueError(f"wrong check digit: {code!r}")
    return digits.zfill(_GTIN13) if len(digits) < _GTIN13 else digits


def has_valid_check_digit(digits: str) -> bool:
    """GS1 check digit: weights 3 and 1 from the right, the last digit makes it a multiple of 10."""
    body, check = digits[:-1], int(digits[-1])
    total = sum(int(d) * (3 if i % 2 == 0 else 1) for i, d in enumerate(reversed(body)))
    return (10 - total % 10) % 10 == check


def upce_to_upca(code: str) -> str:
    """Expand an 8-digit UPC-E (number system 0 or 1) to its 12-digit UPC-A.

    An 8-digit code alone cannot tell UPC-E from EAN-8; the scanner knows the format and
    expands UPC-E with this before calling the import (ADR 0032, item 8). The UPC-A then
    goes through ``normalise_barcode``, which checks the digit. Raises ValueError for
    anything that is not 8 digits with number system 0 or 1.
    """
    digits = re.sub(r"[\s-]", "", code or "")
    if not digits.isdigit() or len(digits) != _UPCE_LENGTH or digits[0] not in "01":
        raise ValueError(f"not a UPC-E: {code!r}")
    system, body, check = digits[0], digits[1:7], digits[7]
    last = body[5]
    if last in "012":
        middle = body[:2] + last + "0000" + body[2:5]
    elif last == "3":
        middle = body[:3] + "00000" + body[3:5]
    elif last == "4":
        middle = body[:4] + "00000" + body[4]
    else:
        middle = body[:5] + "0000" + last
    return system + middle + check


def lookup_code(barcode: str) -> str:
    """The number to ask Open Food Facts for: the GTIN-13 without the padding of an EAN-8.

    Leading zeros never change a GS1 check digit, so a UPC-A that itself starts with
    ``0000`` is also asked for in its 8-digit form. Open Food Facts files such rare codes
    under either form, and the stored row keeps the full GTIN-13 either way.
    """
    short = barcode.removeprefix(_EAN8_PADDING)
    if len(barcode) == _GTIN13 and len(short) == len(barcode) - 5 and has_valid_check_digit(short):
        return short
    return barcode


# ---------------------------------------------------------------------------
# Open Food Facts product -> lines
# ---------------------------------------------------------------------------


def parse_product(barcode: str, payload: dict[str, Any] | None) -> ParsedProduct:
    """Turn the API answer for one barcode into lines, traces and a state.

    ``payload`` is the decoded JSON of ``/api/v2/product/<code>`` or None when the product
    is not known there.
    """
    product = (payload or {}).get("product") if payload else None
    if not isinstance(product, dict) or not payload or payload.get("status") == 0:
        return ParsedProduct(barcode=barcode, state=STATE_NOT_FOUND)

    name = _text(product.get("product_name_de")) or _text(product.get("product_name"))
    base = ParsedProduct(
        barcode=barcode,
        state=STATE_NO_INGREDIENTS,
        name=name,
        brand=_first_brand(product.get("brands")),
        quantity=_text(product.get("quantity")),
        traces=traces_of(product),
        source_modified=_modified(product.get("last_modified_t")),
        serving_grams=serving_grams(product),
    )

    german = _text(product.get("ingredients_text_de"))
    if not german:
        other = _text(product.get("ingredients_text"))
        if other and product.get("lang") == "de":
            german = other  # the main text is German, only the _de copy is missing
        else:
            state = STATE_OTHER_LANGUAGE if other else STATE_NO_INGREDIENTS
            return replace(base, state=state)

    lines = split_label(german)
    if not lines:
        return base
    claim = lactose_free_claim(product, name, lines)
    if claim:
        lines = [_mark_lactose_free(line) for line in lines]
    lines = with_heat(lines, product.get("categories_tags") or [])
    return replace(base, state=STATE_OK, lines=lines, lactose_free_claim=claim)


def with_heat(lines: list[ProductLine], category_tags: list[object]) -> list[ProductLine]:
    """Mark lines ``heated`` that the product's making heats (ADR 0071 for scanned products).

    A product whose Open Food Facts category is heated when made (apple sauce, passata) heats
    every line; otherwise only a line that names such a food ("Tomatenmark" in a ketchup) is
    heated. Everything else stays ``unknown``: nothing turns heated by guessing.
    """
    whole = isinstance(category_tags, list) and is_heated_category(category_tags)
    return [
        replace(line, heat=HEATED) if whole or is_heated_product(line.canonical_name) else line
        for line in lines
    ]


def split_label(text: str) -> list[ProductLine]:
    """Split a German ingredient list along its structure.

    Top-level ingredients are separated by commas or semicolons; the ingredients inside the
    brackets of a compound ingredient ("Gewürze (Pfeffer, Muskat)") become lines of their
    own, marked ``nested``, at any depth ("Schokolade (Zucker, Emulgator (Sojalecithin))").
    The compound itself stays a line too, without the brackets. Nothing is dropped except a
    bracket part that only qualifies its parent ("Milch (3,5 % Fett)").
    """
    return _split(_LEAD_IN.sub("", text.strip().rstrip(".")), nested=False)


def _split(text: str, *, nested: bool) -> list[ProductLine]:
    lines: list[ProductLine] = []
    smallest: float | None = None
    for part, inner in _top_level(text):
        if nested and _QUALIFIER.match(part):
            continue
        line = _line(part, nested=nested)
        share = _BRACKET_SHARE.match(inner)
        if share and line is not None and line.percent is None:
            percent = float(share.group(1).replace(",", "."))
            if _is_share(line, percent, smallest):
                line = replace(line, percent=percent)
        if line is not None:
            lines.append(line)
            if line.percent is not None and not nested:
                smallest = line.percent if smallest is None else min(smallest, line.percent)
        if inner and not share:
            lines.extend(_split(inner, nested=True))
    return lines


def _is_share(line: ProductLine, percent: float, smallest: float | None) -> bool:
    """A bare bracket percentage counts as the line's share only when it can be one.

    Not when it is above a share printed before it (labels go by descending weight) and not on
    dairy or fats, which print their fat content that way ("Joghurt (3,5 %)"). Otherwise it
    stays a qualifier: a missing share leaves the bound higher, never lower.
    """
    if smallest is not None and percent > smallest:
        return False
    return not _FAT_BEARING.search(line.raw)


def traces_of(product: dict[str, Any]) -> list[str]:
    """Trait names of the "may contain" list, sorted, without duplicates."""
    tags = product.get("traces_tags") or []
    return sorted({_TRACE_TRAITS[t] for t in tags if isinstance(t, str) and t in _TRACE_TRAITS})


def lactose_free_claim(product: dict[str, Any], name: str, lines: list[ProductLine]) -> bool:
    """ADR 0032, item 9: the label tag, the product name or lactase in the list."""
    labels = product.get("labels_tags") or []
    if any(label in _LACTOSE_FREE_LABELS for label in labels if isinstance(label, str)):
        return True
    if _LACTOSE_FREE_WORDS.search(name or ""):
        return True
    return any(_LACTASE.search(line.raw) for line in lines)


# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------


def _top_level(text: str) -> list[tuple[str, str]]:
    """Parts separated at bracket depth 0, each with the text inside its first bracket."""
    parts: list[tuple[str, str]] = []
    depth = 0
    current: list[str] = []
    inner: list[str] = []
    for index, char in enumerate(text):
        if char in "([":
            depth += 1
            if depth == 1:
                continue
        elif char in ")]":
            depth = max(0, depth - 1)
            if depth == 0:
                inner.append(",")
                continue
        if depth == 0 and char in _SEPARATORS and not _decimal_comma(text, index):
            parts.append(("".join(current), "".join(inner)))
            current, inner = [], []
            continue
        (inner if depth > 0 else current).append(char)
    parts.append(("".join(current), "".join(inner)))
    return [(p.strip(), i.strip(", ")) for p, i in parts if p.strip() or i.strip(", ")]


def _decimal_comma(text: str, index: int) -> bool:
    """ "3,5 %": a comma between two digits is a decimal comma, not a separator."""
    return (
        text[index] == ","
        and 0 < index < len(text) - 1
        and text[index - 1].isdigit()
        and text[index + 1].isdigit()
    )


def _line(part: str, *, nested: bool) -> ProductLine | None:
    raw = " ".join(part.replace("_", "").split()).strip(" .:*")
    if not raw:
        return None
    percent = None
    match = _PERCENT.search(raw)
    if match:
        before, after = raw[: match.start()], raw[match.end() :].strip(" ,.")
        # "Haselnüsse mind. 13 %" is a lower bound and "Vollmilch 3,5 % Fett" a fat content:
        # only a percentage that ends the line without a qualifier in front is its share (13d).
        if not _NOT_EXACT.search(before) and not after:
            percent = float(match.group(1).replace(",", "."))
        raw = (before + " " + after).strip(" ,.")
        raw = " ".join(raw.split())
    if not raw or raw.isdigit():
        return None
    name = additive_name(parse_ingredient(raw).name or raw.lower())
    return ProductLine(raw=raw, canonical_name=name, percent=percent, nested=nested)


def _mark_lactose_free(line: ProductLine) -> ProductLine:
    if _LACTOSE_FREE_LINE.search(line.raw):
        return line  # the line already carries its own qualifier
    return replace(line, raw=line.raw + LACTOSE_FREE_MARK)


def _text(value: object) -> str:
    return " ".join(value.split()) if isinstance(value, str) else ""


def _first_brand(value: object) -> str:
    return _text(value).split(",")[0].strip()


def _modified(value: object) -> str | None:
    if not isinstance(value, int) or value <= 0:
        return None
    from datetime import UTC, datetime  # noqa: PLC0415 -- only for this conversion

    return datetime.fromtimestamp(value, UTC).date().isoformat()
