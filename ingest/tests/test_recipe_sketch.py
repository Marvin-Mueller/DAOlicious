"""Tests for what the page of an import shows of a recipe (no network, no API)."""

from __future__ import annotations

from daolicious_ingest.recipe_sketch import sketch


def _foods(*lines: str) -> list[tuple[str | None, str | None]]:
    found = sketch({"title": "Suppe", "ingredients": list(lines)})
    return [(food["name"], food["icon"]) for food in found["foods"]]


def test_a_food_is_its_picture_and_its_name_as_written() -> None:
    assert _foods("800 g Kartoffeln, mehlig", "1 Zitrone") == [
        ("Kartoffeln", "potato"),
        ("Zitrone", "lemon"),
    ]


def test_a_food_without_a_fitting_picture_keeps_its_name() -> None:
    assert _foods("2 EL Tomatenmark") == [("Tomatenmark", None)]


def test_minutes_and_servings_only_when_the_page_has_them() -> None:
    page = {"title": "Suppe", "ingredients": [], "total_time_minutes": 35, "servings": 4}
    assert (sketch(page)["minutes"], sketch(page)["servings"]) == (35, 4)
    assert sketch({"title": "Suppe", "ingredients": []})["minutes"] is None


def test_steps_come_along_when_the_page_has_them() -> None:
    page = {"title": "Suppe", "ingredients": [], "instructions": ["Rüsten.", "Kochen."]}
    assert sketch(page)["steps"] == ["Rüsten.", "Kochen."]
    assert sketch({"title": "Suppe", "ingredients": []})["steps"] == []
