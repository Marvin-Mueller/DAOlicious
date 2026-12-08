"""seasons.json keys are names the parser produces (ADR 0039, wish 19b).

The C# ingest matches a line's canonical name, folded, against the calendar keys. A key the
parser never writes (a plural it singularises, a missing hyphen) is dead, and a common way of
writing produce that maps to no key loses its mark. Both are checked here, on the Python side,
because the parser lives here.
"""

import json
import re
import unicodedata
from pathlib import Path

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient

SEASONS = (
    Path(__file__).resolve().parents[2] / "src" / "DAOlicious.Knowledge" / "data" / "seasons.json"
)


def _fold(text: str) -> str:
    """Same folding as TraitMatcher.Fold: umlauts, accents, every non-letter one space."""
    text = text.lower().replace("ä", "ae").replace("ö", "oe").replace("ü", "ue").replace("ß", "ss")
    text = "".join(c for c in unicodedata.normalize("NFD", text) if unicodedata.category(c) != "Mn")
    return " ".join(re.sub(r"[^a-z0-9]+", " ", text).split())


def _keys() -> list[str]:
    lines = SEASONS.read_text(encoding="utf-8").splitlines()
    data = json.loads("\n".join(line for line in lines if not line.lstrip().startswith("//")))
    return [key for item in data["regions"]["CH"]["items"] for key in item["keys"]]


FOLDED = {_fold(key) for key in _keys()}


@pytest.mark.parametrize("key", _keys())
def test_every_key_is_a_name_the_parser_writes(key):
    assert parse_ingredient(f"100 g {key}").name == key


@pytest.mark.parametrize(
    "line",
    [
        "4 Tomaten",
        "4 frische Tomaten",
        "250 g Cherrytomaten",
        "2 Zucchini",
        "3 Karotten",
        "1 Fenchelknolle",
        "1 Hokkaido-Kürbis",
        "500 g Butternut-Kürbis",
        "100 g Babyspinat",
        "1 grüne Paprika",
        "1 rote Paprikaschote",
        "500 g grüner Spargel",
        "1 Stange Lauch",
        "1 Kopf Blumenkohl",
        "2 Äpfel",
        "250 g Erdbeeren",
        "800 g Kartoffeln",
    ],
)
def test_common_ways_of_writing_produce_find_a_key(line):
    assert _fold(parse_ingredient(line).name) in FOLDED


@pytest.mark.parametrize(
    "line", ["200 g Champignons", "1 Zitrone", "2 Bananen", "1 Bund Petersilie"]
)
def test_produce_sold_all_year_or_imported_has_no_key(line):
    assert _fold(parse_ingredient(line).name) not in FOLDED
