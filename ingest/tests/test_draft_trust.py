"""Tests for storing a read draft without a person checking it (no network, no API)."""

from __future__ import annotations

from typing import Any

import pytest

from daolicious_ingest.draft_trust import judge, words_of

TEXT = """Linsensuppe

Für 4 Personen
200g Linsen
1 Zwiebel
2 Esslöffel Olivenöl
Salz und Pfeffer

Zubereitung:
Zwiebel im Olivenöl 5 Minuten andünsten.
200 g Linsen dazugeben und 30 Minuten kochen.
#suppe #lecker
"""

DRAFT: dict[str, Any] = {
    "title": "Linsensuppe",
    "ingredients": ["200 g Linsen", "1 Zwiebel", "2 EL Olivenöl", "Salz", "Pfeffer"],
    "instructions": [
        "Zwiebel im Olivenöl 5 Minuten andünsten.",
        "200 g Linsen dazugeben und 30 Minuten kochen.",
    ],
    "servings": 4,
    "uncertain": [],
    "translated_from": None,
    "unit_origin": None,
    "source_kind": "text",
}

READING: dict[str, Any] = {
    "ingredients": DRAFT["ingredients"],
    "servings": 4,
    "handwritten": False,
    "complete": True,
}


def _photo(reading: dict[str, Any], **draft: Any) -> dict[str, Any]:
    return judge({**DRAFT, "source_kind": "photo", **draft}, "", lambda: reading)


# --- text ------------------------------------------------------------------------------


def test_text_that_says_the_same_is_sure() -> None:
    judged = judge(DRAFT, TEXT)
    assert (judged["sure"], judged["doubts"], judged["left_out"]) == (True, [], [])


def test_one_line_caption_with_a_heading_is_sure() -> None:
    text = "Zutaten für 4 Personen: 200 g Linsen, 1 Zwiebel, 2 EL Olivenöl, Salz, Pfeffer"
    assert judge({**DRAFT, "source_kind": "social"}, text)["sure"] is True


@pytest.mark.parametrize(
    ("index", "misread"),
    [
        (0, "300 g Linsen"),
        (0, "200 g Bohnen"),
        (1, "2 Zwiebel"),
        (2, "2 TL Olivenöl"),
        (2, "2 EL Öl"),
    ],
)
def test_a_line_the_text_does_not_have_is_a_doubt(index: int, misread: str) -> None:
    lines = [*DRAFT["ingredients"]]
    lines[index] = misread
    judged = judge({**DRAFT, "ingredients": lines}, TEXT)
    assert judged["sure"] is False
    assert index in judged["doubts"]


def test_amounts_mixed_up_within_one_line_are_a_doubt() -> None:
    draft = {**DRAFT, "ingredients": ["1 g Linsen", "200 Zwiebel"], "servings": None}
    assert judge(draft, "200 g Linsen, 1 Zwiebel")["doubts"] == [0, 1]


@pytest.mark.parametrize(
    "missed",
    [
        "100 ml Sahne",
        "Sellerie",
        "Etwas Sellerie zum Garnieren",
        "Bohnenkraut",
        "1 Handvoll Kräuter",
    ],
)
def test_a_line_the_draft_does_not_have_is_shown(missed: str) -> None:
    judged = judge(DRAFT, TEXT.replace("1 Zwiebel\n", f"1 Zwiebel\n{missed}\n"))
    assert judged["sure"] is False
    assert judged["left_out"] == [missed]


def test_a_food_left_out_of_a_line_is_shown() -> None:
    draft = {**DRAFT, "ingredients": DRAFT["ingredients"][:-1]}
    assert judge(draft, TEXT)["left_out"] == ["Salz und Pfeffer"]


def test_an_ingredient_named_only_in_a_step_does_not_excuse_its_line() -> None:
    text = TEXT.replace("1 Zwiebel\n", "1 Zwiebel\nButter\n").replace("im Olivenöl", "in Butter")
    steps = ["Zwiebel in Butter 5 Minuten andünsten.", DRAFT["instructions"][1]]
    assert judge({**DRAFT, "instructions": steps}, text)["left_out"] == ["Butter"]


def test_a_foreign_food_in_the_introduction_is_shown() -> None:
    intro = "Mit einem Klecks Sauerrahm noch besser"
    assert judge(DRAFT, TEXT.replace("Linsensuppe\n", f"Linsensuppe\n\n{intro}\n", 1))[
        "left_out"
    ] == [intro]


def test_a_caption_with_numbered_steps_and_its_dish_named_is_sure() -> None:
    text = TEXT.replace("Linsensuppe\n", "Die beste Linsensuppe ever!\n", 1)
    text = text.replace("Zwiebel im", "1. Zwiebel im").replace(
        "200 g Linsen d", "2. 200 g Linsen d"
    )
    assert judge(DRAFT, text)["sure"] is True


def test_a_short_step_is_no_ingredient() -> None:
    steps = ["Linsen in Wasser garen.", "Alles mischen."]
    text = TEXT[: TEXT.index("Zubereitung")] + "\n".join(steps)
    draft = {**DRAFT, "instructions": steps}
    assert judge(draft, text)["sure"] is True
    assert judge(draft, text.replace("\n", "\r\n"))["sure"] is True


def test_a_part_of_the_dish_is_no_ingredient() -> None:
    text = TEXT.replace("200g Linsen", "Für die Tomatensuppe:\n200g Linsen")
    assert judge(DRAFT, text)["sure"] is True


@pytest.mark.parametrize(
    "change",
    [
        {"uncertain": ["1 Zwiebel"]},
        {"translated_from": "en"},
        {"unit_origin": "us"},
        {"title": ""},
        {"instructions": []},
        {"servings": 6},
        {"source_kind": "generated"},
    ],
)
def test_these_always_go_to_the_person(change: dict[str, Any]) -> None:
    assert judge({**DRAFT, **change}, TEXT)["sure"] is False


def test_the_readers_own_doubt_marks_its_line() -> None:
    assert judge({**DRAFT, "uncertain": ["1 Zwiebel"]}, TEXT)["doubts"] == [1]


# --- photos ----------------------------------------------------------------------------


def test_two_readings_that_agree_are_sure() -> None:
    again = ["200g Linsen", "1 Zwiebel", "2 Esslöffel Olivenöl", "Pfeffer", "Salz"]
    assert _photo({**READING, "ingredients": again})["sure"] is True


def test_two_readings_that_differ_show_both() -> None:
    again = ["200 g Linsen", "1 Zwiebel", "2 EL Walnussöl", "Salz", "Pfeffer", "1 Ei"]
    judged = _photo({**READING, "ingredients": again})
    assert judged["sure"] is False
    assert judged["doubts"] == [2]
    assert judged["left_out"] == ["2 EL Walnussöl", "1 Ei"]


@pytest.mark.parametrize(
    "reading",
    [
        {},
        {**READING, "handwritten": True},
        {**READING, "complete": False},
        {**READING, "servings": None},
    ],
)
def test_handwriting_and_half_pages_always_go_to_the_person(reading: dict[str, Any]) -> None:
    assert _photo(reading)["sure"] is False


def test_words_and_numbers_compare_alike() -> None:
    assert words_of("1½ TL Crème") == words_of("1 1/2 Teelöffel creme")
    assert words_of("0,5 l") == words_of("0.5 Liter")
    assert words_of("1 TL") != words_of("1 EL")


@pytest.mark.parametrize(
    ("line", "step"),
    [
        ("2 EL Butter zum Braten", "2 EL Butter zum Braten in der Pfanne erhitzen."),
        ("100 ml Sahne zum Verfeinern", "Mit 100 ml Sahne zum Schluss verfeinern."),
        ("etwas Butter für die Form", "Die Form mit etwas Butter für den Boden einfetten."),
        ("2 EL Olivenöl für die Form", "Die Form mit 2 EL Olivenöl für den Boden einfetten."),
    ],
)
def test_a_line_of_the_list_is_no_step_that_holds_its_words(line: str, step: str) -> None:
    draft = {**DRAFT, "instructions": [*DRAFT["instructions"], step]}
    judged = judge(draft, TEXT.replace("1 Zwiebel\n", f"1 Zwiebel\n{line}\n") + step)
    assert judged["sure"] is False
    assert line in judged["left_out"]


@pytest.mark.parametrize(
    ("step", "asked"),
    [
        ("Zwiebel in Butter andünsten, mit Sahne ablöschen.", ["Butter", "Sahne"]),
        ("Zwiebeln und Zwiebelringe im Öl braten, mit Wasser ablöschen.", []),
        ("Das Gemüse mit Salz würzen.", []),
        ("Mit Milch aufgiessen.", ["Milch"]),
    ],
)
def test_a_food_only_a_step_names_is_asked(step: str, asked: list[str]) -> None:
    lines = [*DRAFT["ingredients"], "200 ml Kokosmilch"]
    draft = {**DRAFT, "ingredients": lines, "instructions": [step]}
    judged = judge(draft, TEXT.replace("1 Zwiebel\n", "1 Zwiebel\n200 ml Kokosmilch\n"))
    assert [food for food in judged["left_out"] if food in {"Butter", "Sahne", "Milch"}] == asked
    photo = _photo({**READING, "ingredients": lines}, ingredients=lines, instructions=[step])
    assert (photo["left_out"], photo["sure"]) == (asked, not asked)


@pytest.mark.parametrize(
    ("words", "sure"),
    [
        ("Für 4 Personen", True),
        ("Portionen: 4", True),
        ("Für 4", True),
        ("Für 2 Personen", False),
        ("4 Stunden ziehen lassen", False),
    ],
)
def test_only_the_number_of_people_confirms_the_servings(words: str, sure: bool) -> None:
    judged = judge(DRAFT, TEXT.replace("Für 4 Personen", words))
    assert (judged["sure"], judged["whole_unclear"]) == (sure, not sure)


@pytest.mark.parametrize(
    ("change", "whole"),
    [
        ({}, False),
        ({"handwritten": True}, True),
        ({"complete": False}, True),
        ({"servings": 2}, True),
    ],
)
def test_a_page_that_is_unclear_as_a_whole_says_so(change: dict[str, Any], whole: bool) -> None:
    lines = ["300 g Linsen", *DRAFT["ingredients"][1:]]
    judged = _photo({**READING, "ingredients": lines, **change})
    assert (judged["doubts"], judged["whole_unclear"]) == ([0], whole)


def test_words_sent_along_with_a_photo_are_compared_too() -> None:
    draft = {**DRAFT, "source_kind": "photo"}
    judged = judge(draft, "Dazu noch 100 g Butter", lambda: READING)
    assert (judged["sure"], judged["left_out"]) == (False, ["Dazu noch 100 g Butter"])


@pytest.mark.parametrize(
    "step",
    [
        "Einen Topf erhitzen und die Linsen darin rösten.",
        "Ein paar Minuten kochen, sobald alles weich ist, vom Herd nehmen.",
        "Sobald das Öl heiss ist, eine Zwiebel darin anbraten.",
        "Den Milchtopf mit Deckel nehmen, Butterbrotpapier und Nudelholz bereitlegen.",
        "In die Muffinform oder Brotbackform füllen, Käsereibe und Fleischwolf abwaschen.",
        "Die Linsen in Stücke drücken, herum rühren und regelmässig wenden.",
        "Die Linsensuppe mit Salz würzen, den Salat dazu reichen.",
    ],
)
def test_a_word_that_is_no_food_is_not_asked(step: str) -> None:
    text = TEXT.replace("#suppe #lecker", step)
    judged = judge({**DRAFT, "instructions": [*DRAFT["instructions"], step]}, text)
    assert (judged["sure"], judged["left_out"]) == (True, [])


@pytest.mark.parametrize(
    ("step", "asked"),
    [
        ("Einen Klecks Crème fraîche auf jeden Teller geben.", ["Crème fraîche"]),
        ("Mit creme fraiche verfeinern.", ["creme fraiche"]),
        ("Den Pak Choi und die Roten Beten dazugeben.", ["Pak Choi"]),
        ("Mit roter Bete anrichten.", ["roter Bete"]),
        ("Den Blätterteig auslegen.", ["Blätterteig"]),
        ("Hefeteig ausrollen.", ["Hefeteig"]),
        ("Mit Honig, Apfelessig und Hefe verrühren.", ["Honig", "Apfelessig", "Hefe"]),
    ],
)
def test_foods_of_two_words_doughs_and_shelf_foods_are_asked(step: str, asked: list[str]) -> None:
    judged = _photo(READING, instructions=[step])
    assert (judged["sure"], judged["left_out"]) == (False, asked)


def test_nutmeg_in_the_list_does_not_explain_nuts_in_a_step() -> None:
    lines = ["300 g Karotten", "250 g Zucker", "4 Eier", "1 Prise Muskatnuss"]
    step = "Nüsse unterheben, mit Muskatnuss würzen und backen."
    text = "\n".join(["Rüeblikuchen", "Zutaten", *lines, "Zubereitung", step])
    draft = {
        **DRAFT,
        "title": "Rüeblikuchen",
        "servings": None,
        "ingredients": lines,
        "instructions": [step],
    }
    judged = judge(draft, text)
    assert (judged["sure"], judged["left_out"]) == (False, ["Nüsse"])


HEARD = (
    "Also das ist die Linsensuppe von der Oma, für 4 Personen. Du brauchst 200 g Linsen, "
    "1 Zwiebel und 1 Prise Salz. Zuerst die Zwiebel andünsten. Dann die Linsen kochen."
)


def test_heard_text_is_no_line_the_draft_misses() -> None:
    judged = judge(DRAFT, HEARD, heard=True)
    assert judged["left_out"] == []
    assert judged["doubts"] == []
    assert judged["sure"] is False
    assert judged["whole_unclear"] is True
    assert judge(DRAFT, HEARD)["left_out"] == [HEARD]


def test_heard_text_with_amounts_as_words_doubts_no_line() -> None:
    heard = HEARD.replace("200 g", "zweihundert Gramm").replace("1 Zwiebel", "eine Zwiebel")
    assert judge(DRAFT, heard, heard=True)["doubts"] == []
    assert judge(DRAFT, heard)["doubts"] != []


def test_heard_text_keeps_the_readers_doubts_and_foods_of_the_steps() -> None:
    draft = {
        **DRAFT,
        "uncertain": ["1 Zwiebel"],
        "instructions": [*DRAFT["instructions"], "Mit Butter verfeinern."],
    }
    judged = judge(draft, HEARD, heard=True)
    assert judged["doubts"] == [1]
    assert judged["left_out"] == ["Butter"]
