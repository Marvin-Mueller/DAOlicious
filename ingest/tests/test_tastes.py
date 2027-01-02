"""test_tastes.py -- taste tag ``hot`` per ingredient line (docs/features/kids.md point 4, "Mag es
mild")."""

from __future__ import annotations

import pytest

from daolicious_ingest.departments import annotate
from daolicious_ingest.tastes import is_hot


@pytest.mark.parametrize(
    ("name", "raw"),
    [
        ("chili", "1 Chili"),
        ("chilischote", "2 rote Chilischoten, entkernt"),
        ("chiliflocken", "1 Prise Chiliflocken"),
        ("cayennepfeffer", "1 Msp. Cayennepfeffer"),
        ("sambal oelek", "1 TL Sambal Oelek"),
        ("harissa", "1 EL Harissa"),
        ("sriracha", "Sriracha nach Belieben"),
        ("wasabi", "1 TL Wasabi"),
        ("meerrettich", "2 EL Meerrettich, frisch gerieben"),
        ("rote currypaste", "1 EL rote Currypaste"),
        ("jalapeño", "1 Jalapeño"),
        ("paprikapulver", "1 TL Paprikapulver, scharf"),
        ("", "1 red chili, sliced"),
        ("", "2 cucharadas de salsa picante"),
        ("", "1 tbsp hot sauce"),
    ],
)
def test_hot(name: str, raw: str) -> None:
    assert is_hot(name, raw)


@pytest.mark.parametrize(
    ("name", "raw"),
    [
        ("pfeffer", "Pfeffer, schwarz"),
        ("paprikapulver", "1 TL Paprikapulver, edelsüß"),
        ("paprika", "1 rote Paprika"),
        ("ingwer", "1 Stück Ingwer"),
        ("senf", "1 TL scharfer Senf"),
        ("currypulver", "1 TL Currypulver"),
        ("", "1 Flasche chilenischer Rotwein"),
        ("", ""),
    ],
)
def test_not_hot(name: str, raw: str) -> None:
    assert not is_hot(name, raw)


def test_annotate_stamps_tastes_only_on_hot_lines() -> None:
    recipe = {
        "ingredients": [
            {"raw": "1 Chili", "canonical_name": "chili"},
            {"raw": "200 g Reis", "canonical_name": "reis", "tastes": ["hot"]},
        ]
    }
    annotate(recipe)
    annotate(recipe)
    assert recipe["ingredients"][0]["tastes"] == ["hot"]
    assert "tastes" not in recipe["ingredients"][1]
