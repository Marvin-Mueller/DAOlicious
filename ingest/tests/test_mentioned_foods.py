"""Foods only the steps or the title name (``mentioned_foods``, ADR 0097)."""

from __future__ import annotations

import pytest

from daolicious_ingest.known_foods import read_data
from daolicious_ingest.mentioned_foods import mentioned_foods
from daolicious_ingest.mentioned_words import NOODLE_RE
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
        ("Gehackten erdnüsse darüberstreuen.", "Erdnüsse"),
        ("Mit gehackten Mandeln oder Erdnüssen bestreuen.", "Mandeln oder Erdnüsse"),
        ("Mit Brot oder Butter servieren.", "Brot oder Butter"),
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
    ("lines", "step", "kind"),
    [
        (("400 g Rindfleisch", "1 EL Maisstärke"), "Mit Brot servieren.", "food"),
        (("400 g Rindfleisch", "1 EL Kartoffelstärke"), "Dazu passen Spätzli.", "food"),
        (("400 g Rindfleisch", "2 EL Reismehl"), "Mit Brot servieren.", "food"),
        (("300 g glutenfreies Mehl",), "Mit Brot servieren.", "food"),
        (("300 g glutenfreies Mehl",), "Brot im Ofen aufbacken.", "part"),
        (("50 g gemahlene Mandeln",), "Mit Brot servieren.", "food"),
        (("200 g Reis",), "Den Reis in Wasser kochen. Mit Brühe ablöschen.", "food"),
        (("200 g Beeren",), "Mit Glace servieren. Reste einfrieren.", "food"),
    ],
)
def test_what_the_recipe_could_make_but_does_not_say_so_goes_to_the_scorer(
    lines: tuple[str, ...], step: str, kind: str
) -> None:
    assert [m["kind"] for m in mentioned_foods("Pfanne", lines, [step])] == [kind]


@pytest.mark.parametrize(
    ("title", "lines", "step"),
    [
        ("Guetzli", ("200 g glutenfreies Mehl",), "Die Guetzli auskühlen lassen."),
        ("Nachmittag", ("200 g glutenfreies Mehl",), "Die Guetzli 10 Minuten backen."),
        ("Dessert", ("4 Bananen",), "Das Eis 2 Stunden gefrieren."),
        ("Suppe", ("1 Huhn",), "Das Huhn in 2 l Wasser köcheln. Brühe absieben."),
        (
            "Suppe",
            ("1 Huhn", "1 Tasse Reis"),
            "Huhn mit Wasser und Salz köcheln. Reis in der Brühe garen.",
        ),
        ("Suppe", ("1 Huhn",), "Huhn und Wasser zugeben und köcheln. Mit Brühe übergiessen."),
        ("Zmorge", ("300 g glutenfreies Mehl",), "Den Teig zu Brötchen formen und backen."),
        ("Brot", ("300 g glutenfreies Mehl",), "Den Teig kneten. Das Brot rösten."),
        ("Zucchetti", ("2 Zucchetti",), "Die Zucchetti zu Spaghetti drehen."),
    ],
)
def test_what_a_step_visibly_makes_needs_no_flag(
    title: str, lines: tuple[str, ...], step: str
) -> None:
    assert _named(step, lines, title) == []


@pytest.mark.parametrize(
    "steps",
    [
        "Reis in Wasser kochen, Rindfleisch anbraten. Mit Brühe ablöschen.",
        "Reis in Wasser kochen und das Poulet anbraten. Mit Brühe ablöschen.",
        "Poulet mit kaltem Wasser abspülen und in Brühe köcheln.",
        "Das Rindfleisch in 1 l Wasser mit 2 TL Brühe kochen.",
        "Das Rindfleisch mit Wasser und Brühe kochen.",
        "Mit Brühe ablöschen. Das Rindfleisch in Wasser kochen.",
        "Den Reis im Wasser auf kleiner Flamme kochen. Mit Brühe ablöschen.",
        "Fleischtomaten in kochendes Wasser tauchen. Mit Brühe ablöschen.",
        "Das Fruchtfleisch in Wasser weich kochen. Mit Brühe ablöschen.",
        "Das Poulet in Brühe kochen. Die Brühe absieben.",
        "Das Poulet mit 2 EL Wasser garen. Mit Brühe ablöschen.",
        "Das Poulet mit Wasser waschen und kochen. Mit Brühe ablöschen.",
        "Das Rindfleisch in Wasser kochen. 2 TL Brühe zugeben.",
    ],
)
def test_broth_is_only_made_here_after_meat_was_boiled_in_water(steps: str) -> None:
    lines = ["400 g Reis", "400 g Rindfleisch", "400 g Poulet", "3 Fleischtomaten"]

    assert [
        (m["called"], m["kind"])
        for m in mentioned_foods("Pfanne", lines, [steps])
        if m["called"] == "Brühe"
    ] == [("Brühe", "food")]


@pytest.mark.parametrize(
    ("step", "food"),
    [
        ("Die Glace aus dem Gefrierfach nehmen und servieren.", "Glace"),
        ("Die Glace 10 Minuten vorher aus dem Gefrierschrank nehmen.", "Glace"),
        ("Das Eis aus dem Gefrierfach holen und dazu servieren.", "Eis"),
        ("Die Glace ins Gefrierfach stellen.", "Glace"),
        ("Restliche Glace gefrieren.", "Glace"),
        ("Die Glace nicht wieder gefrieren.", "Glace"),
    ],
)
def test_ice_cream_out_of_the_freezer_is_not_made_here(step: str, food: str) -> None:
    assert _named(step) == [food]


@pytest.mark.parametrize("verb", ["mischen", "rühren", "mixen und servieren", "schlagen"])
@pytest.mark.parametrize(
    ("into", "food"),
    [
        ("den Erdnüssen", "Erdnüssen"),
        ("den Eiern", "Eiern"),
        ("den Crevetten", "Crevetten"),
        ("den gerösteten Cashewnüssen", "gerösteten Cashewnüssen"),
        ("gerösteten Cashewnüssen", "gerösteten Cashewnüssen"),
        ("der Sojasauce", "Sojasauce"),
        ("den Nudeln", "Nudeln"),
        ("einem Ei", "Ei"),
        ("einer Erdnusssauce", "Erdnusssauce"),
    ],
)
def test_what_something_is_mixed_into_is_a_food(into: str, food: str, verb: str) -> None:
    assert _named(f"Reis zu {into} {verb}.") == [food]


@pytest.mark.parametrize(
    ("title", "line", "step", "food"),
    [
        ("Poulet", "2 EL Reismehl", "Die Brötchen nach Packung backen.", "Brötchen"),
        ("Poulet", "2 EL Reismehl", "Die Brötchen nach Packung fertig backen.", "Brötchen"),
        ("Poulet", "300 g Reismehl", "Die Brötchen nach Packung backen.", "Brötchen"),
        ("Poulet", "2 EL Maismehl", "Die Tortillas im Ofen knusprig backen.", "Tortillas"),
        ("Poulet", "1 kg mehligkochende Kartoffeln", "Die Brötchen backen.", "Brötchen"),
        ("Poulet", "2 EL Reismehl", "Brötchen:", "Brötchen"),
        ("Poulet-Tortillas", "1 EL Reismehl", "Die Tortillas wärmen und füllen.", "Tortillas"),
        ("Tortilla mit Poulet", "1 EL Reismehl", "Die Tortillas wärmen.", "Tortillas"),
        ("Burger-Brötchen", "1 EL Reismehl", "Die Brötchen rösten.", "Brötchen"),
        ("Pouletbrot", "2 EL Reismehl", "Das Brot rösten.", "Brot"),
    ],
)
def test_a_spoon_of_flour_bakes_no_bread(title: str, line: str, step: str, food: str) -> None:
    mentions = mentioned_foods(title, ["300 g Poulet", line], [step])

    kind = "part" if line.startswith("300 g") else "food"
    assert (food, kind) in [(m["called"], m["kind"]) for m in mentions]


@pytest.mark.parametrize("line", ["500 g Raclettekartoffeln", "1 TL Fetagewürz"])
def test_a_line_that_starts_with_a_cheese_is_no_cheese(line: str) -> None:
    assert _named("Mit Käse überbacken.", (line,)) == ["Käse"]


@pytest.mark.parametrize("stop", ["", "."])
@pytest.mark.parametrize(
    ("step", "food"),
    [
        ("Mit Sojasauce würzen", "Sojasauce"),
        ("Fischsauce beigeben", "Fischsauce"),
        ("Mit Mayonnaise servieren", "Mayonnaise"),
        ("Mit Pesto servieren", "Pesto"),
    ],
)
def test_a_short_step_is_no_heading(step: str, food: str, stop: str) -> None:
    assert _named(step + stop) == [food]


@pytest.mark.parametrize("heading", ["Pesto", "Pesto:", "Für das Pesto:"])
def test_a_heading_names_what_the_recipe_makes(heading: str) -> None:
    assert mentioned_foods("Pfanne", ["1 Bund Basilikum"], [heading, "Alles mixen."]) == []


@pytest.mark.parametrize(
    ("title", "food"),
    [
        ("Kartoffeln mit Mayonnaise", "Mayonnaise"),
        ("Reis mit Pesto", "Pesto"),
        ("Gemüse mit Hummus", "Hummus"),
        ("Fisch mit Aioli", "Aioli"),
        ("Ofengemüse mit Ravioli", "Ravioli"),
        ("Rindfleisch mit Spätzli", "Spätzli"),
    ],
)
def test_what_a_title_serves_with_the_dish_goes_to_the_scorer(title: str, food: str) -> None:
    lines = ["400 g Kartoffeln", "Reis", "Gemüse", "Fisch", "Rindfleisch", "1 EL Maisstärke"]
    mentions = mentioned_foods(title, lines, ["Alles kochen."])

    assert [(m["raw"], m["kind"], m["named_in"]) for m in mentions] == [(food, "part", "title")]


@pytest.mark.parametrize(
    ("line", "step"),
    [
        ("2 dl Rahm", "Die Sahne dazugiessen."),
        ("2 dl laktosefreie Sahne", "Den Rahm dazugiessen."),
        ("1 laktosefreier Mozzarella", "Den Käse darüberstreuen."),
        ("1 veganer Feta", "Den Käse darüberstreuen."),
    ],
)
def test_two_words_for_one_milk_product_are_one(line: str, step: str) -> None:
    assert _named(step, (line,)) == []


@pytest.mark.parametrize(
    ("step", "foods"),
    [
        ("Ohne Erdnüsse, Mandeln oder Haselnüsse servieren.", []),
        ("Ohne Rühren, Butter oder Margarine zugeben.", ["Butter oder Margarine"]),
        ("Ohne Pilze, Butter oder Margarine zugeben.", ["Butter oder Margarine"]),
    ],
)
def test_without_reaches_over_a_row_of_foods(step: str, foods: list[str]) -> None:
    assert _named(step) == foods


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


@pytest.mark.parametrize(
    ("line", "step", "kind", "among"),
    [
        ("2 EL Mehl", "Mit Spaghetti servieren.", "food", None),
        ("2 EL Mehl", "Mit Nudeln servieren.", "kind", []),
        ("300 g Mie", "Mit Fisch servieren.", "kind", []),
        ("2 EL Fischsauce", "Mit Fisch servieren.", "kind", []),
        ("300 g Seeteufel", "Den Fisch braten.", "kind", ["seeteufel"]),
        ("1 EL Erdnussbutter", "Mit Erdnüssen bestreuen.", "food", None),
        ("50 g Cashewkerne", "Mit Pesto servieren.", "food", None),
        ("50 g Cashewkerne", "Das Pesto darübergeben.", "part", None),
        ("2 Eier", "Mit einer Kugel Eis servieren.", "food", None),
        ("100 g Maismehl", "Die Gnocchi in der Form im Ofen backen.", "part", None),
        ("400 g Rindshackfleisch", "Das Hackfleisch anbraten.", "kind", None),
    ],
)
def test_a_line_that_only_shares_a_trait_is_not_meant(
    line: str, step: str, kind: str, among: list[str] | None
) -> None:
    mentions = mentioned_foods("Pfanne", [line], [step])

    assert [(m["kind"], m["among"]) for m in mentions] == [(kind, among)]


@pytest.mark.parametrize(
    ("title", "line", "kinds"),
    [
        ("Poulet mit Spaghetti", "2 EL Mehl", ["food"]),
        ("Poulet mit Pasta", "400 g Teigwaren", []),
        ("Poulet mit Spätzli", "2 EL Mehl", ["food"]),
        ("Erdnuss-Poulet", "2 EL Erdnussmus", ["kind"]),
    ],
)
def test_flour_does_not_stand_for_the_noodles_of_the_title(
    title: str, line: str, kinds: list[str]
) -> None:
    mentions = mentioned_foods(title, ["400 g Poulet", line], ["Alles kochen."])

    assert [m["kind"] for m in mentions] == kinds


@pytest.mark.parametrize(
    ("line", "step", "foods"),
    [
        ("2 Eier", "Mit einer Kugel Eis servieren.", ["Eis"]),
        ("6 Eiswürfel", "Ein Ei verquirlen.", ["Ei"]),
        ("6 Eiswürfel", "Mit Eis servieren.", ["Eis"]),
        ("3 Eier", "Das Eiweiss steif schlagen und Spiegeleier braten.", []),
        ("200 g Mandeln", "Mandeln darüber streuen.", []),
        ("200 g Zucchini", "Braten, bis sie braun sind.", []),
    ],
)
def test_a_word_that_only_looks_like_a_food_is_none(line: str, step: str, foods: list[str]) -> None:
    assert _named(step, (line,)) == foods


def test_pulses_on_the_baked_case_are_eaten_only_the_weights_are_not() -> None:
    case = ["Backpapier und Linsen darauflegen.", "Blindbacken.", "Linsen und Papier entfernen."]

    def named(steps: list[str]) -> list[str]:
        return [m["called"] for m in mentioned_foods("Tarte", ["1 Kuchenteig"], steps)]

    assert "Linsen" not in named(case)
    assert {"Linsen", "Bohnen"} <= set(named([*case, "Linsen und weisse Bohnen verteilen."]))


@pytest.mark.parametrize(
    ("step", "foods"),
    [
        ("Weder Butter noch Rahm verwenden.", []),
        ("Butter weglassen.", []),
        ("Auf Butter verzichten.", []),
        ("Wer mag, kann die Butter weglassen.", ["Butter"]),
    ],
)
def test_what_is_given_up_is_no_food(step: str, foods: list[str]) -> None:
    assert _named(step) == foods


@pytest.mark.parametrize(
    ("title", "food"),
    [("Erdnussreis", "Erdnuss"), ("Butterreis", "Butter"), ("Käsereis", "Käse")],
)
def test_rice_named_after_a_food_names_it_whole(title: str, food: str) -> None:
    assert [m["called"] for m in mentioned_foods(title, ["400 g Reis"], ["Kochen."])] == [food]
    assert mentioned_foods("Erdbeereis", ["400 g Erdbeeren"], ["Kochen."]) == []


def test_every_wording_of_a_food_has_one_key_and_one_role() -> None:
    steps = ["Käse reiben.", "Den geriebenen Käse unterrühren.", "Mit geriebenem Käse bestreuen."]
    mentions = mentioned_foods("Pfanne", ["400 g Reis"], steps)

    assert [(m["listed"], m["food"], m["role"]) for m in mentions] == [
        ("käse", mentions[0]["food"], "supporting")
    ] * 3


@pytest.mark.parametrize(
    ("first", "second"),
    [("Erdnüsse", "Erdnusskerne"), ("Ein Ei", "Eier"), ("Rahm", "kalten Rahm")],
)
def test_two_words_for_one_food_share_the_key(first: str, second: str) -> None:
    mentions = mentioned_foods("Pfanne", ["400 g Reis"], [f"{first} hacken. {second} beigeben."])

    assert len({m["food"] for m in mentions}) == 1 < len(mentions)


@pytest.mark.parametrize(
    ("lines", "step", "food"),
    [
        (("200 g Tofu", "2 EL Mehl"), "Mit Sojasauce ablöschen.", "Sojasauce"),
        (("200 g Tofu", "2 EL Mehl"), "Die Sojasauce beigeben.", "Sojasauce"),
        (("300 g Lachs",), "Mit Fischsauce würzen.", "Fischsauce"),
        (("300 g Lachs",), "Fischfond angiessen.", "Fischfond"),
        (("200 g Tofu",), "Misopaste einrühren.", "Misopaste"),
        (("2 dl Rahm", "2 Eier"), "Mit Vanillesauce servieren.", "Vanillesauce"),
        (("2 dl Rahm", "100 g Zucker"), "Karamellsauce darüber träufeln.", "Karamellsauce"),
        (("200 g Mehl", "200 g Butter"), "Den Blätterteig ausrollen.", "Blätterteig"),
        (("2 EL Mehl", "1 Sellerie"), "Bouillon dazugiessen.", "Bouillon"),
        (("2 dl Rahm", "3 Eier"), "Glace dazu servieren.", "Glace"),
        (("2 dl Rahm", "3 Eier"), "Mit je 1 Kugel Glace servieren.", "Glace"),
    ],
)
def test_what_is_bought_is_no_part_of_the_dish(
    lines: tuple[str, ...], step: str, food: str
) -> None:
    mentions = mentioned_foods("Pfanne", lines, [step])

    assert [(m["called"], m["kind"]) for m in mentions] == [(food, "food")]


@pytest.mark.parametrize(
    ("lines", "steps", "kind"),
    [
        (("1 Sellerie",), "Für die Bouillon den Sellerie auskochen. Die Bouillon salzen.", "part"),
        (("1 Sellerie",), "Die Bouillon nach Packung zubereiten.", "food"),
        (("2 dl Rahm", "3 Eier"), "Alles aufkochen. Die Vanillesauce abkühlen lassen.", "part"),
    ],
)
def test_a_sentence_about_making_it_makes_it_a_part(
    lines: tuple[str, ...], steps: str, kind: str
) -> None:
    assert {m["kind"] for m in mentioned_foods("Pfanne", lines, [steps])} == {kind}


@pytest.mark.parametrize("line", ["Ein Bund Petersilie", "1 TL Salz (oder ein wenig mehr)"])
def test_an_article_is_no_egg(line: str) -> None:
    assert _named("2 Eier unterrühren.", ("200 g Reis", line)) == ["Eier"]


@pytest.mark.parametrize("general", ["Teigwaren", "Nudeln", "Pasta"])
@pytest.mark.parametrize(
    "line",
    [
        "400 g Penne",
        "400 g Glutenfreie Penne",
        "400 g Glutenfreie Pappardelle",
        "250 g Tortellini",
        "200 g Pasta aus Linsen",
    ],
)
def test_a_general_word_is_the_noodles_of_the_list(line: str, general: str) -> None:
    assert _named(f"Die {general} al dente kochen.", (line,)) == []
    assert _named(f"Mit {general} servieren.", ("2 EL Mehl",)) == [general]


def test_every_noodle_of_the_knowledge_data_is_one() -> None:
    entries = next(
        v for v in read_data("traits.json").values() if isinstance(v, list) and len(v) > 100
    )
    family = {"nudel", "pasta", "tagliatelle", "spaghetti", "penne"}
    names = {e["key"].lower() for e in entries if str(e.get("alternativesOf")).lower() in family}
    # Noodles with entries of their own, which no family names.
    names |= {"ramen", "udon", "soba"}

    assert len(names) > 10
    assert [name for name in sorted(names) if not NOODLE_RE.search(name)] == []


@pytest.mark.parametrize(
    ("step", "foods"),
    [
        ("Statt Rosinen Erdnüsse verwenden.", ["Erdnüsse"]),
        ("Statt Butter Margarine verwenden.", ["Margarine"]),
        ("Statt der gesalzenen Butter Margarine verwenden.", ["Margarine"]),
        ("statt rosinen erdnüsse verwenden.", ["erdnüsse"]),
        ("Ohne geröstete Erdnüsse servieren.", []),
        ("Auf die Erdnüsse kann verzichtet werden.", ["Erdnüsse"]),
        ("Auf die Erdnüsse verzichten.", []),
    ],
)
def test_only_the_food_that_goes_is_ruled_out(step: str, foods: list[str]) -> None:
    assert _named(step) == foods


@pytest.mark.parametrize(
    ("title", "foods"),
    [
        ("Erdnusspfanne", ["Erdnuss"]),
        ("Cashewtopf", ["Cashew"]),
        ("Reispfanne", []),
        ("Eintopf", []),
    ],
)
def test_a_dish_named_after_its_pan_names_the_food(title: str, foods: list[str]) -> None:
    mentions = mentioned_foods(title, ["400 g Reis", "2 Rüebli"], ["Kochen."])

    assert [m["called"] for m in mentions] == foods


@pytest.mark.parametrize(
    ("title", "own", "imported"),
    [
        ("Haus1 Quark", [], ["Quark"]),
        ("Quark", [], ["Quark"]),
        ("Erdnusskuchen", ["Erdnuss"], ["Erdnuss"]),
        ("Erdnusspfanne", ["Erdnuss"], ["Erdnuss"]),
        ("Erdnussbutter", ["Erdnussbutter"], ["Erdnussbutter"]),
        ("Erdnuss-Reis", ["Erdnuss"], ["Erdnuss"]),
        ("Reis mit Quark", ["Quark"], ["Quark"]),
        ("Bowl Quark", ["Quark"], ["Quark"]),
    ],
)
def test_an_own_recipe_named_like_a_food_stands_for_it(
    title: str, own: list[str], imported: list[str]
) -> None:
    raw = {"title": title, "ingredients": ["100 g Reis", "1 l Wasser"], "instructions": ["Kochen."]}

    def called(url: str) -> list[str]:
        return [m["called"] for m in build_recipe_dict(url, "r", raw)["mentions"]]

    assert (called("manual"), called("https://example.org/r")) == (own, imported)


def test_builder_leaves_the_lines_alone_and_can_ignore_the_title() -> None:
    raw = {"title": "Erdnuss-Poulet", "ingredients": ["400 g Poulet"], "instructions": ["Braten."]}

    with_title = build_recipe_dict("manual", "r", raw)
    without = build_recipe_dict("manual", "r", raw, title_names_foods=False)

    assert [i["raw"] for i in with_title["ingredients"]] == ["400 g Poulet"]
    assert [m["named_in"] for m in with_title["mentions"]] == ["title"]
    assert without["mentions"] == []
