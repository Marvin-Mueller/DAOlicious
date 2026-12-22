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
        ("2 Schnitze Bio-Limetten", 2.0, "schnitz", "bio-limetten"),
        ("1 Schnitz Melone", 1.0, "schnitz", "melone"),
        ("2 Schnitzel", 2.0, None, "schnitzel"),
    ],
)
def test_amounts(line: str, amount: float, unit: str | None, name: str) -> None:
    parsed = parse_ingredient(line)
    assert parsed.amount == pytest.approx(amount)
    assert (parsed.unit, parsed.name, parsed.raw) == (unit, name, line)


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
        ("je 1 rote, gelbe und grüne Peperoni", "rote peperoni und gelbe peperoni und grüne peperoni"),
        ("100 g dunkle und weisse Schokolade, gehackt", "dunkle schokolade und weisse schokolade"),
        ("rote und grüne Trauben (kernlos)", "rote trauben und grüne trauben"),
        # one food with a second one, not two colours of the first
        ("rote Zwiebeln und Knoblauch", "rote zwiebeln und knoblauch"),
        ("rote oder gelbe Peperoni", "rote oder gelbe peperoni"),
    ],
)
def test_colours_share_their_noun(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name
