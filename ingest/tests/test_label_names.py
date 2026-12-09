"""Canonical names of label lines with an additive class or an E number (ADR 0032, item 2)."""

from __future__ import annotations

import pytest

from daolicious_ingest.label_names import additive_name
from daolicious_ingest.products import split_label


@pytest.mark.parametrize(
    ("name", "expected"),
    [
        ("säuerungsmittel: citronensäure", "citronensäure"),
        ("säuerungsmittel citronensäure", "citronensäure"),
        ("konservierungsstoffe: kaliumsorbat", "kaliumsorbat"),
        ("emulgatoren: sojalecithine", "sojalecithine"),
        ("süssungsmittel: sucralose", "sucralose"),
        ("süßungsmittel sucralose", "sucralose"),
        ("antioxidationsmittel: e 300", "e300"),
        ("e 330", "e330"),
        ("E-471", "e471"),
        ("e150d", "e150d"),
    ],
)
def test_class_and_e_number_spacing_are_dropped(name: str, expected: str) -> None:
    assert additive_name(name) == expected


@pytest.mark.parametrize(
    "name",
    [
        "emulgator",  # only the class, its contents follow in brackets
        "farbstoff:",
        "zucker",
        "säuerungsmittelfreier essig",  # the class word inside another word
        "eier",
    ],
)
def test_other_names_stay(name: str) -> None:
    assert additive_name(name) == name.strip(" :")


def test_label_lines_keep_the_printed_text_and_get_the_additive_name() -> None:
    lines = split_label(
        "Wasser, Zucker, Säuerungsmittel: Citronensäure, Antioxidationsmittel E 300"
    )
    assert [(line.raw, line.canonical_name) for line in lines] == [
        ("Wasser", "wasser"),
        ("Zucker", "zucker"),
        ("Säuerungsmittel: Citronensäure", "citronensäure"),
        ("Antioxidationsmittel E 300", "e300"),
    ]


def test_a_class_with_bracketed_contents_stays_the_compound_line() -> None:
    lines = split_label("Emulgatoren (E 471, Sojalecithin), Salz")
    assert [(line.raw, line.canonical_name, line.nested) for line in lines] == [
        ("Emulgatoren", "emulgatoren", False),
        ("E 471", "e471", True),
        ("Sojalecithin", "sojalecithin", True),
        ("Salz", "salz", False),
    ]
