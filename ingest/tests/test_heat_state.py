"""Tests for heat_state.py -- raw or heated per recipe line (ADR 0071)."""

import pytest

from daolicious_ingest.cooking_context import (
    ANY,
    BAKING,
    RAW_TOPPING,
    SAUCE,
    SEARING,
    detect_context,
)
from daolicious_ingest.heat_state import ALL_HEAT_STATES, HEATED, RAW, UNKNOWN, detect_heat
from daolicious_ingest.parse_ingredients import parse_ingredient


def _heat(raw: str, name: str, steps: list[str]) -> str:
    return detect_heat(raw, name, detect_context(raw, name, steps), steps)


def test_apple_in_a_baked_cake_is_heated() -> None:
    steps = [
        "Äpfel schälen und in Spalten schneiden.",
        "Den Teig in die Form geben, Äpfel darauf verteilen und 40 Minuten backen.",
    ]
    assert _heat("3 Äpfel", "apfel", steps) == HEATED


def test_apple_in_a_muesli_is_unknown() -> None:
    steps = ["Haferflocken mit Joghurt mischen.", "Apfel reiben und unterheben."]
    assert _heat("1 Apfel", "apfel", steps) == UNKNOWN


def test_garnish_on_a_baked_cake_is_raw() -> None:
    steps = [
        "Teig in die Form geben und 30 Minuten backen.",
        "Den Kuchen mit Apfelscheiben garnieren.",
    ]
    assert _heat("1 Apfel zum Garnieren", "apfel", steps) == RAW


def test_fresh_fruit_after_baking_on_a_tart_is_raw() -> None:
    steps = [
        "Den Boden 20 Minuten backen.",
        "Nach dem Backen die Kirschen auf dem Boden verteilen.",
    ]
    assert _heat("200 g Kirschen", "kirsche", steps) == RAW


def test_baking_context_without_a_naming_step_stays_unknown() -> None:
    assert detect_heat("200 g Kirschen", "kirsche", BAKING, []) == UNKNOWN


def test_searing_context_without_a_naming_step_stays_unknown() -> None:
    assert detect_heat("1 Tomate", "tomate", SEARING, []) == UNKNOWN


def test_baking_context_with_a_step_that_bakes_it_is_heated() -> None:
    steps = ["Kirschen in die Form geben, Teig darüber verteilen.", "30 Minuten backen."]
    assert detect_heat("200 g Kirschen", "kirsche", BAKING, steps) == HEATED


def test_raw_topping_context_is_raw() -> None:
    assert detect_heat("1 Tomate", "tomate", RAW_TOPPING, []) == RAW


def test_apple_in_a_dressing_stays_unknown_although_the_context_is_sauce() -> None:
    steps = ["Für das Dressing Essig, Öl und den geriebenen Apfel verrühren."]
    assert detect_context("1 Apfel", "apfel", steps) == SAUCE
    assert _heat("1 Apfel", "apfel", steps) == UNKNOWN


def test_dill_in_a_dip_stays_unknown() -> None:
    steps = ["Joghurt mit Dill zu einem Dip verrühren."]
    assert _heat("1 Bund Dill", "dill", steps) == UNKNOWN


def test_tomato_simmered_in_a_sauce_is_heated() -> None:
    steps = ["Zwiebeln andünsten.", "Die Tomaten dazugeben und 20 Minuten köcheln lassen."]
    assert _heat("400 g Tomaten", "tomate", steps) == HEATED


def test_one_step_without_heat_keeps_it_unknown() -> None:
    steps = ["Die Tomaten 20 Minuten köcheln lassen.", "Mit frischen Tomaten mischen."]
    assert detect_heat("4 Tomaten", "tomate", ANY, steps) == UNKNOWN


@pytest.mark.parametrize("raw", ["2 rohe Äpfel", "1 Apfel, roh gerieben"])
def test_raw_in_the_line_wins_over_baking(raw: str) -> None:
    assert detect_heat(raw, "apfel", BAKING, ["Alles backen."]) == RAW


def test_rohrzucker_is_no_raw_sign() -> None:
    steps = ["Äpfel in die Form geben und 40 Minuten backen."]
    assert detect_heat("Äpfel mit Rohrzucker", "apfel", BAKING, steps) == HEATED


def test_no_steps_naming_it_is_unknown() -> None:
    assert detect_heat("1 Apfel", "apfel", ANY, ["Alles 10 Minuten kochen."]) == UNKNOWN


def test_always_one_of_the_states() -> None:
    assert detect_heat("", "", ANY, []) in ALL_HEAT_STATES


def test_apple_slices_on_top_of_a_baked_cake_stay_unknown() -> None:
    steps = ["Äpfel in den Teig geben und backen.", "Den Kuchen mit Apfelspalten belegen."]
    assert detect_heat("3 Äpfel", "apfel", ANY, steps) == UNKNOWN


def test_peeling_alone_is_no_raw_use() -> None:
    steps = ["Birnen schälen und würfeln.", "Die Birnen mit Zucker 10 Minuten dünsten."]
    assert detect_heat("2 Birnen", "birne", ANY, steps) == HEATED


def test_grating_and_folding_in_is_a_raw_use() -> None:
    steps = ["Birnen reiben und unterheben.", "Den Rest 10 Minuten kochen."]
    assert detect_heat("2 Birnen", "birne", ANY, steps) == UNKNOWN


def test_apples_on_the_dough_baked_in_a_later_step_are_heated() -> None:
    steps = [
        "Butter, Zucker, Eier und Mehl zu einem Teig verarbeiten und in eine Form drücken.",
        "Äpfel in Spalten schneiden und darauf verteilen.",
        "Mit Mandelblättchen bestreuen und 40 Minuten backen.",
    ]
    assert detect_heat("4 Äpfel", "apfel", ANY, steps) == HEATED


def test_fruit_on_a_base_baked_before_stays_unknown() -> None:
    steps = ["Den Boden 20 Minuten backen.", "Kirschen darauf verteilen."]
    assert detect_heat("200 g Kirschen", "kirsche", ANY, steps) == UNKNOWN


def test_prepared_pears_simmered_in_the_next_step_are_heated() -> None:
    steps = ["Birnen schälen und würfeln.", "Mit Zimt, Zucker und Wasser weich köcheln."]
    assert detect_heat("3 Birnen, reif", "birne", ANY, steps) == HEATED


def test_prepared_apple_next_to_cooked_oats_stays_unknown() -> None:
    steps = ["Äpfel waschen und reiben.", "Haferflocken in Milch kochen."]
    assert detect_heat("1 Apfel", "apfel", ANY, steps) == UNKNOWN


def test_pears_laid_raw_on_a_base_baked_blind_stay_unknown_in_baking_context() -> None:
    steps = [
        "Teig in die Form geben und blind backen.",
        "Birnen in Scheiben schneiden und auf den Teig legen.",
    ]
    assert detect_context("2 Birnen", "birne", steps) == BAKING
    assert _heat("2 Birnen", "birne", steps) == UNKNOWN


def test_apple_partly_eaten_raw_stays_unknown_in_baking_context() -> None:
    steps = [
        "Apfel in die Form geben, Teig darüber, im Ofen backen.",
        "Restlichen Apfel dazu essen.",
    ]
    assert _heat("3 Äpfel", "apfel", steps) == UNKNOWN


# Review round 3: ways a raw food must not turn heated.


def test_heat_verb_in_a_side_clause_is_not_about_the_food() -> None:
    steps = ["Während der Reis kocht, den Apfel würfeln und unterheben."]
    assert detect_heat("1 Apfel", "apfel", ANY, steps) == UNKNOWN


def test_ungekocht_is_raw() -> None:
    assert detect_heat("1 Apfel", "apfel", ANY, ["Den Apfel ungekocht unterheben."]) == RAW


def test_after_cooking_is_raw() -> None:
    steps = ["Die Milch aufkochen.", "Nach dem Kochen die Erdbeeren unterheben."]
    assert detect_heat("200 g Erdbeeren", "erdbeere", ANY, steps) == RAW


def test_a_later_step_about_another_food_does_not_carry_on() -> None:
    steps = [
        "Apfel waschen und in Stücke schneiden.",
        "Dann den Reis 20 Minuten kochen.",
        "Alles mischen.",
    ]
    assert detect_heat("1 Apfel", "apfel", ANY, steps) == UNKNOWN


def test_a_compound_alone_does_not_make_it_heated() -> None:
    steps = ["Apfelsaft mit Zucker aufkochen.", "Obst klein schneiden und alles mischen."]
    assert detect_heat("1 Apfel", "apfel", ANY, steps) == UNKNOWN


def test_raw_berries_on_a_baked_base_stay_unknown_in_baking_context() -> None:
    steps = ["Boden backen.", "Beeren darauf verteilen."]
    assert detect_heat("200 g Himbeeren", "himbeere", BAKING, steps) == UNKNOWN


def test_a_tip_about_baking_does_not_bake_the_fruit() -> None:
    steps = [
        "Den Boden backen und abkühlen lassen.",
        "Erdbeeren darauf verteilen.",
        "Tipp: Den Boden kann man gut am Vortag backen.",
    ]
    assert detect_heat("250 g Erdbeeren", "erdbeere", ANY, steps) == UNKNOWN


def test_a_bake_far_later_does_not_count() -> None:
    steps = [
        "Kirschen darauf verteilen.",
        "Sahne schlagen.",
        "Schokolade hacken.",
        "Die Guetzli backen.",
    ]
    assert detect_heat("200 g Kirschen", "kirsche", ANY, steps) == UNKNOWN


def test_shaping_is_no_dish() -> None:
    steps = ["Die Äpfel zu Kugeln formen.", "Den Rest backen."]
    assert detect_heat("2 Äpfel", "apfel", ANY, steps) == UNKNOWN


def test_prepared_apples_put_on_the_dough_and_baked_are_heated() -> None:
    steps = [
        "Äpfel schälen, entkernen und in Spalten schneiden.",
        "Auf dem Teig verteilen und 45 Minuten backen.",
    ]
    assert detect_heat("4 Äpfel", "apfel", BAKING, steps) == HEATED


def test_mixing_with_lemon_before_baking_stays_unknown() -> None:
    # A known limit: the "mischen" step vetoes, although the apples end up baked.
    steps = [
        "Äpfel mit Zitronensaft mischen.",
        "Teig in die Form geben, Äpfel darauf verteilen.",
        "45 Minuten backen.",
    ]
    assert detect_heat("4 Äpfel", "apfel", BAKING, steps) == UNKNOWN


# Review round 4: a heat verb counts only in a clause about the food.


@pytest.mark.parametrize(
    ("raw", "name", "steps"),
    [
        ("1 Apfel", "apfel", ["Den Reis kochen und den Apfel würfeln.", "Alles mischen."]),
        ("1 Apfel", "apfel", ["Den Apfel würfeln, während der Reis kocht.", "Alles mischen."]),
        ("1 Apfel", "apfel", ["Den Apfel würfeln und Reis kochen.", "Alles mischen."]),
        ("4 Tomaten", "tomate", ["Nudeln in Salzwasser kochen, Tomaten waschen und halbieren."]),
        ("1 Apfel", "apfel", ["Den Reis kochen, mit dem Apfel mischen."]),
        ("1 Apfel", "apfel", ["Apfel zerkleinern, Reis kochen."]),
    ],
)
def test_a_heat_verb_about_another_food_in_the_same_sentence_does_not_count(
    raw: str, name: str, steps: list[str]
) -> None:
    assert detect_heat(raw, name, ANY, steps) == UNKNOWN


@pytest.mark.parametrize(
    "steps",
    [
        ["Die Äpfel mit Zucker und Zimt 10 Minuten dünsten."],
        ["Die Äpfel schälen, mit Zucker weich dünsten."],
        ["Die Äpfel würfeln und 10 Minuten dünsten."],
        ["Äpfel, Zucker und Zimt zusammen weich kochen."],
    ],
)
def test_a_heat_verb_in_the_clause_about_the_food_counts(steps: list[str]) -> None:
    assert detect_heat("2 Äpfel", "apfel", ANY, steps) == HEATED


# Review round 5: a part about another food after a preposition, or a part naming the food
# after a heat clause, is a clause of its own.


@pytest.mark.parametrize(
    "steps",
    [
        ["Äpfel würfeln und in der Zwischenzeit die Kartoffeln kochen."],
        ["Äpfel würfeln und in einer Pfanne die Zwiebeln anbraten."],
        ["Äpfel würfeln und bei mittlerer Hitze den Speck braten."],
        ["Äpfel würfeln, in einem Topf Wasser zum Kochen bringen."],
        ["Äpfel in Scheiben schneiden.", "Kartoffeln kochen und mit den Äpfeln anrichten."],
    ],
)
def test_a_preposition_does_not_glue_another_food_to_the_clause(steps: list[str]) -> None:
    assert detect_heat("2 Äpfel", "apfel", ANY, steps) == UNKNOWN


@pytest.mark.parametrize(
    "steps",
    [
        ["Die Äpfel schälen und in Butter dünsten."],
        ["Die Äpfel würfeln und bei mittlerer Hitze 10 Minuten braten."],
        ["Die Äpfel schälen und mit Zucker und Zimt weich kochen."],
        ["Äpfel würfeln und in die Form geben.", "40 Minuten backen."],
    ],
)
def test_a_preposition_with_a_short_phrase_goes_on_with_the_food(steps: list[str]) -> None:
    assert detect_heat("2 Äpfel", "apfel", ANY, steps) == HEATED


@pytest.mark.parametrize(
    "steps",
    [
        ["Kürbis würfeln und mit dem Knoblauch im Rapsöl andünsten."],
        ["Kürbis vierteln, mit Rapsöl mischen und 30 Minuten im Ofen backen."],
    ],
)
def test_several_short_phrases_still_lead_to_the_heat_verb(steps: list[str]) -> None:
    assert detect_heat("1 kg Kürbis", "kürbis", ANY, steps) == HEATED


# Review round 6: an adverb or number after "und" does not glue a second object to the
# clause, and "währenddessen" and its kind open a clause of their own.


@pytest.mark.parametrize(
    "steps",
    [
        ["Äpfel würfeln und kurz den Speck braten."],
        ["Äpfel würfeln und 10 Minuten die Kartoffeln kochen."],
        ["Äpfel würfeln und darin die Zwiebeln anbraten."],
        ["Äpfel würfeln und währenddessen die Kartoffeln kochen."],
        ["Äpfel würfeln, währenddessen die Kartoffeln kochen."],
        ["Äpfel würfeln, inzwischen die Kartoffeln kochen."],
    ],
)
def test_an_adverb_does_not_glue_another_food_to_the_clause(steps: list[str]) -> None:
    assert detect_heat("2 Äpfel", "apfel", ANY, steps) == UNKNOWN


@pytest.mark.parametrize(
    "steps",
    [
        ["Die Äpfel würfeln und kurz anbraten."],
        ["Die Äpfel würfeln und 10 Minuten köcheln lassen."],
        ["Die Äpfel schälen, würfeln und weich kochen."],
        ["Die Äpfel würfeln und goldbraun braten."],
    ],
)
def test_adverbs_and_numbers_still_lead_to_the_heat_verb(steps: list[str]) -> None:
    assert detect_heat("2 Äpfel", "apfel", ANY, steps) == HEATED


def test_a_bare_noun_after_the_phrase_is_another_food() -> None:
    steps = ["Äpfel würfeln und in einer Pfanne Zwiebeln anbraten."]
    assert detect_heat("2 Äpfel", "apfel", ANY, steps) == UNKNOWN


@pytest.mark.parametrize(
    ("raw", "name"),
    [
        ("200 g Apfelmus", "apfelmus"),
        ("1 Glas Zwetschgenkompott", "zwetschgenkompott"),
        ("500 ml Passata", "passata"),
        ("2 EL Tomatenmark", "tomatenmark"),
        ("1 Dose Pelati", "pelati"),
    ],
)
def test_heated_products_are_heated_whatever_the_steps(raw: str, name: str) -> None:
    steps = ["Alles mit dem Joghurt mischen.", "Zum Schluss darüber geben und servieren."]
    assert _heat(raw, name, steps) == HEATED


@pytest.mark.parametrize(
    ("raw", "name"),
    [
        ("1 Apfel", "apfel"),
        ("200 g Konfitüre", "konfitüre"),
        ("2 Tomaten", "tomate"),
        ("1 Prise Muskat", "muskat"),
    ],
)
def test_fresh_food_and_jam_are_no_heated_products(raw: str, name: str) -> None:
    assert _heat(raw, name, ["Alles mischen."]) == UNKNOWN


_ONIONS_COOKED_APPLES_RAW = [
    "Die Zwiebeln in Butter anbraten.",
    "Die Äpfel in den Salat raspeln und mischen.",
]


@pytest.mark.parametrize("line", ["2 Äpfel, Zwiebeln", "2 Zwiebeln, Äpfel"])
def test_one_heated_food_does_not_make_the_whole_line_heated(line: str) -> None:
    name = parse_ingredient(line).name
    assert _heat(line, name, _ONIONS_COOKED_APPLES_RAW) == UNKNOWN
    raw_steps = [_ONIONS_COOKED_APPLES_RAW[0], "Die Äpfel roh in den Salat raspeln."]
    assert _heat(line, name, raw_steps) == RAW


@pytest.mark.parametrize("line", ["Äpfel, Zucker", "Zucker, Äpfel", "Äpfel und Birnen"])
def test_a_line_is_heated_when_every_food_that_counts_is(line: str) -> None:
    name = parse_ingredient(line).name
    steps = ["Die Äpfel im Topf weich kochen.", "Die Birnen im Topf weich kochen."]
    assert _heat(line, name, steps) == HEATED


def test_a_food_no_step_names_keeps_the_line_unknown() -> None:
    assert _heat("Äpfel, Birnen", "apfel und birne", ["Die Äpfel weich kochen."]) == UNKNOWN


@pytest.mark.parametrize("name", ["tomatenmark und apfel", "apfel und tomatenmark"])
def test_a_food_heated_when_made_does_not_vouch_for_the_other(name: str) -> None:
    assert _heat(name, name, ["Alles mischen."]) == UNKNOWN


@pytest.mark.parametrize(
    ("line", "step", "expected"),
    [
        ("100 g Hasel- und Walnüsse", "Hasel- und Walnüsse über den Salat streuen.", RAW),
        ("100 g Hasel- und Walnüsse", "Haselnüsse und Walnüsse über den Salat streuen.", RAW),
        ("300 g Rot- und Weisskohl", "Rot- und Weisskohl anbraten.", HEATED),
        ("300 g Rinder- und Schweinefleisch", "Rinder- und Schweinefleisch anbraten.", HEATED),
    ],
)
def test_a_step_may_shorten_the_foods_like_the_line(line: str, step: str, expected: str) -> None:
    assert _heat(line, parse_ingredient(line).name, [step]) == expected
