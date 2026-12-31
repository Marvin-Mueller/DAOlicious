"""Lines that stand for a step's food under another word of its family (``listed_as``)."""

from __future__ import annotations

import pytest

from daolicious_ingest.known_foods import read_data
from daolicious_ingest.mentioned_foods import mentioned_foods


def _called(steps: str, lines: tuple[str, ...], title: str = "Pfanne") -> list[str]:
    return [m["called"] for m in mentioned_foods(title, lines, [steps])]


@pytest.mark.parametrize("article", ["Ein", "Eine", "Einen", "Einem", "Einer", "Eines"])
@pytest.mark.parametrize(
    ("step", "food"),
    [
        ("Das Ei unterrühren.", "Ei"),
        ("2 Eier unterrühren.", "Eier"),
        ("Das Rührei dazugeben.", "Rührei"),
    ],
)
def test_no_form_of_the_article_is_an_egg(article: str, step: str, food: str) -> None:
    assert _called(step, ("200 g Reis", f"{article} Bund Petersilie")) == [food]
    assert _called(step, ("200 g Reis", f"Petersilie, {article.lower()} Bund")) == [food]


@pytest.mark.parametrize(
    ("listed", "step"),
    [
        ("5 dl Gemüsebouillon", "Gemüsebrühe"),
        ("5 dl Instantbrühe", "Gemüsebrühe"),
        ("1 EL gekörnte Brühe", "Gemüsebrühe"),
        ("1 Brühwürfel", "Gemüsebrühe"),
        ("5 dl Bouillon", "Gemüsebrühe"),
        ("1 TL Bouillonpulver", "Gemüsebouillon"),
        ("5 dl Bouillon", "Gemüsebouillon"),
        ("5 dl Hühnerbouillon", "Hühnerbrühe"),
        ("5 dl Rindsbouillon", "Rinderbrühe"),
        ("5 dl Hühnerbrühe", "Geflügelbrühe"),
        ("5 dl Gemüsefond", "Brühe"),
        ("1 Bouillonwürfel", "Bouillon"),
        ("5 dl Hühner-Bouillon", "Hühnerbrühe"),
        ("5 dl Rinder-Fond", "Rinderbrühe"),
        ("5 dl Rinder-Brühe", "Rinder-Brühe"),
        ("5 dl Gemüse-Brühe", "Gemüsebouillon"),
        ("1 TL Gemüsebrühepulver", "Gemüsebrühe"),
        ("1 TL Gemüsebrühenpulver", "Gemüsebrühe"),
        ("1 TL Hühnerbrühepulver", "Hühnerbrühe"),
        ("1 Gemüsebrühewürfel", "Gemüsebouillon"),
        ("5 dl Rindsuppe", "Rinderbrühe"),
        ("5 dl Gemüsesuppe", "Gemüsebrühe"),
    ],
)
def test_a_broth_of_the_list_is_the_broth_of_the_step(listed: str, step: str) -> None:
    assert _called(f"Mit {step} ablöschen.", ("200 g Reis", listed)) == []


@pytest.mark.parametrize(
    ("listed", "step"),
    [
        ("5 dl Gemüsebouillon", "Hühnerbrühe"),
        ("5 dl Hühnerbouillon", "Gemüsebrühe"),
        ("5 dl Hühnerbouillon", "Rinderbrühe"),
        ("5 dl Bouillon", "Hühnerbrühe"),
        ("5 dl Hühner-Bouillon", "Rinderbrühe"),
        ("5 dl Hühner-Bouillon", "Gemüsebrühe"),
        ("1 TL Hühnerbrühepulver", "Gemüsebrühe"),
        ("5 dl Tomatensuppe", "Gemüsebrühe"),
        ("2 EL Mehl", "Gemüsebrühe"),
    ],
)
def test_a_broth_of_another_animal_stays_a_food_of_its_own(listed: str, step: str) -> None:
    assert _called(f"Mit {step} ablöschen.", ("200 g Reis", listed)) == [step]


@pytest.mark.parametrize(
    ("listed", "step"),
    [
        ("2 EL Miso", "Die Misopaste einrühren."),
        ("2 EL Misopaste", "Das Miso einrühren."),
        ("1 TL Worcestersauce", "Worcestershiresauce zugeben."),
        ("1 TL Worcestershire-Sauce", "Worcestersauce zugeben."),
        ("1 EL Fischsoße", "Fischsauce zugeben."),
        ("1 EL Austernsauce", "Die Austernsosse zugeben."),
        ("1 EL Hoisinsauce", "Die Hoisinsosse zugeben."),
        ("1 EL Garnelenpaste", "Die Krabbenpaste zugeben."),
    ],
)
def test_another_spelling_of_a_bought_sauce_is_the_same_sauce(listed: str, step: str) -> None:
    assert _called(step, ("200 g Reis", listed)) == []


def test_fish_is_no_fish_sauce_and_one_sauce_not_the_other() -> None:
    assert _called("Fischsauce zugeben.", ("300 g Fisch",)) == ["Fischsauce"]
    assert _called("Fischsauce zugeben.", ("1 EL Austernsauce",)) == ["Fischsauce"]


_SHAPES = [
    "Ramen", "Udon", "Soba", "Somen", "Spirelli", "Tortiglioni", "Reginette", "Cavatelli",
    "Paccheri", "Risoni", "Müscheli",
]  # fmt: skip


@pytest.mark.parametrize("general", ["Nudeln", "Pasta", "Teigwaren"])
@pytest.mark.parametrize("shape", [*_SHAPES, "Lasagneblätter"])
def test_the_noodles_of_the_step_are_the_shape_of_the_list(shape: str, general: str) -> None:
    assert _called(f"Die {general} kochen.", ("1 Zucchini", f"200 g {shape}")) == []


@pytest.mark.parametrize("shape", _SHAPES)
def test_a_shape_that_explains_the_noodles_brings_its_own_warning(shape: str) -> None:
    """Or the line would take the warning of the step away and give none itself."""
    entries = next(
        v for v in read_data("traits.json").values() if isinstance(v, list) and len(v) > 100
    )
    plain = shape.lower().replace("ü", "ue")

    assert [e["key"] for e in entries if e["key"] in plain and "contains" in e] != []


@pytest.mark.parametrize("general", ["Nudeln", "Pasta", "Teigwaren"])
@pytest.mark.parametrize(
    "line", ["400 g glutenfreie Bavette", "Bavette (glutenfrei)", "Glutenfreie Lasagneblätter"]
)
def test_gluten_free_noodles_of_an_unknown_shape_are_the_noodles(line: str, general: str) -> None:
    assert _called(f"Die {general} kochen.", ("1 Zucchini", line)) == []
    assert _called("Kochen.", ("1 Zucchini", line), title=f"{general} mit Zucchini") == []


@pytest.mark.parametrize(
    "line",
    ["400 g Bavette", "2 EL glutenfreies Mehl", "1 glutenfreies Brot", "glutenfreie Sojasauce"],
)
def test_other_lines_leave_the_noodles_to_the_step(line: str) -> None:
    assert _called("Die Nudeln kochen.", ("1 Zucchini", line)) == ["Nudeln"]


@pytest.mark.parametrize(
    "line",
    [
        "1 EL glutenfreie Würzmischung", "1 Glas glutenfreie Sauce", "glutenfreie Fertigsauce",
        "200 g glutenfreie Backmischung", "glutenfreie Fertigmischung", "glutenfreie Streuwürze",
        "glutenfreies Bindemittel", "glutenfreier Saucenbinder", "50 g glutenfreie Stärke",
        "1 glutenfreier Teig", "1 glutenfreier Kuchenboden", "glutenfreier Mix",
        "Soße (glutenfrei)", "2 EL glutenfreie Bavette", "1 Prise glutenfreie Bavette",
    ],
)  # fmt: skip
def test_a_gluten_free_mix_sauce_or_spoonful_is_no_noodle(line: str) -> None:
    assert _called("Die Nudeln kochen und mischen.", ("1 Zwiebel", line)) == ["Nudeln"]
    assert _called("Mischen.", ("1 Zwiebel", line), "Nudelsalat") == ["Nudel"]
    assert _called("Die Pasta kochen.", ("400 g Bavette", line)) == ["Pasta"]


@pytest.mark.parametrize("line", ["400 g glutenfreie Spirelli", "Tortiglioni (glutenfrei)"])
def test_gluten_free_noodles_of_a_known_shape_are_the_noodles(line: str) -> None:
    assert _called("Die Nudeln kochen und mischen.", ("1 Zwiebel", line), "Nudelsalat") == []


@pytest.mark.parametrize(
    ("title", "food"),
    [
        ("Erdnusseintopf", "Erdnuss"),
        ("Linseneintopf", "Linsen"),
        ("Bohneneintopf", "Bohnen"),
        ("Fischeintopf", "Fisch"),
        ("Tomateneintopf", "Tomaten"),
        ("Pilzeintopf", "Pilz"),
    ],
)
def test_a_stew_names_its_food_whole(title: str, food: str) -> None:
    assert _called("Kochen.", ("400 g Reis", "2 Rüebli"), title=title) == [food]
