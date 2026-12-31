"""Tests for the foods a sentence names and what the ingredient list has for them."""

from __future__ import annotations

import pytest

from daolicious_ingest.departments import normalize
from daolicious_ingest.step_foods import unlisted_foods


def _asked(sentence: str, listed: str, dish: str = "") -> list[str]:
    return unlisted_foods(sentence, set(normalize(listed).split()), normalize(dish).split())


@pytest.mark.parametrize(
    ("sentence", "listed"),
    [
        ("Crème fraîche unterrühren.", "Creme fraiche"),
        ("Den Hefeteig gehen lassen.", "Mehl Hefe"),
        ("Den Blätterteig ausrollen.", "Blätterteigplatten"),
        ("Die Nudeln abgiessen.", "Spaghetti"),
        ("Den Käse darüberstreuen.", "Parmesan"),
        ("Den Quark verrühren.", "Magerquark"),
        ("Mit Brühe ablöschen.", "Gemüsebouillon"),
        ("Den Fisch anbraten.", "Lachsfilet"),
        ("Das Poulet anbraten.", "Hähnchenbrust"),
        ("Zimt und Mais dazu.", "Zimtstange Maiskörner"),
        ("Den Safranreis anrichten.", "Safran Reis"),
        ("Das Eigelb verquirlen, Eischnee unterheben.", "Eier"),
        ("Die Apfelspalten verteilen.", "4 Äpfel"),
        ("Die Nüsse hacken.", "1 Haselnuss"),
        ("Mit Muskatnuss abschmecken.", "Muskat"),
        ("Die Paprikaschote entkernen.", "1 rote Paprika"),
        ("Die Lasagneblätter einschichten.", "Lasagneplatten"),
        ("Die Lasagneplatten einschichten.", "Lasagneblätter"),
        ("Die Arbeitsfläche mit Mehl bestäuben.", "Weizenmehl Reismehl"),
        ("Die Arbeitsfläche mit Mehl bestäuben.", "Dinkelmehl"),
    ],
)
def test_the_list_has_it_under_another_name(sentence: str, listed: str) -> None:
    assert _asked(sentence, listed) == []


@pytest.mark.parametrize(
    ("sentence", "listed", "asked"),
    [
        ("Die Milch erwärmen.", "Hafermilch", ["Milch"]),
        ("Die Butter schmelzen.", "Erdnussbutter Buttermilch", ["Butter"]),
        ("Die Buttermilch zugeben.", "Butter Milch", ["Buttermilch"]),
        ("Den Käse reiben.", "Leberkäse", ["Käse"]),
        ("Die Arbeitsfläche mit Mehl bestäuben.", "Reismehl", ["Mehl"]),
        ("Die Arbeitsfläche mit Mehl bestäuben.", "Maismehl Mandelmehl", ["Mehl"]),
        ("Das Brot rösten.", "Brötchen", ["Brot"]),
        ("Den Blätterteig ausrollen.", "Mehl", ["Blätterteig"]),
        ("Die Eier trennen.", "Eiernudeln", ["Eier"]),
        ("Crème fraîche unterrühren.", "Creme", ["Crème fraîche"]),
    ],
)
def test_a_food_that_only_sounds_like_one_of_the_list_is_asked(
    sentence: str, listed: str, asked: list[str]
) -> None:
    assert _asked(sentence, listed) == asked


def test_what_is_baked_may_be_named_after_the_dish() -> None:
    assert _asked("Die Muffins auskühlen lassen.", "Mehl", "Apfelmuffins") == []
    assert _asked("Mit Brot servieren.", "Linsen", "Linsensuppe") == ["Brot"]
