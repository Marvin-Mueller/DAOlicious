"""Words that are no part of the food leave the name: amounts, preparation, shared nouns."""

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient


@pytest.mark.parametrize(
    ("line", "amount", "unit", "name"),
    [
        ("1 ⅕ kg Kalbsbrust", 1.2, "kg", "kalbsbrust"),
        ("⅕ kg Kalbsbrust", 0.2, "kg", "kalbsbrust"),
        ("1⅖ dl Milch", 1.4, "dl", "milch"),
        ("⅙ TL Salz", 1 / 6, "tl", "salz"),
        ("⅒ l Rahm", 0.1, "l", "rahm"),
        ("je 1 EL Thymian und Rosmarin", 2.0, "el", "thymian und rosmarin"),
        ("je ½ TL Salz und Pfeffer", 1.0, "tl", "salz und pfeffer"),
        ("je 1 gelbe und rote Peperoni", 2.0, None, "gelbe peperoni und rote peperoni"),
        ("je 2 Zweige Thymian", 2.0, "zweig", "thymian"),
        ("ca. je 1 EL Petersilie und Dill", 2.0, "el", "petersilie und dill"),
        ("je 100 g Mehl & Zucker", 200.0, "g", "mehl & zucker"),
        ("je 1 Prise Salz, Pfeffer und Zucker", 3.0, "prise", "salz und pfeffer und zucker"),
        (
            "je 1 rote und gelbe Peperoni, in Streifen",
            2.0,
            None,
            "rote peperoni und gelbe peperoni",
        ),
        (
            "je 1 EL Dill und Petersilie zum Garnieren und Bestreuen",
            2.0,
            "el",
            "dill und petersilie",
        ),
        ("je 1 Orange und Zitrone, Saft", 2.0, None, "orange und zitrone"),
        ("je 1 Orange und Zitrone, Saft und abgeriebene Schale", 2.0, None, "orange und zitrone"),
        ("je 1 rote und gelbe Peperoni, Kerne entfernt", 2.0, None, None),
        ("je 3 Zweige Thymian und Rosmarin, Blättchen abgezupft", 6.0, "zweig", None),
        ("je 1 EL fein gehackte Petersilie und Schnittlauch", 2.0, "el", None),
        ("je 1 TL Salz und frisch gemahlener Pfeffer", 2.0, "tl", None),
        ("je 1 el thymian und rosmarin", 2.0, "el", "thymian und rosmarin"),
        ("2 Schnitze Bio-Limetten", 2.0, "schnitz", "bio-limetten"),
        ("1 Schnitz Melone", 1.0, "schnitz", "melone"),
        ("je 1 rote und gelbe Peperoni (oder Tomate und Gurke)", 2.0, None, None),
        ("2 Schnitzel", 2.0, None, "schnitzel"),
    ],
)
def test_amounts(line: str, amount: float, unit: str | None, name: str | None) -> None:
    parsed = parse_ingredient(line)
    assert parsed.amount == pytest.approx(amount)
    assert (parsed.unit, parsed.raw) == (unit, line)
    assert name in (None, parsed.name)


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("500 g Eglifilets entgrätet", "eglifilets"),
        ("1 Vanillestängel längs aufgeschnitten", "vanillestängel"),
        ("600 g Entrecôte am Stück", "entrecôte"),
        ("100 g Salami am Stück", "salami"),
        ("1 Schweinsbraten (ca. 1 kg) am Stück", "schweinsbraten"),
        ("2 Zwiebeln fein gehackt", "zwiebel"),
        ("2 Tomaten gewaschen und klein gewürfelt", "tomate"),
        ("1 Lauch in feine Ringe geschnitten", "lauch"),
        ("2 Peperoni entkernt, in Streifen", "peperoni"),
        ("2 Zwiebeln geschält und fein gehackt", "zwiebel"),
        ("2 Tomaten geschält und gehackt", "tomate"),
        ("2 Tomaten gehackt und entkernt", "tomate"),
        ("2 Tomaten gehäutet und gewürfelt", "tomate"),
        ("2 Zwiebeln geschält & gewürfelt", "zwiebel"),
        ("2 Karotten gewürfelt oder geraspelt", "karotte"),
        ("Zwiebeln und Knoblauch fein gehackt", "zwiebeln und knoblauch"),
        ("100 g geröstete Mandeln grob gemahlen", "geröstete mandeln"),
        ("schwarze und grüne Oliven entsteint", "schwarze oliven und grüne oliven"),
        ("2 Knoblauchzehen gepresst", "knoblauchzehen"),
        ("100 g Butter weich", "butter"),
        ("5 beiseite gestellte Zwetschgen", "zwetschgen"),
        ("2 EL beiseitegestelltes Kochwasser", "kochwasser"),
        ("2 EL helle (milde) Sojasauce", "helle sojasauce"),
    ],
)
def test_preparation_behind_the_food_is_dropped(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        # another food, or a state the histamine list rates on its own
        ("300 g Rindfleisch gehackt", "rindfleisch gehackt"),
        ("300 g Rindfleisch frisch gehackt", "rindfleisch frisch gehackt"),
        ("300 g Rindfleisch fein gehackt", "rindfleisch fein gehackt"),
        ("300 g Rindsfilet grob gehackt", "rindsfilet grob gehackt"),
        ("300 g Rindfleisch gewaschen und gehackt", "rindfleisch gewaschen und gehackt"),
        ("Rindfleisch und Zwiebeln gehackt", "rindfleisch und zwiebeln gehackt"),
        ("Pouletbrust gehackt", "pouletbrust gehackt"),
        ("Truthahn gehackt", "truthahn gehackt"),
        ("Rindshuft gehackt", "rindshuft gehackt"),
        ("Schweinsschulter gehackt", "schweinsschulter gehackt"),
        ("Kalbsnuss fein gehackt", "kalbsnuss fein gehackt"),
        ("Lachs gehackt", "lachs gehackt"),
        ("Rindfleisch gehackt oder gewürfelt", "rindfleisch gehackt oder gewürfelt"),
        # a state that stays keeps the one joined to it
        ("500 g Kartoffeln gekocht und geschält", "kartoffeln gekocht und geschält"),
        ("4 Eier gekocht und halbiert", "eier gekocht und halbiert"),
        (
            "100 g Tomaten getrocknet und in Streifen geschnitten",
            "tomaten getrocknet und in streifen geschnitten",
        ),
        (
            "200 g Lachs geräuchert und in Streifen geschnitten",
            "lachs geräuchert und in streifen geschnitten",
        ),
        ("1 dl Orangensaft frisch gepresst", "orangensaft frisch gepresst"),
        ("100 g Tomaten getrocknet", "tomaten getrocknet"),
        ("200 g Lachs geräuchert", "lachs geräuchert"),
        ("100 g Schinken gekocht", "schinken gekocht"),
        ("100 g Käse weich", "käse weich"),
        # the state is all there is
        ("fein gehackt", "fein gehackt"),
        ("am Stück", "am stück"),
    ],
)
def test_a_state_that_names_the_food_stays(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("je 1 gelbe und rote Peperoni", "gelbe peperoni und rote peperoni"),
        ("rote, gelbe und grüne Trauben", "rote trauben und gelbe trauben und grüne trauben"),
        ("100 g dunkle und weisse Schokolade, gehackt", "dunkle schokolade und weisse schokolade"),
        ("rote und grüne Trauben (kernlos)", "rote trauben und grüne trauben"),
        # one food with a second one, not two colours of the first
        ("rote Zwiebeln und Knoblauch", "rote zwiebeln und knoblauch"),
        ("rote oder gelbe Peperoni", "rote oder gelbe peperoni"),
    ],
)
def test_colours_share_their_noun(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


_STATES = (
    "gekocht",
    "geräuchert",
    "blanchiert",
    "geschält",
    "fein gehackt",
    "gepresst",
    "am Stück",
)
_JOINERS = ("und", "oder", "&", "sowie", "bzw.", "/", "+")


@pytest.mark.parametrize("joiner", _JOINERS)
def test_no_name_ends_in_a_joiner(joiner: str) -> None:
    for food in ("Kartoffeln", "Rindfleisch", "Lachs", "Knoblauch"):
        for first in _STATES:
            for last in _STATES:
                name = parse_ingredient(f"200 g {food} {first} {joiner} {last}").name
                assert not name.endswith((*_JOINERS, "-", ",")), name
