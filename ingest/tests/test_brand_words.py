"""Shop brands in front of an ingredient leave the canonical name (accuracy audit 2026-12-10)."""

import pytest

from daolicious_ingest.brand_words import drop_brands
from daolicious_ingest.parse_ingredients import parse_ingredient


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("1 Glas Betty Bossi Pesto alla Genovese", "pesto alla genovese"),
        ("200 g Fine Food Sablé pur beurre", "sablé pur beurre"),
        ("1 l Coop Naturaplan Milch", "milch"),
        ("150 g M-Classic Rahmquark", "rahmquark"),
        ("100 g Pro Montagna® Bergkäse", "bergkäse"),
        ("3 cl Bols Blue Curaçao", "blue curaçao"),
        ("200 g Karma Tofu", "tofu"),
        ("2 EL Knorr Gemüsebrühe", "gemüsebrühe"),
        # A brand in brackets already went with the bracket rule.
        ("1 Glas Pesto (Betty Bossi)", "pesto"),
    ],
)
def test_brand_in_front_leaves_the_name(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    "name",
    [
        "karma",  # nothing but the brand: keep it, an empty name says less
        "karmakuchen",  # a brand only as a whole word
        "kokosmilch",
        "milch von coop",  # only in front
        "aha! milch",  # free-from lines keep their brand (it carries the meaning)
    ],
)
def test_other_names_stay(name: str) -> None:
    assert drop_brands(name) == name


def test_several_brands_in_front_all_go() -> None:
    assert drop_brands("coop naturaplan bio rahm") == "bio rahm"
