"""Foods joined by "+", "sowie", "plus" or "u." are read like an "und" line.

Joined that way, a line was one unknown name rated by its last word alone, so the tomatoes of
"Tomaten + Kartoffeln" went missing. The lines below are written for this test.
"""

from __future__ import annotations

import re

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Fett + Paniermehl für die Form", "fett und paniermehl"),
        ("Fett und Paniermehl für die Form", "fett und paniermehl"),
        ("Tomaten sowie Kartoffeln", "tomaten und kartoffeln"),
        ("Salz u. Pfeffer", "salz und pfeffer"),
        ("Salz u.Pfeffer", "salz und pfeffer"),
        ("Salz u Pfeffer", "salz und pfeffer"),
        ("Salz+Pfeffer", "salz und pfeffer"),
        ("Öl plus Butter", "öl und butter"),
        ("Milch (laktosefrei) sowie Butter", "laktosefrei milch und butter"),
        ("Pfeffer gem. + Salz", "pfeffer gem. und salz"),
        ("Tomaten + 2 (kleine) Kartoffeln", "tomaten und 2 kartoffeln"),
        ("Butter + 20 g Zucker", "butter und zucker"),
        ("Butter und 20 g Zucker", "butter und zucker"),
        ("Butter + 1 EL Olivenöl", "butter und olivenöl"),
        ("Mehl + 1 gestr. EL Zucker", "mehl und zucker"),
        ("Tomaten + Mozzarella oder Feta", "tomaten und mozzarella oder feta"),
        # The rules for "und" now see these lines too.
        ("Tomaten gewaschen u. gehackt", "tomate"),
        ("gelbe + rote Peperoni", "gelbe peperoni und rote peperoni"),
    ],
)
def test_every_joining_word_reads_as_und(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Butter + 1 TL für die Form", "butter"),
        ("Butter und 1 TL für die Form", "butter"),
        ("1 EL Butter plus etwas mehr für die Form", "butter"),
        ("Mehl plus etwas zum Bestäuben", "mehl"),
        ("100 g Butter + 20 g", "butter"),
        ("Eier + 1 zum Bestreichen", "ei"),
        ("Butter + 1 TL fürs Blech", "butter"),
        ("Butter + 1 TL (für die Form)", "butter"),
        ("Butter + 1 EL (geschmolzen)", "butter"),
        ("Butter + 1 EL, geschmolzen", "butter"),
        ("Butter + 1–2 EL für die Form", "butter"),  # noqa: RUF001
        ("Lachs + 100 g, geräuchert", "räucherlachs"),
        ("Butter und 1 TL für Form und Blech", "butter"),
        ("Öl + 2 EL zum Braten und Frittieren", "öl"),
        ("Öl + 2 EL zum Braten und Rösten", "öl"),
        ("100 g Butter + 20 g (2 EL)", "butter"),
        ("Butter + 1 EL geschmolzen", "butter"),
        ("Butter + 1 EL, für die Form", "butter"),
        ("Butter + 1 EL (für die Form) geschmolzen", "butter"),
        ("Mehl für den Teig + Arbeitsfläche", "mehl"),
    ],
)
def test_more_of_the_same_food_is_no_second_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Rapsöl + 2 EL zum Braten + Tomaten", "rapsöl und tomaten"),
        ("Butter + 1 TL für die Form + Tomaten", "butter und tomaten"),
        ("Butter und 1 TL für die Form und Tomaten", "butter und tomaten"),
        ("Butter + 1 TL für die Form, Tomaten", "butter und tomate"),
        ("butter + 1 tl für die form, tomaten", "butter und tomate"),
        ("Butter + 1 EL, geschmolzen + Tomaten", "butter und tomate"),
        ("Butter + 1 EL, geschmolzen, abgekühlt + Tomaten", "butter und tomate"),
        ("Olivenöl + 1 EL zum Beträufeln + 2 EL Rotwein", "olivenöl und rotwein"),
        ("Kartoffeln für den Salat + Tomaten", "kartoffeln und tomaten"),
        ("Salz nach Belieben + Pfeffer", "salz und pfeffer"),
        # Words that look like a purpose, but are foods.
        ("Rapsöl + 2 EL zum Braten + Nieren", "rapsöl und nieren"),
        ("Rapsöl + 2 EL zum Braten + Reispfanne", "rapsöl und reispfanne"),
        ("Butter + 1 EL (Rotwein)", "butter und rotwein"),
        ("butter + 1 el (rotwein)", "butter und rotwein"),
        ("Butter + etwas (Rotwein)", "butter und rotwein"),
        ("öl + 2 el (sojasauce)", "öl und sojasauce"),
        ("Butter + 1 EL (Rotwein) für die Form", "butter und rotwein"),
        ("Butter + 1 EL (für die Form) Tomaten", "butter und tomaten"),
        ("Öl + 2 EL zum Braten Tomaten", "öl und tomaten"),
        ("Öl zum Braten und Rotwein + Zucker", "öl und rotwein und zucker"),
        ("Butter für die Form und Tomaten + Salz", "butter und tomaten und salz"),
        # The dropped amount no longer leaves a gap, so a comma must not hide what follows it.
        ("Reis und 100 g Mais, abgetropft und Tomaten", "reis und mais und tomate"),
        ("Butter + 20 g Mais, abgetropft und tomaten", "butter und mais und tomaten"),
        ("Butter + 20 g Mais, Tomaten", "butter und mais und tomate"),
        ("Nudeln + 1,5 dl Rahm, Tomaten", "nudeln und rahm und tomate"),
        ("Salz + 20 g gesalzene, geröstete Pistazien", "salz und geröstete pistazien"),
        # Not listed as a state, so it stays and leaves a gap.
        ("Butter + 1 EL, mit Haube", "butter und mit haube"),
        ("butter + 1 el, leicht gebräunt", "butter und leicht gebräunt"),
        ("Reis + 100 g Lachs, kaltgeräuchert", "reis und lachs und kaltgeräuchert"),
        # A food typed small in a line with capitals.
        ("Butter + 20 g Mais, tomaten", "butter und mais und tomaten"),
        ("Butter + 20 g Mais, krevetten", "butter und mais und krevetten"),
        (
            "Butter + 1 EL zum Braten, in Würfel geschnittene Tomaten",
            "butter und in würfel geschnittene tomaten",
        ),
        (
            "Butter + 1 EL zum Braten, fein gehackte reife Tomaten",
            "butter und fein gehackte reife tomaten",
        ),
        (
            "Öl + 2 EL zum Braten, 200 g fein gehackte Tomaten",
            "öl und fein gehackte tomaten",
        ),
    ],
)
def test_a_food_behind_a_dropped_amount_or_purpose_is_not_lost(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize("joiner", ["und", "&", "+", "sowie"])
@pytest.mark.parametrize(
    ("later", "food"),
    [
        ("1 Glas (350 g, abgetropft) Sauerkraut", "sauerkraut"),
        ("1 Pck. (200 g, gehackt) Spinat", "spinat"),
        ("1 EL (gehäuft, ca. 20 g) Tomatenmark", "tomatenmark"),
        ("1 Glas (200 g, passiert) Tomaten", "tomaten"),
        ("1 Dose (400 g) Mais", "mais"),
        # Tinned and smoked fish have entries of their own.
        ("1 Dose (400 g, abgetropft) Thunfisch", "dose thunfisch"),
        ("1 Dose Lachs", "dose lachs"),
        ("100 g Lachs, geräuchert", "räucherlachs"),
        ("100 g (geräuchert) Lachs", "räucherlachs"),
    ],
)
def test_a_pack_size_in_brackets_does_not_hide_the_food(joiner: str, later: str, food: str) -> None:
    written = joiner if joiner == "&" else "und"
    assert parse_ingredient(f"Reis {joiner} {later}").name == f"reis {written} {food}"


@pytest.mark.parametrize("joiner", ["und", "&", "+", "sowie"])
@pytest.mark.parametrize(
    ("later", "food"),
    [
        ("100 ml (oder Rotwein) Wasser", "wasser oder rotwein"),
        ("100 ml (bzw. Rotwein) Wasser", "wasser oder rotwein"),
        ("1 EL (oder Sojasauce) Salz", "salz oder sojasauce"),
        ("100 g (oder Thunfisch) Lachs", "lachs oder thunfisch"),
        ("1 Dose (oder Lachs) Thunfisch", "dose thunfisch oder lachs"),
        ("1 EL Wasser für den Teig (oder Rotwein)", "wasser oder rotwein"),
        ("1 EL (oder Rotwein)", "rotwein"),
        ("100 ml (oder mehr Rotwein) Wasser", "wasser oder rotwein"),
        ("1 EL (ca. 20 g, oder Rotwein) Wasser", "wasser oder rotwein"),
        ("1 EL (20 g oder Rotwein) Wasser", "wasser oder rotwein"),
        ("1 EL (Rotwein) Wasser", "wasser oder rotwein"),
        # Several choices for one food.
        ("1 EL (Rotwein oder Essig) Wasser", "wasser oder rotwein oder essig"),
        ("1 EL (oder Rotwein oder Essig) Wasser", "wasser oder rotwein oder essig"),
        ("1 EL Wasser (oder Rotwein oder Essig)", "wasser oder rotwein oder essig"),
        ("1 EL Wasser (oder etwas Rotwein)", "wasser oder rotwein"),
        ("1 Dose (Tomaten oder Erbsen) Mais", "mais oder tomate oder erbse"),
        # Other ways to write the choice.
        ("1 EL (oder: Rotwein) Wasser", "wasser oder rotwein"),
        ("1 EL (od. Rotwein) Wasser", "wasser oder rotwein"),
        ("1 EL (z.B. Rotwein) Wasser", "wasser oder rotwein"),
        ("1 EL Wasser (od. Rotwein)", "wasser oder rotwein"),
        ("1 EL (roter Wein) Wasser", "wasser oder roter wein"),
        # A kind of the food in front of it, and a food with the same letters.
        ("100 g (oder geräucherten) Lachs", "lachs oder geräucherten lachs"),
        ("100 g (oder Sauerkraut) Mais", "mais oder sauerkraut"),
        # No second food.
        ("100 ml (oder mehr) Wasser", "wasser"),
        ("1 Dose (à 400 g) Mais", "mais"),
        ("1 Dose (Füllmenge 400 g) Mais", "mais"),
        ("1 Bund (glatte) Petersilie", "petersilie"),
        ("2 EL (natives) Olivenöl", "olivenöl"),
        ("1 Pck. (oder 20 g frische) Hefe", "hefe"),
        ("1 Dose (400 g oder 2 kleine) Mais", "mais"),
    ],
)
def test_an_alternative_in_brackets_stays_with_its_food(joiner: str, later: str, food: str) -> None:
    written = joiner if joiner == "&" else "und"
    assert parse_ingredient(f"Reis {joiner} {later}").name == f"reis {written} {food}"


@pytest.mark.parametrize("joiner", ["und", "+"])
@pytest.mark.parametrize(
    ("later", "name"),
    [
        ("200 g (oder tomaten) peperoni", "peperoni oder tomate"),
        ("200 g (bzw. tomaten) peperoni", "peperoni oder tomate"),
        ("1 dose (oder frische tomaten) mais", "mais oder frische tomaten"),
        ("20 g (oder krevetten) Mais", "mais oder krevetten"),
        ("20 g (oder sardellen) Mais", "mais oder sardelle"),
        ("20 g (oder gehackte tomaten) Mais", "mais oder gehackte tomaten"),
        ("1 el (butter) öl", "öl oder butter"),
        ("20 g (avocado) mais", "mais oder avocado"),
        ("20 g tomaten, Mais", "tomate und mais"),
        ("20 g Mais, vermicellen", "mais und vermicellen"),
        ("20 g Mais, gerstenmalzextrakt", "mais und gerstenmalzextrakt"),
        # The food in front of the participle.
        ("20 g Mais, mit miso bestrichen", "mais und mit miso bestrichen"),
        ("20 g Mais, hefeextrakt verrührt", "mais und hefeextrakt verrührt"),
    ],
)
def test_a_food_typed_small_is_no_adjective(joiner: str, later: str, name: str) -> None:
    assert parse_ingredient(f"reis {joiner} {later}").name == f"reis und {name}"


@pytest.mark.parametrize("joiner", ["und", "&"])
def test_each_food_can_have_an_alternative_in_brackets(joiner: str) -> None:
    line = f"Butter (oder Rotwein) {joiner} 1 EL Wasser (oder Sojasauce)"
    assert parse_ingredient(line).name == f"butter {joiner} wasser oder rotwein oder sojasauce"


@pytest.mark.parametrize("joiner", ["und", "+"])
@pytest.mark.parametrize(
    ("later", "food"),
    [
        ("1 Dose Kokosmilch, ungesüsst", "kokosmilch"),
        ("100 g Butter, in Flocken", "butter"),
        ("100 g Butter, ungesalzen", "butter"),
        ("1 Bund Petersilie, nur die Blätter", "petersilie"),
        ("1 dl Weisswein, trocken", "weisswein"),
        ("1 EL Currypulver, mild", "currypulver"),
        ("200 g Feta, zerbröckelt", "feta"),
        ("2 EL Kapern, abgespült", "kapern"),
        ("1 dl Bouillon, heiss", "bouillon"),
        ("1 EL Öl, evtl. mehr", "öl"),
        ("1 dl Milch, je nach Konsistenz", "milch"),
        ("1 Bund Schnittlauch, in Röllchen", "schnittlauch"),
        ("1 Dose Mais, abgetropft und gespült", "mais"),
        ("1 Bund Lauch, geputzt und fein gewürfelt", "lauch"),
        ("100 g Erbsen, tiefgekühlt oder frisch", "erbsen"),
        ("1 TL (rosenscharfes) Paprikapulver", "paprikapulver"),
        # Not listed, but without a capital it names no food.
        ("100 g Butter, leicht gebräunt", "butter"),
    ],
)
def test_a_description_behind_a_comma_is_no_food(joiner: str, later: str, food: str) -> None:
    assert parse_ingredient(f"Reis {joiner} {later}").name == f"reis und {food}"


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("1 Zitrone, Saft + Schale", "zitrone"),
        ("1 Bio-Zitrone, Schale und 2 EL Saft", "bio-zitrone"),
        ("1 Orange, abgeriebene Schale + Saft", "orange"),
        ("1 Zitrone, wenig abgeriebene Schale und 1 EL Saft", "zitrone"),
        ("1 Zitrone, davon 2 EL Saft + Salz", "zitrone und salz"),
        ("1 Zitrone, Saft + Tomaten", "zitrone und tomate"),
        ("Saft + Schale 1 Zitrone", "saft + schale 1 zitrone"),
        # The juice of no fruit in front is a food nobody named.
        ("Orangensenf + 1 EL Saft", "orangensenf und saft"),
        ("Karotten + 1 dl Saft", "karotten und saft"),
    ],
)
def test_juice_and_peel_behind_their_fruit_are_no_foods(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


def test_a_boiled_egg_in_front_of_the_joiner_is_an_egg() -> None:
    assert parse_ingredient("Eier, hartgekocht + Salz").name == "ei und salz"


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Salz und etwas (frischer) Pfeffer", "salz und etwas pfeffer"),
        ("Tomaten plus extra Käse zum Bestreuen", "tomaten und extra käse"),
        ("Mehl sowie etwas Butter für die Form", "mehl und etwas butter"),
        ("Eier und 1 Eigelb", "eier und 1 eigelb"),
        ("Butter und 3 Tomaten", "butter und 3 tomaten"),
        ("Butter und 3 Gurken für den Salat", "butter und 3 gurken"),
    ],
)
def test_a_second_food_behind_an_amount_stays(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Kräuter u. a. Basilikum", "kräuter u. a. basilikum"),
        ("Kräuter u.a.", "kräuter u.a."),
        ("Gemüse u. U. tiefgekühlt", "gemüse u. u. tiefgekühlt"),
        ("Vitamin B12+D3", "vitamin b12+d3"),
        ("Margarine Plus", "margarine plus"),
        ("Becel Plus Margarine", "becel plus margarine"),
        ("Saft + Schale von 1 Zitrone", "saft + schale von 1 zitrone"),
        ("Gemüse (Karotten + Lauch)", "gemüse"),
    ],
)
def test_other_uses_of_the_words_stay(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize("joiner", ["+", "und"])
def test_an_amount_does_not_hide_the_noun_colours_share(joiner: str) -> None:
    line = f"1/2 rote {joiner} 1/2 gelbe Paprika"
    assert parse_ingredient(line).name == "rote paprika und gelbe paprika"


def test_each_joined_food_counts_for_je() -> None:
    assert parse_ingredient("je 1 gelbe + rote Peperoni").amount == 2.0


@pytest.mark.parametrize("joiner", ["und", "+", "sowie"])
@pytest.mark.parametrize(
    ("later", "food"),
    [
        ("1 dl Wasser zum Kochen, oder Rotwein", "wasser oder rotwein"),
        ("1 dl Wasser zum Kochen / Rotwein", "wasser oder rotwein"),
        ("1 dl Wasser (oder ein Ei)", "wasser oder ei"),
        ("1 EL Wasser (Rotwein)", "wasser oder rotwein"),
        ("200 g Mais (oder Rotwein, trocken)", "mais oder rotwein"),
        ("1 EL (oder Öl, Rotwein) Wasser", "wasser oder öl und rotwein"),
        # Nothing here names another food.
        ("2 EL Öl zum Braten oder mehr", "öl"),
        ("1 EL Öl zum Braten im Wok", "öl"),
        ("1 dl Milch (3,5 % Fett)", "milch"),
        ("50 g Zucker (oder nach Geschmack mehr)", "zucker"),
        ("500 g Pouletbrust (ohne Haut und Knochen)", "pouletbrust"),
    ],
)
def test_a_choice_reads_as_one_and_a_note_goes(joiner: str, later: str, food: str) -> None:
    assert parse_ingredient(f"Reis {joiner} {later}").name == f"reis und {food}"


def test_a_food_nobody_offers_as_a_choice_is_used_too() -> None:
    name = parse_ingredient("Reis und 2 EL Öl zum Braten mit 100 ml Rotwein").name
    assert name == "reis und öl und rotwein"


def test_a_choice_behind_a_purpose_alone_is_one_of_the_food_in_front() -> None:
    assert parse_ingredient("Mehl und 1 EL für die Form oder Rotwein").name == "mehl oder rotwein"


_STRICT_FOODS = ["Rotwein", "Sojasauce", "Tomaten", "Speck", "Thunfisch", "Ei", "Milch"]
_AMOUNTS = ["1 dl Wasser", "2 EL Öl", "1 Dose (400 g) Mais"]
_WORDINGS = [
    f"{{a}}{purpose}{choice}{{f}}"
    for purpose in [
        " zum Ablöschen",
        " für die Sauce",
        " nach Belieben",
        " zum Braten der Nudeln",
        ", abgetropft",
        ", 3,5 % Fett",
        ", 45 % Fett i. Tr.",
        " u. ½ TL Salz",
        "; Salz",
        "",
    ]
    for choice in [
        "; ",
        " oder ",
        ", oder ",
        " bzw. ",
        " / ",
        " oder 100 ml ",
        " oder etwas guter ",
    ]
] + [
    f"{{a}} ({inside})"
    for inside in [
        "{f}",
        "oder {f}",
        "oder {f}, trocken",
        "oder Salz, {f}",
        "oder Salz, {f} oder Zucker",
        "oder ein kleines Stück {f}",
        "oder ein sehr guter alter {f}",
        "oder halb {f}",
        "oder mit {f} ablöschen",
        "ersatzweise {f}",
        "wer mag: {f}",
        "nach Belieben auch {f}",
        "mit oder ohne {f}",
        "mit/ohne {f}",
        "mit und ohne {f}",
        "mit, oder ohne {f}",
        "mit bzw. ohne {f}",
        "oder ohne {f}",
        "auch ohne {f}",
        "nicht ganz ohne {f}",
        "nicht frei von {f}",
        "evtl. ohne {f}",
        "vegan, evtl. ohne {f}",
        "eher ohne {f}",
        "optional ohne {f}",
        "am besten ohne {f}",
        "mit - ohne {f}",
        "/ohne {f}",
        "mit oder, je nach Geschmack, ohne {f}",
        "mit oder (je nach Geschmack) ohne {f}",
        "nicht, wie üblich, ohne {f}",
        "evtl. fein gehackt, ohne {f}",
        "ohne {f} (optional)",
        "ohne {f} oder mit",
        "ohne {f}, wer mag",
        "ohne {f} oder wenig",
        "ohne {f} oder nur mit wenig",
        "ohne {f} oder 1 EL davon",
        "ohne {f} oder mehr",
        "ohne {f} bzw. mit",
        "ohne {f}, bei Bedarf etwas dazu",
        "ohne {f}, wer möchte mit",
        "ohne {f}, ganz nach Belieben",
        "ohne {f}, nach Gusto",
        "ohne {f} gehackt (optional)",
        "ohne {f} gemahlen oder mit",
        "ohne {f} -- optional",
        "ohne {f}?",
        "ohne {f} und Zucker, wer mag",
        "ohne {f}) oder mit (",
        "ohne zusätzliche {f}",
        "ohne die übrige {f}",
        "ohne ganze {f}",
        "halb ohne {f}",
        "1/2 ohne {f}",
        "dafür {f}",
        "ohne Zucker, dafür {f}",
        "weniger Salz, danach {f}",
        "je 2 {f}",
        "insgesamt 2 {f}",
        "Abtropfgewicht 240 g {f}",
        "Sorte {f}",
        "Sorte {f} oder Vanille",
        "Vanille oder Grösse {f}",
        "Typ {f}, z.B. Vanille",
    ]
]


@pytest.mark.parametrize("joiner", ["und", "+", "u."])
@pytest.mark.parametrize("wording", _WORDINGS)
def test_no_wording_loses_a_food(joiner: str, wording: str) -> None:
    lost = []
    for food in _STRICT_FOODS:
        for amount in _AMOUNTS:
            line = f"Reis {joiner} {wording.format(a=amount, f=food)}"
            for written in (line, line.lower()):
                name = parse_ingredient(written).name
                named = {food.lower(), parse_ingredient(food).name}
                assert ";" not in name  # else only the last word is rated
                parts = re.split(r" (?:und|oder) ", name)
                assert all(re.search(r"[a-zäöü]", part) for part in parts)  # else no food is
                if not named & {part.split()[-1] for part in parts}:
                    lost.append((written, name))
    assert not lost


# The app has no department for these, so "no known department" does not mean "no food".
@pytest.mark.parametrize(
    "food", ["Pistazie", "Nougat", "Marzipan", "Tahini", "Dinkel", "Krevetten"]
)
@pytest.mark.parametrize("kind", ["Sorte", "Typ", "Grösse", "Klasse"])
@pytest.mark.parametrize("wording", ["{} {} oder Vanille", "Vanille / {} {}", "{} {}"])
def test_a_kind_that_is_a_food_stays(food: str, kind: str, wording: str) -> None:
    name = parse_ingredient(f"Zucker und 100 g Eis ({wording.format(kind, food)})").name
    assert parse_ingredient(food).name in name.split() or food.lower() in name.split()


@pytest.mark.parametrize("note", ["bzw. mit", "gemahlen oder mit", "oder wenig", "(optional)"])
def test_doubt_behind_ohne_does_not_end_at_the_next_food(note: str) -> None:
    assert parse_ingredient(f"Reis (ohne Butter {note}) sowie Mais").name == (
        "reis und mais oder butter"
    )


@pytest.mark.parametrize("wording", [w for w in _WORDINGS if "(" not in w])
def test_a_plain_und_line_names_every_choice_or_none(wording: str) -> None:
    # Its traits come from the whole line only while the name holds none of several choices.
    for food in _STRICT_FOODS:
        choices = f"(oder Mais oder {wording.format(a='Hirse', f=food)})"
        for line in (f"Reis {choices} und Salz", f"Reis {choices} und Salz".lower()):
            name = parse_ingredient(line).name
            named = {food.lower(), parse_ingredient(food).name}
            last_words = {part.split()[-1] for part in re.split(r" (?:und|oder) ", name)}
            assert name == "reis und salz" or named & last_words, line


@pytest.mark.parametrize("joiner", ["und", "+", "u."])
@pytest.mark.parametrize(
    ("note", "name"),
    [
        ("ohne Nüsse", "kekse"),
        ("ohne die gemahlenen Nüsse", "kekse"),
        ("frei von Milch", "kekse"),
        ("ohne Zucker mit Haselnüssen", "kekse oder haselnüssen"),
        ("ohne Zucker oder Haselnüsse", "kekse oder haselnuss"),
        ("nicht ohne Butter", "kekse oder butter"),
        ("ganz ohne Nüsse", "kekse"),
        ("Bio, ohne Nüsse", "kekse"),
        ("glutenfrei und ohne Nüsse", "kekse"),
        ("mit oder ohne Schale", "kekse"),
        ("sehr fein gehackt, ohne Nüsse", "kekse"),
        ("aus der Dose, ohne Nüsse", "kekse"),
        ("Bio - ohne Nüsse", "kekse"),
        ("ohne Salz, ohne Nüsse", "kekse"),
        ("ohne Salz, mit oder ohne Butter", "kekse oder butter"),
        ("ohne Nüsse, gut gekühlt", "kekse"),
        ("ohne Nüsse, in Würfeln", "kekse"),
        ("ohne Nüsse, zum Garnieren", "kekse"),
        ("ohne Nüsse) nach Belieben (gehackt", "kekse"),
    ],
)
def test_what_a_food_is_without_is_no_choice(joiner: str, note: str, name: str) -> None:
    assert parse_ingredient(f"Reis {joiner} 200 g Kekse ({note})").name == f"reis und {name}"


@pytest.mark.parametrize("joiner", ["und", "+", "sowie"])
@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Tomaten; Mais {j} 1 Prise Salz", "tomate und mais und salz"),
        ("Reis {j} 1 EL Öl; Tomaten; Mais", "reis und öl und tomate und mais"),
        ("Reis; 2 EL Tomaten; Mais {j} 1 Prise Salz", "reis und tomate und mais und salz"),
        ("Zwiebeln; Tomaten; 2 EL Öl {j} Salz", "zwiebel und tomate und öl und salz"),
        ("Sojasauce; Mais {j} Salz", "sojasauce und mais und salz"),
        ("Reis {j} 200 g Mais; abgetropft", "reis und mais"),
        # What makes one food lactose-free is looked up in the name of that food.
        ("Milch, laktosefrei {j} 20 g Butter", "laktosefrei milch und butter"),
        (
            "Sahne, laktosefrei {j} 2 EL Milch, laktosefrei",
            "laktosefrei sahne und laktosefrei milch",
        ),
        ("Rahm, vegan {j} 2 EL Senf", "vegan rahm und senf"),
        ("Reis {j} 1 dl Rahm, laktosefrei", "reis und laktosefrei rahm"),
        ("Milch (laktosefrei) {j} 20 g Butter", "laktosefrei milch und butter"),
        ("Rahm oder Milch (laktosefrei) {j} 20 g Mais", "rahm oder milch und mais"),
        ("Reis {j} 1 dl Rahm oder Milch, laktosefrei", "reis und rahm oder milch"),
        # Notes of a comma list are no foods here either.
        ("Kalbsschnitzel, Nuss {j} 1 Prise Salz", "kalbsschnitzel und salz"),
        ("Schokolade, Nuss {j} 1 Prise Salz", "schokolade und nuss und salz"),
        ("Eier, Grösse M {j} 1 Prise Salz", "eier und salz"),
        ("Kartoffeln, Sorte Charlotte {j} 1 Prise Salz", "kartoffeln und salz"),
        ("Erbsen, TK-Ware {j} 1 Prise Salz", "erbse und salz"),
        ("Thunfisch, Dose, Saft abgegossen {j} 20 g Mais", "thunfisch und mais"),
        ("Brot, vom Vortag {j} 1 dl Milch", "brot und milch"),
        ("Reis {j} 1 Dose Kichererbsen, Abtropfgewicht 240 g", "reis und kichererbsen"),
        # A heading leaves no colon.
        ("Für die Sauce: Tomaten {j} 1 EL Senf", "tomaten und senf"),
        ("Reis {j} 200 g Mais oder nach Belieben Eier", "reis und mais und ei"),
    ],
)
def test_commas_and_semicolons_read_like_those_of_a_list(joiner: str, line: str, name: str) -> None:
    assert parse_ingredient(line.format(j=joiner)).name == name


@pytest.mark.parametrize("joiner", ["und", "+", "u."])
@pytest.mark.parametrize(
    ("later", "food"),
    [
        ("2 dl Milch, 3,5 % Fett", "milch"),
        ("2 dl Milch, 1,5-3,5 % Fett", "milch"),
        ("200 g Quark, 0,1 % Fett", "quark"),
        ("100 g Mozzarella, 45 % Fett i. Tr.", "mozzarella"),
        ("100 g Mozzarella (45% Fett i.Tr.)", "mozzarella"),
        ("100 g Mozzarella, mind. 45 % F.i.T.", "mozzarella"),
        ("½ Dose Mais", "mais"),
        ("¼ l Sojasauce", "sojasauce"),
        ("1 ½ EL Essig", "essig"),
    ],
)
def test_a_number_is_no_food(joiner: str, later: str, food: str) -> None:
    # A part without a letter would leave the whole line without a rating.
    assert parse_ingredient(f"Tomaten {joiner} {later}").name == f"tomaten und {food}"


def test_a_food_that_says_its_fat_is_kept() -> None:
    assert parse_ingredient("Reis und 1 EL Öl, 3,5%ige Milch").name == "reis und öl und milch"


@pytest.mark.parametrize("line", ["Tomaten u. ½", "Tomaten + 1/2", "Tomaten und 2"])
def test_a_number_alone_leaves_the_name(line: str) -> None:
    assert parse_ingredient(line).name == "tomate"


@pytest.mark.parametrize(
    "line", ["reis (100 g), ei (50 g) und 1 prise salz", "100 g reis, 1 dose ei und 1 prise salz"]
)
def test_a_unit_typed_small_is_no_food(line: str) -> None:
    assert parse_ingredient(line).name == "reis und ei und salz"


@pytest.mark.parametrize(
    "size",
    [
        "à 400 g",
        "à ca. 400 Gramm",
        "à 4 scheiben",
        "total 1,5 kg",
        "entspricht 2 Tassen",
        "Abtropfgewicht: 240 g",
        "240 g Abtropfgewicht",
        "Füllmenge 400 g / Abtropfgewicht 240 g",
        "Typ 405",
        "Typ W-700",
        "Grösse XL",
        "Grösse M-L",
        "Klasse 1",
        "Sorte Charlotte",
    ],
)
def test_the_size_or_kind_of_a_pack_is_no_food(size: str) -> None:
    assert parse_ingredient(f"Reis und 1 Dose Mais ({size})").name == "reis und mais"
    assert parse_ingredient(f"Reis und 1 Dose ({size}) Mais").name == "reis und mais"


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Brot ohne Hefe + Lachs", "brot ohne hefe mit lachs"),
        ("Brot ohne Hefe plus Lachs", "brot ohne hefe mit lachs"),
        ("Brot ohne Hefe sowie Lachs", "brot ohne hefe mit lachs"),
        ("Brot ohne Hefe+Lachs", "brot ohne hefe mit lachs"),
        ("Brot ohne Hefe + 100 g Lachs", "brot ohne hefe mit lachs"),
        ("Brot ohne Hefe und 100 g Lachs", "brot ohne hefe mit lachs"),
        ("Brot ohne Hefe u. 100 g Lachs", "brot ohne hefe mit lachs"),
        ("Milch ohne Laktose sowie Lachs", "milch ohne laktose mit lachs"),
        ("Brot ohne Hefe und Salz + Lachs", "brot ohne hefe und salz mit lachs"),
        ("Brot ohne Hefe + Lachs + Tomaten", "brot ohne hefe mit lachs und tomaten"),
        ("Reis + Brot ohne Hefe + Lachs", "reis und brot ohne hefe mit lachs"),
        ("Suppe mit oder ohne Fleisch + Lachs", "suppe mit oder ohne fleisch mit lachs"),
        # These may go on with what is left out.
        ("Brot ohne Hefe und Lachs", "brot ohne hefe und lachs"),
        ("Kekse ohne Ei u. Milch", "kekse ohne ei u. milch"),
        ("Milch ohne Laktose u. Lachs", "milch ohne laktose u. lachs"),
        # Here nothing is left open.
        ("Brot (ohne Hefe) + Lachs", "brot und lachs"),
        ("Brot ohne Hefe mit Reis + Lachs", "brot ohne hefe mit reis und lachs"),
        ("Lachs + Brot ohne Hefe", "lachs und brot ohne hefe"),
    ],
)
def test_one_more_food_is_not_left_out(line: str, name: str) -> None:
    """The knowledge base reads "ohne Hefe und Lachs" as two foods the bread is made without."""
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("200 g Gurken, eingelegt in Essig + Reis", "eingelegte gurken und reis"),
        ("200 g Reis (Butter) sowie Gurken, eingelegt", "reis und eingelegte gurken und butter"),
        (
            "200 g Reis (mit oder ohne Butter) + Gurken, eingelegt in Essig",
            "reis und eingelegte gurken und butter",
        ),
        (
            "200 g Reis (oder Butter) + 2 Gurken, eingelegt",
            "reis und butter und eingelegte gurken",
        ),
        ("2 kleine + 1 grosse Zwiebel, sauer eingelegt", "eingelegte grosse zwiebel"),
        ("1 kleine und 1 grosse Zwiebel, eingelegt in Essig", "eingelegte grosse zwiebel"),
    ],
)
def test_a_pickled_vegetable_on_a_joined_line_hides_no_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name
