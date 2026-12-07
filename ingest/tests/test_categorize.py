"""Tests for categorize.suggest_tags (ingest-side category suggestions)."""

from __future__ import annotations

import pytest

from daolicious_ingest.categorize import CATEGORIES, source_categories, suggest_tags


@pytest.mark.parametrize(
    ("title", "expected"),
    [
        ("Kartoffelsalat mit Gurke", ["salat"]),
        ("Cremige Kürbissuppe", ["suppe"]),
        ("Linseneintopf", ["suppe"]),
        ("Saftiger Schokoladenkuchen", ["backen"]),
        ("Sachertorte", ["backen"]),
        ("Tiramisu", ["dessert"]),
        ("Vanilleeis", ["dessert"]),
        ("Basilikum-Pesto", ["sauce"]),
        ("Kartoffelpüree", ["beilage"]),
        ("Bircher Müsli", ["fruehstueck"]),
        ("Beeren-Smoothie", ["getraenk"]),
        ("Bruschetta mit Tomaten", ["vorspeise"]),
    ],
)
def test_title_words_give_category(title: str, expected: list[str]) -> None:
    assert suggest_tags(title) == expected


def test_main_dish_from_filling_ingredient() -> None:
    assert suggest_tags("Pochiertes Hähnchen", ["hähnchenschenkel", "reis"]) == ["hauptgericht"]


def test_rice_is_no_ice_cream() -> None:
    assert "dessert" not in suggest_tags("Gemüsereis", ["reis"])


def test_no_main_dish_guess_for_other_courses() -> None:
    assert suggest_tags("Nudelsalat", ["nudeln"]) == ["salat"]


def test_source_categories_count() -> None:
    assert suggest_tags("Omas Klassiker", [], ["Hauptspeise", "Backen"]) == [
        "hauptgericht",
        "backen",
    ]


def test_unknown_recipe_gets_no_category() -> None:
    assert suggest_tags("Etwas Besonderes", ["zucker"]) == []


def test_order_follows_catalogue() -> None:
    tags = suggest_tags("Salat und Suppe")
    assert tags == sorted(tags, key=CATEGORIES.index)


def test_main_dish_from_title_or_egg() -> None:
    assert suggest_tags("Pasta mit Zucchini", ["teigwaren"]) == ["hauptgericht"]
    assert suggest_tags("Shakshuka", ["tomate", "ei", "zwiebel"]) == ["hauptgericht"]
    assert suggest_tags("Gemüsereis", []) == ["hauptgericht"]


class _Page:
    def category(self) -> str:
        return "Hauptspeise, Backen"

    def keywords(self) -> list[str]:
        return ["Sommer", " "]


class _Broken:
    def category(self) -> str:
        raise ValueError

    keywords = None


def test_source_categories_reads_category_and_keywords() -> None:
    assert source_categories(_Page()) == ["Hauptspeise", "Backen", "Sommer"]
    assert source_categories(_Broken()) == []
