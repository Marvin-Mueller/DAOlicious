"""Foods only the steps or the title name (``mentioned_foods``, ADR 0097)."""

from __future__ import annotations

import pytest

from daolicious_ingest.mentioned_foods import mentioned_foods
from daolicious_ingest.recipe_build import build_recipe_dict


def _named(
    steps: str, lines: tuple[str, ...] = ("400 g Reis",), title: str = "Pfanne"
) -> list[str]:
    return [m["raw"] for m in mentioned_foods(title, lines, [steps])]


def test_food_only_in_the_steps_is_named_with_its_place_and_role() -> None:
    mentions = mentioned_foods(
        "Poulet mit Reis",
        ["400 g Pouletbrust", "200 g Reis"],
        ["Poulet mit Sojasauce und Butter braten.", "Mit gehackten Erdnüssen bestreuen."],
    )

    assert [(m["raw"], m["role"], m["named_in"]) for m in mentions] == [
        ("Poulet", "supporting", "step"),  # its load is the line's, so the scorer drops it
        ("Sojasauce", "supporting", "step"),
        ("Butter", "supporting", "step"),
        ("gehackten Erdnüssen", "garnish", "step"),
    ]


@pytest.mark.parametrize(
    "step",
    [
        "Reis ohne Butter kochen.",
        "Anstelle von Butter Öl nehmen.",
        "Kugeln so gross wie eine Walnuss formen.",
        "Baumnussgrosse Kugeln formen.",
        "Den Reis kochen und servieren.",
    ],
)
def test_what_a_sentence_rules_out_or_only_compares_with_is_no_food(step: str) -> None:
    assert _named(step, ("400 g Reis", "2 EL Öl")) == []


@pytest.mark.parametrize(
    ("step", "called"),
    [
        ("Mit Erdnüssen bestreuen.", "Erdnüsse"),
        ("Mit Eiern belegen.", "Eier"),
    ],
)
def test_the_name_is_the_one_a_list_would_write(step: str, called: str) -> None:
    assert [m["called"] for m in mentioned_foods("Pfanne", ["400 g Reis"], [step])] == [called]


def test_not_without_keeps_the_food() -> None:
    assert _named("Nicht ohne Butter servieren.") == ["Butter"]


@pytest.mark.parametrize(
    ("line", "step"),
    [
        ("2 dl Haferdrink", "Milch aufkochen."),
        ("2 dl Hafermilch", "Die Milch aufkochen."),
        ("50 g Margarine", "Butter schmelzen."),
        ("300 g Champignons", "Pilze anbraten."),
        ("2 dl Vollrahm", "Den Schlagrahm darunterziehen."),
        ("4 Scheiben Toastbrot", "Brotscheiben rösten."),
        ("200 g Süsskartoffeln", "Kartoffeln schälen."),
    ],
)
def test_a_line_under_its_everyday_name_covers_the_step(line: str, step: str) -> None:
    assert _named(step, (line,)) == []


@pytest.mark.parametrize(
    ("line", "step", "food"),
    [
        ("1 Prise Muskatnuss", "Mit Nüssen bestreuen.", "Nüssen"),
        ("300 g Eierschwämme", "Eier verquirlen.", "Eier"),
        ("500 g Kirschen", "Kirsch beigeben.", "Kirsch"),
        ("50 g Margarine", "Die Form mit Butter ausstreichen.", "Butter"),
    ],
)
def test_a_name_that_only_looks_alike_does_not_cover_it(line: str, step: str, food: str) -> None:
    assert _named(step, (line,)) == [food]


def test_what_the_steps_make_themselves_is_not_missing() -> None:
    assert _named("Basilikum und Öl zu einem Pesto mixen.", ("1 Bund Basilikum", "1 dl Öl")) == []
    assert _named("Die Guetzli backen.", ("200 g Mehl", "100 g Zucker")) == []
    assert _named("Die Guetzli zerbröseln.", ("2 Eier", "100 g Zucker")) == ["Guetzli"]


def test_one_listed_food_of_a_choice_is_enough() -> None:
    assert _named("Mit Butter oder Öl ausstreichen.", ("2 EL Öl",)) == []
    assert _named("Mit Brot oder Butter servieren.") == ["Brot oder Butter"]


def test_dried_beans_that_weigh_a_pastry_case_down_are_not_eaten() -> None:
    assert _named("Mit Linsen beschweren und blindbacken.", ("1 Kuchenteig",)) == []


@pytest.mark.parametrize(
    ("title", "expected"),
    [
        ("Erdnusssuppe", ["Erdnuss"]),
        ("Vegane Käsesuppe", ["Vegan Käse"]),
        ("Reissuppe", []),
        ("Tortilla de patatas", []),
        ("Milchreis", []),
    ],
)
def test_title(title: str, expected: list[str]) -> None:
    mentions = mentioned_foods(title, ["400 g Reis"], ["Alles kochen."])

    assert [m["raw"] for m in mentions] == expected
    assert all(m["named_in"] == "title" for m in mentions)


def test_grain_of_a_listed_flour_explains_the_bread_of_the_title() -> None:
    assert _named("Teig backen.", ("300 g Roggenmehl",), title="Roggenbrot") == []


def test_builder_leaves_the_lines_alone_and_can_ignore_the_title() -> None:
    raw = {"title": "Erdnuss-Poulet", "ingredients": ["400 g Poulet"], "instructions": ["Braten."]}

    with_title = build_recipe_dict("manual", "r", raw)
    without = build_recipe_dict("manual", "r", raw, title_names_foods=False)

    assert [i["raw"] for i in with_title["ingredients"]] == ["400 g Poulet"]
    assert [m["named_in"] for m in with_title["mentions"]] == ["title"]
    assert without["mentions"] == []
