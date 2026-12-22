"""A food after "mit" in the title: what the dish is about, or served with it?"""

from __future__ import annotations

import pytest

from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.title_side import dish_part, names_only_a_companion


@pytest.mark.parametrize(
    ("title", "expected"),
    [
        ("Lachs aus dem Ofen mit Zitrone", "Lachs aus dem Ofen"),
        ("Kabeljau auf Tomaten mit Oliven", "Kabeljau"),
        ("Salmon with lemon", "Salmon"),
        ("Mitternachtssuppe", "Mitternachtssuppe"),
        ("Mit Käse überbackene Tomaten", "Mit Käse überbackene Tomaten"),
    ],
)
def test_dish_part(title: str, expected: str) -> None:
    assert dish_part(title) == expected


@pytest.mark.parametrize(
    ("title", "name", "others"),
    [
        ("Lachs mit Zitrone", "zitrone", ["lachsfilet", "dill"]),
        ("Salmon with lemon", "lemon", ["salmon"]),
        ("Miesmuscheln in Weißwein", "weißwein", ["miesmuschel"]),
        # The food in front of the frame word is the dish.
        ("Kürbissuppe mit Ingwer", "ingwer", ["kürbis", "gemüsebouillon"]),
        ("Randensalat mit Meerrettich", "meerrettich", ["rande"]),
        ("Käsekuchen mit Erdbeeren", "erdbeere", ["käse", "ei"]),
        # A dish known by its own name.
        ("Brownies mit Baumnüssen", "baumnuss", ["schokolade", "mehl"]),
        ("Pancakes mit Ahornsirup", "ahornsirup", ["mehl", "milch"]),
        ("Panna cotta mit Beeren", "beere", ["rahm"]),
        ("Topfen mit Beeren", "beere", ["topfen"]),
    ],
)
def test_companion(title: str, name: str, others: list[str]) -> None:
    assert names_only_a_companion([name], title, others)


@pytest.mark.parametrize(
    ("title", "name", "others"),
    [
        # Without a connector, or named before it, the title means the food.
        ("Tomatensuppe", "tomate", ["rahm"]),
        ("Tomatensalat mit Tomatenvinaigrette", "tomate", ["zwiebel"]),
        ("Lachs mit Zitrone", "lachsfilet", ["zitrone"]),
        # Starches and frames are filled by what follows.
        ("Pasta mit Tomatensauce", "tomate", ["pasta", "pastawasser"]),
        ("Spaghetti mit Tomaten", "tomate", ["spaghetti"]),
        ("Reis mit Tomaten", "tomate", ["reis"]),
        ("Gnocchi mit Salbeibutter", "butter", ["gnocchi"]),
        ("Kuchen mit Erdbeeren", "erdbeere", ["mehl", "ei"]),
        ("Dinkelkuchen mit Zwetschgen", "zwetschge", ["dinkelmehl"]),
        ("Omelette mit Champignons", "champignon", ["ei"]),
        ("Eis mit Erdbeeren", "erdbeere", ["rahm"]),
        ("Milchreis mit Himbeeren", "himbeere", ["milchreis"]),
        # A line that only repeats the frame word names no other dish.
        ("Curry mit Tomaten", "tomate", ["currypulver", "zwiebel"]),
        ("Salat mit Tomaten", "tomate", ["salatgurke"]),
        ("Cremige Suppe mit Tomaten", "tomate", ["creme fraiche"]),
    ],
)
def test_no_companion(title: str, name: str, others: list[str]) -> None:
    assert not names_only_a_companion([name], title, others)


def _roles(title: str, lines: list[str], steps: list[str]) -> dict[str, str]:
    raw = {"title": title, "source_url": "", "ingredients": lines, "instructions": steps}
    built = build_recipe_dict("", "t", raw)
    return dict(zip(lines, (line["role"] for line in built["ingredients"]), strict=True))


def test_a_squeeze_of_lemon_is_not_the_salmon() -> None:
    roles = _roles(
        "Lachs mit Zitrone",
        ["600 g Lachsfilet", "1 Zitrone", "2 EL Olivenöl"],
        ["Den Lachs mit Öl bestreichen und backen.", "Mit Zitrone servieren."],
    )
    assert roles["600 g Lachsfilet"] == "defining"
    assert roles["1 Zitrone"] != "defining"


@pytest.mark.parametrize(
    ("title", "lines", "steps", "main"),
    [
        (
            "Gemüsecurry mit Tofu",
            ["250 g Tofu", "300 g Karotten", "2 dl Kokosmilch"],
            ["Den Tofu braten.", "Karotten und Kokosmilch zugeben und köcheln."],
            "250 g Tofu",
        ),
        (
            "Eier in Tomatensauce",
            ["4 Eier", "800 g Tomaten", "1 Zwiebel"],
            ["Die Zwiebel dünsten.", "Die Tomaten einkochen.", "Eier in die Tomaten schlagen."],
            "800 g Tomaten",
        ),
        (
            "Shakshuka mit Tomaten",
            ["4 Eier", "800 g Tomaten", "1 Zwiebel"],
            ["Die Zwiebel dünsten.", "Die Tomaten einkochen.", "Eier in die Tomaten schlagen."],
            "800 g Tomaten",
        ),
    ],
)
def test_a_companion_that_carries_the_dish_stays_defining(
    title: str, lines: list[str], steps: list[str], main: str
) -> None:
    assert _roles(title, lines, steps)[main] == "defining"
