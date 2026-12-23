"""Tests for cooking_context.py — cooking context per recipe line."""

import pytest

from daolicious_ingest.cooking_context import (
    ALL_CONTEXTS,
    ANY,
    BAKING,
    RAW_TOPPING,
    SAUCE,
    SEARING,
    context_from_line,
    detect_context,
)
from daolicious_ingest.parse_ingredients import parse_ingredient

# ─── Line hints ──────────────────────────────────────────────────────────────


@pytest.mark.parametrize(
    ("line", "expected"),
    [
        ("2 EL Butter zum Anbraten", SEARING),
        ("Öl, zum Braten", SEARING),
        ("Butterschmalz zum Frittieren", SEARING),
        ("Butter für die Form", BAKING),
        ("Öl fürs Blech", BAKING),
        ("Margarine zum Einfetten", BAKING),
        ("50 g Parmesan, zum Bestreuen", RAW_TOPPING),
        ("Petersilie zum Garnieren", RAW_TOPPING),
        ("Schnittlauch für das Topping", RAW_TOPPING),
        ("1 Schuss Rotwein zum Ablöschen", SAUCE),
        ("200 g Crème fraîche für die Sauce", SAUCE),
        ("Joghurt für das Dressing", SAUCE),
        ("Butter für den Teig", BAKING),
        ("Butter für den Boden", BAKING),
        ("Joghurt für den Dip", SAUCE),
        ("Petersilie zur Garnitur", RAW_TOPPING),
        ("Kräuter zur Deko", RAW_TOPPING),
        ("Butter fuer die Form", BAKING),
        ("Kartoffeln für die Bratkartoffeln", None),
        ("200 g Crème fraîche", None),
        ("200 ml Sahne zum Aufschlagen", RAW_TOPPING),
        ("", None),
    ],
)
def test_context_from_line(line: str, expected: str | None) -> None:
    assert context_from_line(line) == expected


def test_line_hint_wins_over_instructions() -> None:
    instructions = ["Den Teig kneten und die Butter einarbeiten. Im Ofen backen."]
    assert detect_context("Butter zum Anbraten", "butter", instructions) == SEARING


# ─── Instructions ────────────────────────────────────────────────────────────


def test_searing_from_instructions() -> None:
    instructions = [
        "Zwiebeln schälen und würfeln.",
        "Butter in einer Pfanne erhitzen und die Zwiebeln darin glasig anschwitzen.",
    ]
    assert detect_context("1 EL Butter", "butter", instructions) == SEARING


def test_baking_from_instructions() -> None:
    instructions = [
        "Backofen auf 180 °C vorheizen.",
        "Mehl, Zucker und weiche Butter zu einem Teig kneten.",
        "Den Teig 30 Minuten backen.",
    ]
    assert detect_context("125 g Butter", "butter", instructions) != RAW_TOPPING


def test_sauce_from_instructions() -> None:
    instructions = [
        "Zucchini in der Pfanne braten.",
        "Hitze reduzieren, Crème fraîche einrühren und kurz aufwärmen.",
    ]
    assert detect_context("150 g Crème fraîche", "crème fraîche", instructions) == SAUCE


def test_deglazing_is_sauce() -> None:
    instructions = ["Das Fleisch scharf anbraten.", "Mit Rotwein ablöschen und einköcheln lassen."]
    assert detect_context("200 ml Rotwein", "rotwein", instructions) == SAUCE


def test_raw_topping_from_instructions() -> None:
    instructions = [
        "Die Pasta mit der Sauce vermengen.",
        "Vor dem Servieren mit Parmesan bestreuen.",
    ]
    assert detect_context("30 g Parmesan", "parmesan", instructions) == RAW_TOPPING


def test_not_mentioned_is_any() -> None:
    instructions = ["Alles in der Pfanne braten."]
    assert detect_context("1 EL Butter", "butter", instructions) == ANY


def test_no_instructions_is_any() -> None:
    assert detect_context("1 EL Butter", "butter", []) == ANY


def test_tie_is_any() -> None:
    # One searing hit, one baking hit -> ambiguous -> conservative ANY.
    instructions = [
        "Butter in der Pfanne zerlassen.",
        "Die restliche Butter unter den Teig kneten.",
    ]
    assert detect_context("100 g Butter", "butter", instructions) == ANY


def test_longer_ingredient_name_is_not_counted() -> None:
    # "buttermilch" must not count as a mention of "butter".
    instructions = ["Buttermilch in die Sauce rühren und köcheln lassen."]
    assert detect_context("1 EL Butter", "butter", instructions) == ANY


def test_word_start_only() -> None:
    # "öl" must not match inside "rapsöl"/"köcheln".
    instructions = ["Rapsöl in die Sauce geben und köcheln lassen."]
    assert detect_context("Öl", "öl", instructions) == ANY


def test_deterministic_and_valid() -> None:
    instructions = ["Butter in der Pfanne zerlassen."]
    first = detect_context("Butter", "butter", instructions)
    assert first == detect_context("Butter", "butter", instructions)
    assert first in ALL_CONTEXTS


def test_short_name_not_matched_inside_other_word() -> None:
    # "ei" must not match "einer".
    assert detect_context("1 Ei", "ei", ["Zwiebeln in einer Pfanne anbraten."]) == ANY


def test_inflected_mention_counts() -> None:
    assert detect_context("2 Eier", "ei", ["Die Eier in der Pfanne braten."]) == SEARING


def test_melted_butter_for_cake_is_not_searing() -> None:
    instructions = [
        "Butter schmelzen und etwas abkühlen lassen.",
        "Mehl, Zucker und Eier verrühren, in die Form geben und 40 Minuten backen.",
    ]
    assert detect_context("100 g Butter", "butter", instructions) != SEARING


def test_whipped_cream_is_raw_topping() -> None:
    instructions = [
        "Die Sahne steif schlagen.",
        "Den Kuchen mit Erdbeeren belegen und mit der Sahne servieren.",
    ]
    assert detect_context("200 g Sahne", "sahne", instructions) == RAW_TOPPING


def test_half_whipped_cream_is_raw_topping() -> None:
    assert detect_context("100 ml Sahne", "sahne", ["Sahne halbsteif aufschlagen."]) == RAW_TOPPING


def test_butter_beaten_for_cake_is_not_raw_topping() -> None:
    instructions = ["Butter und Zucker schaumig schlagen, dann die Eier unterrühren."]
    assert detect_context("100 g Butter", "butter", instructions) != RAW_TOPPING


def test_butter_creamed_for_cake_is_baking_not_raw_topping() -> None:
    instructions = [
        "Butter mit Zucker schaumig aufschlagen.",
        "Mehl unterheben und 40 Minuten backen.",
    ]
    assert detect_context("125 g Butter", "butter", instructions) != RAW_TOPPING
    instructions = [
        "Weiche Butter cremig aufschlagen, Eier einzeln unterrühren, in die Form geben und backen."
    ]
    assert detect_context("125 g Butter", "butter", instructions) != RAW_TOPPING


def test_cracked_eggs_are_not_raw_topping() -> None:
    instructions = ["Eier aufschlagen und verquirlen, in der Pfanne anbraten."]
    assert detect_context("4 Eier", "ei", instructions) != RAW_TOPPING


def test_plant_cream_whipped_is_raw_topping_sour_cream_is_not() -> None:
    assert (
        detect_context("200 ml Hafersahne", "hafersahne", ["Hafersahne steif schlagen."])
        == RAW_TOPPING
    )
    assert (
        detect_context("200 g Sauerrahm", "sauerrahm", ["Sauerrahm glatt aufschlagen."])
        != RAW_TOPPING
    )


_SHAKSHUKA = [
    "Zwiebel und Paprika in Olivenöl anbraten.",
    "Tomaten dazugeben und 10 Minuten zu einer dicken Sauce einkochen.",
    "Mulden formen, Eier hineinschlagen und stocken lassen.",
]


@pytest.mark.parametrize(
    ("line", "name", "instructions"),
    [
        ("800 g Tomaten", "tomate", _SHAKSHUKA),
        ("500 g Passata", "passata", _SHAKSHUKA),
        ("1 Dose Pelati", "pelati", _SHAKSHUKA),
        (
            "4 Tomaten",
            "tomate",
            ["Tomaten köcheln.", "Die Eier aufschlagen und in die Sauce gleiten lassen."],
        ),
        ("400 g Tomaten für die Sauce", "tomate", ["Eier in die Mulden geben und pochieren."]),
        (
            "800 g Tomaten",
            "tomate",
            [_SHAKSHUKA[1], "Mit einem Löffel 4 Mulden formen und in jede Mulde ein Ei schlagen."],
        ),
        (
            "800 g Tomaten",
            "tomate",
            [_SHAKSHUKA[1], "Mulden formen und je ein Ei hineingleiten lassen."],
        ),
        (
            "800 g Tomaten",
            "tomate",
            [_SHAKSHUKA[1], "Eier auf der Tomatenmischung verteilen und stocken lassen."],
        ),
    ],
)
def test_tomato_base_with_eggs_cooked_in_it_is_the_dish_not_a_sauce(
    line: str, name: str, instructions: list[str]
) -> None:
    # Shakshuka: the core rule's example of Red; no sauce swap may apply (#433).
    assert detect_context(line, name, instructions) == ANY


@pytest.mark.parametrize(
    ("line", "name"), [("800 g Tomaten", "tomate"), ("500 g Passata", "passata")]
)
def test_eggs_in_a_pasta_dough_are_no_dish_base(line: str, name: str) -> None:
    # Fresh pasta: the flour well takes the eggs, the tomato sauce keeps its swap (#433).
    steps = [
        "Mehl auf die Arbeitsfläche geben, eine Mulde formen, "
        "die Eier hineinschlagen und zu einem Teig kneten.",
        "Tomaten mit Zwiebeln zu einer Sauce einkochen.",
        "Passata zur Sauce geben.",
        "Pasta kochen und mit der Sauce servieren.",
    ]
    assert detect_context(line, name, steps) == SAUCE


def test_eggs_do_not_touch_other_sauce_lines() -> None:
    assert (
        detect_context(
            "200 ml Sahne", "sahne", [*_SHAKSHUKA[:2], "Sahne einrühren.", _SHAKSHUKA[2]]
        )
        == SAUCE
    )


@pytest.mark.parametrize(
    "instructions",
    [
        ["Tomaten dazugeben und zu einer Sauce einkochen.", "Mit Spaghetti servieren."],
        ["Alles mischen."],
        [],
    ],
)
def test_passata_is_a_sauce_base(instructions: list[str]) -> None:
    assert detect_context("500 g Passata", "passata", instructions) == SAUCE


def test_tomato_pasta_sauce_stays_a_sauce() -> None:
    instructions = ["Zwiebel andünsten.", "Tomaten dazugeben und zu einer Sauce einkochen."]
    assert detect_context("800 g Tomaten", "tomate", instructions) == SAUCE


# ─── Beaten egg white (aquafaba swap, egg-white-aquafaba) ─────────────────────


def test_whipped_egg_white_in_mousse_is_raw_topping() -> None:
    steps = [
        "Schokolade schmelzen.",
        "Das Eiweiß steif schlagen, unter die Schokolade heben und kalt stellen.",
    ]
    assert detect_context("3 Eiweiß", "eiweiß", steps) == RAW_TOPPING


def test_whipped_egg_white_in_meringue_is_baking() -> None:
    steps = [
        "Eiweiss mit einer Prise Salz zu Schnee schlagen, dabei den Zucker einrieseln lassen.",
        "Tupfen auf das Backblech setzen und bei 100 Grad im Ofen trocknen.",
    ]
    assert detect_context("4 Eiweiss", "eiweiss", steps) == BAKING


def test_eischnee_line_is_whipped_by_its_name() -> None:
    steps = ["Den Eischnee vorsichtig unter die Creme heben."]
    assert detect_context("Eischnee von 2 Eiern", "eischnee von 2 eiern", steps) == RAW_TOPPING


def test_unwhipped_egg_white_keeps_keyword_count() -> None:
    # Brushing a pastry with egg white is no foam: the normal count decides.
    steps = ["Den Teig mit Eiweiß bestreichen und im Ofen backen."]
    assert detect_context("1 Eiweiß", "eiweiß", steps) == BAKING
    assert detect_context("1 Eiweiß", "eiweiß", ["Eiweiß in die Sauce einrühren."]) == SAUCE


def test_egg_white_protein_powder_is_not_whipped_white() -> None:
    steps = ["Eiweißpulver mit der Milch steif schlagen."]
    assert detect_context("30 g Eiweißpulver", "eiweißpulver", steps) != RAW_TOPPING


# ─── Nuts: the step says "Walnüsse", the line "gemahlene Walnüsse" ────────────

_NUT_CAKE = ["Mehl und {} unterheben.", "Den Teig in die Form füllen und backen."]


@pytest.mark.parametrize(
    ("line", "in_step"),
    [
        ("100 g Walnüsse", "Walnüsse zum Teig"),
        ("100 g Walnüsse, gemahlen", "Walnüsse zum Teig"),
        ("100 g gemahlene Walnüsse", "Walnüsse zum Teig"),
        ("100 g gemahlene Walnüsse", "die gemahlenen Walnüsse zum Teig"),
        ("50 g grob gehackte Walnüsse", "Walnüsse zum Teig"),
        ("10 Walnüsse", "Teig mit den Walnüssen"),
        ("200 g Haselnüsse", "Haselnüsse zum Teig"),
        ("100 g gemahlene Mandeln", "Mandeln zum Teig"),
        ("100 g Walnusskerne", "Walnüsse zum Teig"),
        ("80 g Walnusshälften", "Walnüsse zum Teig"),
        ("50 g Walnussstücke", "Walnüsse zum Teig"),
        ("50 g gehackte Walnusskerne", "die Walnüsse zum Teig"),
        ("10 halbe Walnüsse", "Walnüsse zum Teig"),
        ("100 g Baumnusskerne", "Baumnüsse zum Teig"),
        ("50 g Mandelkerne", "Mandeln zum Teig"),
        ("50 g Pistazienkerne", "Pistazien zum Teig"),
    ],
)
def test_nuts_in_a_dough_are_baking_from_line_and_steps(line: str, in_step: str) -> None:
    steps = [step.format(in_step) for step in _NUT_CAKE]
    assert detect_context(line, parse_ingredient(line).name, steps) == BAKING


@pytest.mark.parametrize(
    ("name", "in_step"),
    [
        ("gemahlene mandeln", "Gemahlene Mandeln"),
        ("gemahlene mandeln", "Die gemahlenen Mandeln"),
        ("grob gehackte mandeln", "Die grob gehackten Mandeln"),
        ("grob gehackte mandeln", "Die gehackten Mandeln"),
        ("mandelkerne", "Die Mandelkerne"),
    ],
)
def test_full_name_in_a_step_beats_the_bare_noun(name: str, in_step: str) -> None:
    # The bare "Mandeln" on top are another line; these only go into the dough.
    steps = [
        f"{in_step} unter den Teig kneten.",
        "Mit Mandeln bestreuen. Mit Mandeln garnieren.",
    ]
    assert detect_context(f"100 g {name}", name, steps) == BAKING


def test_nut_flour_is_not_the_whole_nut() -> None:
    steps = ["Die Walnüsse in den Teig geben."]
    assert detect_context("100 g Walnussmehl", "walnussmehl", steps) == ANY


@pytest.mark.parametrize(
    ("name", "steps"),
    [
        ("getrocknete tomaten", ["Die Tomaten in die Sauce rühren und köcheln lassen."]),
        ("topfen", ["Den Teig in zwei Töpfen backen."]),
    ],
)
def test_other_food_is_not_a_mention(name: str, steps: list[str]) -> None:
    assert detect_context(name, name, steps) == ANY


@pytest.mark.parametrize(
    "name",
    [
        "thunfisch in öl",
        "thunfisch in olivenöl",
        "thunfisch in salzwasser",
        "thunfisch im eigenen saft",
        "thunfisch naturell aus der dose",
        "thunfisch in öl aus der dose",
    ],
)
def test_packing_words_do_not_hide_the_food_in_a_step(name: str) -> None:
    steps = ["Thunfisch beigeben und köcheln lassen."]
    assert detect_context(f"1 Dose {name}", name, steps) == SAUCE


@pytest.mark.parametrize(
    ("name", "step"),
    [
        ("getrocknete tomaten in öl", "Die Tomaten in die Sauce rühren und köcheln lassen."),
        ("heringsfilet in tomatensauce", "Das Heringsfilet in der Pfanne braten."),
    ],
)
def test_packing_words_leave_other_foods_alone(name: str, step: str) -> None:
    assert detect_context(name, name, [step]) == ANY


@pytest.mark.parametrize(
    ("line", "name", "steps"),
    [
        ("1 Dose Thunfisch", "thunfisch in olivenöl", ["Thunfisch mit dem Dressing mischen."]),
        ("1 Dose Thunfisch", "thunfisch", ["Nudeln kochen.", "Thunfisch unterrühren."]),
        ("8 Matjesfilets", "matjesfilets", ["Matjesfilets in die Sauce legen und ziehen lassen."]),
        ("Räucherlachs für das Dressing", "räucherlachs", ["Räucherlachs pürieren."]),
        ("Räucherlachs für die Sauce", "räucherlachs", []),
    ],
)
def test_kept_fish_in_a_cold_sauce_has_no_sauce_context(
    line: str, name: str, steps: list[str]
) -> None:
    assert detect_context(line, name, steps) == ANY


@pytest.mark.parametrize(
    "steps",
    [
        ["Thunfisch in die Sauce geben. Alles 5 Minuten köcheln lassen."],
        ["Die Tomatensauce aufkochen.", "Thunfisch unterrühren."],
        ["Mit Wein ablöschen, Thunfisch einrühren."],
    ],
)
def test_kept_fish_in_a_hot_sauce_keeps_the_sauce_context(steps: list[str]) -> None:
    assert detect_context("1 Dose Thunfisch", "thunfisch", steps) == SAUCE


def test_only_kept_fish_needs_a_hot_sauce() -> None:
    assert detect_context("2 EL Joghurt", "joghurt", ["Joghurt zum Dressing geben."]) == SAUCE


@pytest.mark.parametrize(
    ("line", "step", "expected"),
    [
        ("100 g Hasel- und Walnüsse", "Hasel- und Walnüsse über den Salat streuen.", RAW_TOPPING),
        ("300 g Rot- und Weisskohl", "Rot- und Weisskohl anbraten.", SEARING),
        ("300 g Rinder- und Schweinefleisch", "Rinder- und Schweinefleisch anbraten.", SEARING),
        ("300 g Rinder- und Schweinefleisch", "Das Rinderfleisch anbraten.", SEARING),
        ("2 dl Sahne und Vanillezucker", "Die Sahne steif schlagen.", RAW_TOPPING),
        # Whipping the eggs makes no topping of the cream.
        ("2 dl Sahne und Eier", "Die Eier schaumig aufschlagen.", ANY),
    ],
)
def test_a_step_that_names_one_food_of_the_line_counts(line: str, step: str, expected: str) -> None:
    assert detect_context(line, parse_ingredient(line).name, [step]) == expected


@pytest.mark.parametrize(
    "steps",
    [
        ["Den Brokkoli mit Sesamöl beträufeln. Im Ofen bei 200 Grad 20 Minuten rösten."],
        ["Den Brokkoli mit Sesamöl beträufeln.", "20 Minuten backen."],
        ["Sesamöl im Wok erhitzen und das Gemüse garen, vor dem Servieren salzen."],
        ["Den Tofu mit Sesamöl beträufeln und braten."],
        ["Vor dem Servieren das Gemüse in Sesam-Öl anbraten."],
    ],
)
@pytest.mark.parametrize("line", ["2 EL Sesamöl", "2 EL Sesamöl zum Beträufeln"])
def test_sesame_oil_that_gets_hot_is_no_topping(line: str, steps: list[str]) -> None:
    assert detect_context(line, "sesamöl", steps) != RAW_TOPPING


@pytest.mark.parametrize(
    "steps",
    [
        ["Das Gemüse im Wok braten und mit Sesamöl beträufeln."],
        ["Den Fisch im Ofen garen.", "Mit Sesamöl beträufeln und mit geröstetem Sesam bestreuen."],
        ["Nach dem Braten mit Sesamöl beträufeln."],
        ["Mit Sesamöl beträufeln, nicht mehr erhitzen."],
    ],
)
@pytest.mark.parametrize("name", ["sesamöl", "geröstetes sesamöl"])
def test_sesame_oil_that_stays_cold_is_a_topping(name: str, steps: list[str]) -> None:
    assert detect_context(f"1 TL {name} zum Beträufeln", name, steps) == RAW_TOPPING


def test_sesame_oil_without_a_line_hint_reads_its_step() -> None:
    steps = ["Die Nudeln kochen, abgiessen und mit Sesamöl beträufeln."]
    assert detect_context("1 TL Sesamöl", "sesamöl", steps) == RAW_TOPPING


def test_only_sesame_oil_has_to_stay_cold() -> None:
    steps = ["Mit Käse bestreuen. Vor dem Essen erhitzen."]
    assert detect_context("50 g Käse", "käse", steps) == RAW_TOPPING


@pytest.mark.parametrize(
    ("line", "steps", "expected"),
    [
        ("Sahne, Vanillezucker", ["Die Sahne steif schlagen."], RAW_TOPPING),
        ("Vanillezucker, Sahne", ["Die Sahne steif schlagen."], RAW_TOPPING),
        ("Sahne, Eier", ["Sahne steif schlagen, Eier in den Teig kneten."], RAW_TOPPING),
        # The eggs are whipped, not the cream.
        ("Sahne, Eier", ["Eier aufschlagen, Sahne in die Sauce einrühren."], SAUCE),
        ("2 Eiweiss, Zucker", ["Eiweiss steif schlagen.", "Im Ofen backen."], BAKING),
        ("Zucker und Eiklar", ["Eiklar steif schlagen."], RAW_TOPPING),
        ("100 g Butter, Mehl", ["Mit der Butter die Form einfetten."], BAKING),
        ("2 Zwiebeln, Tomaten", ["Die Zwiebeln anbraten."], SEARING),
        ("2 Tomaten, Zwiebeln", ["Die Zwiebeln anbraten."], SEARING),
        ("Butter und Mehl", ["Mit der Butter die Form einfetten."], BAKING),
        # Salt says nothing about the butter next to it.
        ("Butter, Salz", ["Das Gemüse mit Salz bestreuen."], ANY),
        ("Thunfisch, Zwiebeln", ["Zwiebeln in der Sauce köcheln.", "Thunfisch dazu."], SAUCE),
        ("laktosefreie Sahne", ["Die Sahne steif schlagen."], RAW_TOPPING),
    ],
)
def test_every_food_of_a_line_gives_its_context(line: str, steps: list[str], expected: str) -> None:
    assert detect_context(line, parse_ingredient(line).name, steps) == expected
