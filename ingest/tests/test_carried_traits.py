"""Tests for what one word of a recipe carries."""

from __future__ import annotations

import pytest

from daolicious_ingest.carried_traits import carried_by
from daolicious_ingest.departments import normalize


@pytest.mark.parametrize(
    ("word", "contains"),
    [
        ("Butter", {"Milk", "Lactose"}),
        ("Vollmilch", {"Milk", "Lactose"}),
        ("Erdnüsse", {"Peanut"}),
        ("Weizenmehl", {"Gluten", "Wheat"}),
        # The longer name hides the one inside it.
        ("Butternuss", set()),
        ("Kokosnussöl", set()),
        ("Fleischkäse", {"Meat"}),
        ("Buchweizenmehl", {"Buckwheat"}),
        ("Pflanzensahne", set()),
        ("Kirschen", set()),
        ("Unbekanntes", set()),
    ],
)
def test_the_longest_name_in_a_word_counts(word: str, contains: set[str]) -> None:
    assert carried_by(normalize(word)).contains == contains


def test_what_only_some_products_hold_is_kept_apart() -> None:
    assert carried_by("pflanzensahne").may == {"Soy", "Gluten", "TreeNuts"}
