"""Golden tests for the ingredient icon stamp (docs/plans/ingredient-icons.md)."""

from __future__ import annotations

import json
import re
from pathlib import Path

import pytest

from daolicious_ingest import departments, ingredient_icons
from daolicious_ingest.ingredient_icons import icon_of

_REPO = Path(__file__).resolve().parents[2]
_SPRITE = _REPO / "src" / "DAOlicious.Web" / "wwwroot" / "img" / "ingredients.svg"


@pytest.mark.parametrize(
    ("name", "raw", "icon"),
    [
        # The head of a compound decides; the longer stem wins.
        ("Cherrytomaten", None, "tomato"),
        ("Knoblauchzehen", None, "garlic"),
        ("Schlagsahne", None, "cream"),
        ("Sauerrahm", None, "tub"),
        ("Crème fraîche", None, "tub"),
        ("Saure Sahne", None, "tub"),
        ("Kokosmilch", None, "can"),
        ("Kichererbsen", None, "can"),
        ("Zuckerschoten", None, "pea"),
        ("Süsskartoffel", None, "potato"),
        ("Paprika (Gemüse)", None, "bell-pepper"),
        ("Eier", None, "egg"),
        ("Ei", None, "egg"),
        ("Pilze (allgemein)", None, "mushroom"),
        # "-frei" adjectives say what is missing.
        ("laktosefreie Sahne", None, "cream"),
        ("glutenfreie Nudeln", None, "pasta"),
        # A generic canonical name leaves the decision to the line's own words.
        ("gemüse allgemein", "1 Zwiebel, gehackt", "onion"),
        (None, "Salz und Pfeffer", "pepper"),
        # Known traps: a shorter stem must not catch them.
        ("Tomatenmark", "2 EL Tomatenmark", None),
        ("Erdnussbutter", None, None),
        ("Granatapfel", None, None),
        ("Muskatnuss", None, None),
        ("Wildschwein", None, None),
        ("Paprikapulver", "1 TL Paprika", None),
        (None, "1 TL Paprika edelsüss", None),
        ("Brei", None, None),
        ("Schnittlauch", None, None),
        (None, None, None),
    ],
)
def test_icon_of(name: str | None, raw: str | None, icon: str | None) -> None:
    assert icon_of(name, raw) == icon


def test_annotate_stamps_lines_and_substitutes() -> None:
    recipe = {
        "ingredients": [
            {"raw": "200 ml Sahne", "canonical_name": "Sahne"},
            {"raw": "2 EL Tomatenmark", "canonical_name": "Tomatenmark", "icon": "tomato"},
        ],
        "flags": [
            {
                "suggested_substitution": {"to_display": "Kokosmilch"},
                "alternatives": [
                    {"to_display": "Laktosefreier Rahm"},
                    {"to_display": "Hafercuisine"},
                ],
            }
        ],
    }
    departments.annotate(recipe)
    departments.annotate(recipe)  # idempotent

    assert recipe["ingredients"][0]["icon"] == "cream"
    assert "icon" not in recipe["ingredients"][1]  # a stale stamp goes
    flag = recipe["flags"][0]
    assert flag["suggested_substitution"]["icon"] == "can"
    assert flag["alternatives"][0]["icon"] == "cream"
    assert "icon" not in flag["alternatives"][1]


def test_vocabulary_has_no_duplicate_stem_and_folded_spelling() -> None:
    data = json.loads(
        Path(ingredient_icons.__file__).with_name("ingredient_icons.json").read_text("utf-8")
    )
    stems = [s for words in data["icons"].values() for s in words] + data["none"]
    assert len(stems) == len(set(stems))
    assert all(re.fullmatch(r"[a-z]+( [a-z]+)*", s) for s in stems), "lower case, umlauts folded"


def test_sprite_and_vocabulary_in_step() -> None:
    symbols = set(re.findall(r'<symbol id="([a-z-]+)"', _SPRITE.read_text("utf-8")))
    assert symbols == ingredient_icons.icon_ids()
