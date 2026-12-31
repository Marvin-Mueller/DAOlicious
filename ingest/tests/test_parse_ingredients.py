"""Tests for parse_ingredients.py.

Written FIRST (TDD). All tests here were red before the implementation module existed.
"""

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.recipe_build import build_recipe_dict


class TestParseIngredientAmountAndUnit:
    """Verify amount and unit are correctly extracted."""

    def test_grams_integer(self):
        result = parse_ingredient("200 g Crème fraîche")
        assert result.amount == 200.0
        assert result.unit == "g"
        assert result.name == "crème fraîche"

    def test_tablespoon_abbreviation(self):
        result = parse_ingredient("2 EL Olivenöl")
        assert result.amount == 2.0
        assert result.unit == "el"
        assert result.name == "olivenöl"

    def test_teaspoon_abbreviation(self):
        result = parse_ingredient("1 TL Kreuzkümmel")
        assert result.amount == 1.0
        assert result.unit == "tl"
        assert result.name == "kreuzkümmel"

    def test_kg_unit(self):
        result = parse_ingredient("1,5 kg Kartoffeln")
        assert result.amount == pytest.approx(1.5)
        assert result.unit == "kg"
        assert result.name == "kartoffel"  # Plural normalisiert

    def test_ml_unit(self):
        result = parse_ingredient("250 ml Sahne")
        assert result.amount == 250.0
        assert result.unit == "ml"
        assert result.name == "sahne"

    def test_piece_implicit(self):
        result = parse_ingredient("2 Zwiebeln")
        assert result.amount == 2.0
        assert result.unit is None
        assert result.name == "zwiebel"  # Plural normalisiert

    def test_can_unit(self):
        result = parse_ingredient("1 Dose Tomaten")
        assert result.amount == 1.0
        assert result.unit == "dose"
        assert result.name == "tomate"  # Plural normalisiert

    def test_fraction_amount(self):
        result = parse_ingredient("½ TL Salz")
        assert result.amount == pytest.approx(0.5)
        assert result.unit == "tl"
        assert result.name == "salz"


class TestParseIngredientNoAmount:
    """Ingredients without explicit amounts."""

    def test_bare_ingredient(self):
        result = parse_ingredient("Salz")
        assert result.amount is None
        assert result.unit is None
        assert result.name == "salz"

    def test_pinch_unit(self):
        result = parse_ingredient("1 Prise Petersilie")
        assert result.amount == 1.0
        assert result.unit == "prise"
        assert result.name == "petersilie"

    def test_to_taste(self):
        result = parse_ingredient("Pfeffer nach Belieben")
        assert result.amount is None
        assert result.unit is None
        assert "pfeffer" in result.name


class TestParseIngredientRawPreservation:
    """raw field always mirrors the original input."""

    def test_raw_preserved(self):
        line = "200 g Crème fraîche"
        result = parse_ingredient(line)
        assert result.raw == line

    def test_raw_preserved_no_amount(self):
        line = "Salz"
        result = parse_ingredient(line)
        assert result.raw == line


class TestParseIngredientCanonicalName:
    """Canonical name: lowercased, trimmed, no amount/unit artefacts."""

    def test_lowercase_umlaut_preserved(self):
        result = parse_ingredient("3 Knoblauchzehen")
        assert result.name == "knoblauchzehen"

    def test_parenthetical_removed(self):
        result = parse_ingredient("200 g Tomaten (gewürfelt)")
        assert "gewürfelt" not in result.name
        assert result.name == "tomate"  # Plural normalisiert

    def test_comma_qualifier_removed(self):
        # "Tomaten, gehackt" → canonical is "tomate" (Plural normalisiert)
        result = parse_ingredient("400 g Tomaten, gehackt")
        assert result.name == "tomate"

    def test_inflected_colour_after_the_noun_moves_in_front(self):
        # White and black pepper are different list entries; the colour must not be dropped.
        assert parse_ingredient("1 Prise Pfeffer, weißer").name == "weißer pfeffer"
        assert parse_ingredient("Pfeffer, schwarzer, frisch gemahlen").name == "schwarzer pfeffer"
        assert parse_ingredient("1 TL pfeffer, weißer").name == "weißer pfeffer"

    def test_uninflected_colour_after_the_noun_stays_a_qualifier(self):
        assert parse_ingredient("Pfeffer, weiß").name == "pfeffer"
        assert parse_ingredient("Zwiebel, rote").name == "zwiebel"

    @pytest.mark.parametrize(
        ("line", "name"),
        [
            ("200 g Lachs, geräuchert", "räucherlachs"),
            ("200 g Lachs, geraeuchert", "räucherlachs"),
            ("2 Forellenfilets, heiß geräuchert", "räucherforelle"),
            ("150 g Speck, geräuchert, gewürfelt", "räucherspeck"),
            ("100 g Tomaten, getrocknet, in Öl", "getrocknete tomaten"),
            ("4 Tomaten, getrocknete", "getrocknete tomaten"),
            ("3 Feigen, getrocknet", "getrocknete feigen"),
            ("50 g Schinken, luftgetrocknet", "luftgetrockneter schinken"),
            ("500 g Rindfleisch, fein gehackt", "gehacktes rindfleisch"),
            ("500 g Rindfleisch, mariniert, in Streifen", "mariniertes rindfleisch"),
            ("300 g Bio-Schweinefleisch, geräuchert", "geräuchertes bio-schweinefleisch"),
            ("500 g Rindfleisch, gesalzen und gepfeffert", "rindfleisch"),
            ("500 g Rindfleisch, gehackt und mariniert", "gehacktes mariniertes rindfleisch"),
            ("500 g Rindfleisch, gesalzen und geräuchert", "geräuchertes rindfleisch"),
            ("500 g Fleisch, gehackt und mariniert", "mariniertes fleisch"),
            ("500 g Rindfleisch, geräuchert und gesalzen", "geräuchertes rindfleisch"),
            ("500 g Rindfleisch, in Streifen geschnitten, mariniert", "mariniertes rindfleisch"),
            (
                "500 g Rindfleisch, gehackt und marinierte Zwiebeln",
                "gehacktes rindfleisch und marinierte zwiebeln",
            ),
            (
                "500 g Rindfleisch, gehackt, Zwiebeln, mariniert",
                "gehacktes rindfleisch und zwiebel",
            ),
            ("200 g Kokosfleisch, gehackt", "kokosfleisch"),
            ("200 g Fruchtfleisch, gehackt", "fruchtfleisch"),
            ("200 g Krebsfleisch, gehackt", "krebsfleisch"),
            ("2 Gurken, sauer eingelegt", "essiggurke"),
            ("50 g Zwiebeln, eingelegt", "eingelegte zwiebeln"),
            ("2 rote Zwiebeln, sauer eingelegt", "eingelegte rote zwiebeln"),
            ("50 g Perlzwiebeln, süß-sauer eingelegt, abgetropft", "eingelegte perlzwiebeln"),
            ("1 Rote Bete, in Essig eingelegt", "eingelegte rote bete"),
            ("200 g Kürbis, süß-sauer eingelegt", "eingelegter kürbis"),
            ("1 weißer Rettich, eingelegt", "eingelegter weißer rettich"),
            ("200 g Weisskraut, eingelegt", "eingelegtes weisskraut"),
            ("2 Jalapeños, eingelegt", "eingelegte jalapeños"),
            ("3 Chilis, eingelegt", "eingelegte chilis"),
            ("2 Paprika, in Öl eingelegt", "eingelegte paprika"),
            ("4 Paprika, in Essig und Öl eingelegt", "eingelegte paprika"),
            ("3 Gurken, scharf eingelegt", "eingelegte gurken"),
            ("3 Peperoni, scharf eingelegt", "eingelegte peperoni"),
            ("1 Zwiebel, selbst eingelegt", "eingelegte zwiebel"),
            ("2 Zwiebeln, eingelegt in Essig", "eingelegte zwiebeln"),
            ("2 Zwiebeln, eingelegt in etwas mildem Essig", "eingelegte zwiebeln"),
            ("2 Zwiebeln, eingelegt und in Ringe geschnitten", "eingelegte zwiebeln"),
            ("2 Zwiebeln, eingelegt, in Ringe geschnitten", "eingelegte zwiebeln"),
            ("2 Zwiebeln, in Buttermilch eingelegt", "zwiebel"),
            ("2 Zwiebeln, eingelegt in Buttermilch", "zwiebel und buttermilch"),
            ("2 Gurken, eingelegt in Buttermilch", "gurken und buttermilch"),
            ("2 Zwiebeln, eingelegt über Nacht in Buttermilch", "zwiebel und buttermilch"),
            ("2 Zwiebeln, eingelegt in Wasser", "zwiebel"),
            ("2 Zwiebeln, eingelegt für ca. 30 Minuten in kaltem Wasser", "zwiebel"),
            ("2 Zwiebeln, eingelegt in 1 l Wasser", "zwiebel"),
            ("2 Zwiebeln, eingelegt in 200 ml Milch", "zwiebel und milch"),
            ("2 Zwiebeln, eingelegt in kaltes Wasser", "zwiebel"),
            ("2 Zwiebeln, eingelegt in Wasser und abgetropft", "zwiebel"),
            ("2 Zwiebeln, eingelegt in Wasser, gut abgetropft", "zwiebel"),
            ("2 Zwiebeln, eingelegt in Wasser ohne Salz", "zwiebel"),
            ("2 Zwiebeln, eingelegt in Buttermilch, mit Salz gewürzt", "zwiebel und buttermilch"),
            ("2 Gurken, eingelegt in Salzwasser", "essiggurke"),
            ("2 Gurken, eingelegt in Marinade", "essiggurke"),
            ("2 Gurken, eingelegt in Zucker und Essig", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser, Essig und Zucker", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser mit etwas Salz", "essiggurke"),
            ("3 Gurken, eingelegt und in Stifte geschnitten", "essiggurke"),
            ("2 Gurken, eingelegt, in Wasser abgespült", "essiggurke"),
            ("2 Gurken, eingelegt und in Wasser gewaschen", "essiggurke"),
            ("2 Gurken, sauer eingelegt, in Joghurt", "essiggurke"),
            ("2 Gurken, eingelegt, in Joghurt", "essiggurke"),
            ("2 Gurken, sauer eingelegt in Wasser", "essiggurke"),
            ("2 Gurken, sauer eingelegt in Wasser mit Dill", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser mit Dill", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser, Dill und Senf", "essiggurke"),
            ("2 Gurken, eingelegt in gesalzenem Wasser", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser und mit Essig gewürzt", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser mit Essigessenz", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser-Essig-Gemisch", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser (Essig, Salz)", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser (mit Essig)", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser, 2 Zweige Dill", "eingelegte gurken und dill"),
            ("2 Gurken, eingelegt in Wasser und 1 TL Senfkörner", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser und frischem Dill", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser, dill, senf", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser, fermentiert", "essiggurke"),
            ("2 Gurken, eingelegt in gewürztem Wasser", "essiggurke"),
            ("2 Gurken, eingelegt in Molke", "eingelegte gurken und molke"),
            (
                "2 Gurken, eingelegt in Buttermilch, fermentiert",
                "eingelegte gurken und buttermilch",
            ),
            ("2 Gurken, eingelegt in Buttermilch (mit Essig)", "eingelegte gurken und buttermilch"),
            ("2 Zwiebeln, eingelegt in Wasser und Milch", "zwiebel und milch"),
            ("2 Zwiebeln, eingelegt im Wasser", "zwiebel"),
            ("2 Zwiebeln, eingelegt in Wasser (kalt)", "zwiebel"),
            ("2 Zwiebeln, eingelegt in Wasser, dann in feine Ringe geschnitten", "zwiebel"),
            ("2 Zwiebeln, eingelegt in Buttermilch (2 Stunden)", "zwiebel und buttermilch"),
            ("2 Gurken, eingelegt in Wasser zum Fermentieren", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser für den Essigsud", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser nach Belieben mit Essig", "essiggurke"),
            ("2 Gurken, eingelegt in Wasser nach Geschmack gesalzen", "essiggurke"),
            ("2 Zwiebeln (Sorte nach Wahl), eingelegt in Wasser", "zwiebel"),
            ("2 Zwiebeln, eingelegt in Wasser nach Belieben", "zwiebel"),
            ("2 Zwiebeln, eingelegt in Wasser, zum Garnieren", "zwiebel"),
            ("2 Zwiebeln, eingelegt in Wasser für den Salat", "zwiebel"),
            ("2 Zwiebeln, eingelegt (in kaltem Wasser)", "zwiebel"),
            ("2 Zwiebeln, eingelegt (2 Stunden) in Wasser", "zwiebel"),
            ("2 Zwiebeln, eingelegt (in Buttermilch)", "zwiebel"),
            ("2 Gurken, eingelegt (in Wasser mit Essig)", "essiggurke"),
            ("2 Gurken, eingelegt (in Wasser) mit Dill", "essiggurke"),
            ("2 Zwiebeln, eingelegt in Wasser, kurz kurz abgetropft", "zwiebel"),
            (
                "1 Rettich, eingelegt in Reisessig und Sojasauce",
                "eingelegter rettich und sojasauce",
            ),
            (
                "1 Rettich, eingelegt in Reisessig, Zucker und Sojasauce",
                "eingelegter rettich und sojasauce",
            ),
            ("2 Zwiebeln, eingelegt in Essig und Sahne", "eingelegte zwiebeln und sahne"),
            ("2 Zwiebeln, eingelegt in Essig mit Sahne", "eingelegte zwiebeln und sahne"),
            ("2 Zwiebeln, eingelegt in Essig und in Ringe geschnitten", "eingelegte zwiebeln"),
            ("2 Zwiebeln, eingelegt in Essig und abgetropft", "eingelegte zwiebeln"),
            ("2 Zwiebeln, eingelegt in Buttermilch über Nacht", "zwiebel und buttermilch"),
            (
                "2 Gurken, eingelegt in Sojasauce zum Fermentieren",
                "eingelegte gurken und sojasauce",
            ),
            ("2 lange grüne Peperoni, sauer eingelegt", "eingelegte lange grüne peperoni"),
            ("200 g gemischtes Gemüse, sauer eingelegt", "eingelegtes gemischtes gemüse"),
            ("200 g Mischgemüse, eingelegt", "eingelegtes mischgemüse"),
            ("200 g Gemüse, in Essig eingelegt", "eingelegtes gemüse"),
            ("2 Zwiebeln, eingelegt in Eiswasser, Kräuter dazu", "eingelegte zwiebeln"),
            ("2 Zwiebeln, eingelegt mit Dill in Wasser", "eingelegte zwiebeln"),
            ("Zwiebeln, eingelegt in Essig, Zucker und Salz", "eingelegte zwiebeln"),
            (
                "Gurken, eingelegt in Essig, Tomaten und Salz",
                "eingelegte gurken und tomate und salz",
            ),
            (
                "Tomaten, Zwiebeln, eingelegt in Essig und Zucker, Feta",
                "tomate und eingelegte zwiebeln und feta",
            ),
            ("2 Zwiebeln, eingelegt in Wasser oder Milch", "zwiebel und milch"),
            ("2 Zwiebeln, eingelegt in Essig oder Öl", "eingelegte zwiebeln"),
            (
                "2 Zwiebeln, eingelegt in Milch (oder Sojadrink)",
                "zwiebel und milch und sojadrink",
            ),
            ("2 Zwiebeln, eingelegt in Sesamöl (oder Olivenöl)", "eingelegte zwiebeln"),
            (
                "2 Zwiebeln (oder Schalotten), eingelegt in Sesamöl",
                "eingelegte zwiebeln und eingelegte schalotten",
            ),
            ("2 Zwiebeln, in Sesamöl (oder Joghurt) eingelegt", "eingelegte zwiebeln"),
            ("2 Gurken, eingelegt (oder Kapern)", "eingelegte gurken und kapern"),
            ("eingelegte Gurken (oder Kapern)", "eingelegte gurken oder kapern"),
            ("2 rote/gelbe Paprika, eingelegt in Sesamöl", "eingelegte gelbe paprika"),
            ("Zucchini, eingelegt in Bier oder Sahne", "eingelegte zucchini und bier und sahne"),
            (
                "2 Zwiebeln, eingelegt in Joghurt oder in Sojasauce",
                "zwiebel und joghurt und sojasauce",
            ),
            ("2 Zwiebeln, eingelegt in Buttermilch und in Ringe", "zwiebel und buttermilch"),
            (
                "2 Zwiebeln, eingelegt in Senf oder in Bier zum Garnieren",
                "eingelegte zwiebeln und bier",
            ),
            (
                "1 Gurke und 1 Zwiebel, eingelegt in Essig",
                "eingelegte gurke und eingelegte zwiebel",
            ),
            (
                "Gurken & rote Zwiebeln, sauer eingelegt",
                "eingelegte gurken und eingelegte rote zwiebeln",
            ),
            (
                "Gurken und Zwiebeln, eingelegt in Essig, Tomaten",
                "eingelegte gurken und eingelegte zwiebeln und tomate",
            ),
            ("Gurken und Zwiebeln, eingelegt in Wasser", "gurken und zwiebeln"),
            (
                "1 Sellerie und 200 g Kürbis, eingelegt in Essig",
                "eingelegter sellerie und eingelegter kürbis",
            ),
            ("200 g Feta und Zwiebeln, eingelegt in Essig", "feta und eingelegte zwiebeln"),
            ("kleine und grosse Zwiebeln, eingelegt in Essig", "eingelegte grosse zwiebeln"),
            ("200 g Gemuese, eingelegt", "eingelegtes gemuese"),
            # An unknown word in front does not read as pickled, so the vinegar must stay.
            (
                "2 xyzige Paprika, eingelegt in Essig",
                "xyzige paprika und eingelegt in essig",
            ),
            (
                "2 kleine, feste Gurken, eingelegt in Essig",
                "feste gurken und eingelegt in essig",
            ),
            ("2 spitze Paprika, eingelegt (oder Sauerkraut)", "spitze paprika oder sauerkraut"),
            # A food behind a medium or a note nobody reads is still a food.
            (
                "2 Zwiebeln, eingelegt in Milch - alternativ Rotwein",
                "zwiebel und eingelegt in milch - alternativ rotwein",
            ),
            (
                "2 Zwiebeln, eingelegt in Milch und in Rotwein gekocht",
                "zwiebel und milch und rotwein",
            ),
            (
                "2 Zwiebeln, eingelegt in Milch aus dem Glas oder Thunfisch",
                "zwiebel und eingelegt in milch aus dem glas und thunfisch",
            ),
            (
                "3 Peperoni, eingelegt aus dem Glas oder Oliven",
                "eingelegte peperoni aus dem glas und olive",
            ),
            ("2 Zwiebeln, eingelegt - oder Sahne", "eingelegte zwiebeln und sahne"),
            ("2 Zwiebeln, eingelegt \u2013 alternativ Salami", "eingelegte zwiebeln und salami"),
            ("2 Gurken, eingelegt in Rotwein", "eingelegte gurken und rotwein"),
            (
                "2 Zwiebeln, eingelegt und in Ringe geschnitten, Tomaten",
                "eingelegte zwiebeln und tomate",
            ),
            ("2 Gurken, in Essig eingelegt, in Sauerrahm", "eingelegte gurken"),
            ("2 Zwiebeln, sauer eingelegt, in Joghurt", "eingelegte zwiebeln"),
            ("2 Zwiebeln, sauer eingelegt in Buttermilch", "eingelegte zwiebeln und buttermilch"),
            ("2 Zwiebeln, eingelegt in Salzwasser", "eingelegte zwiebeln"),
            ("2 Zwiebeln, eingelegt in Zucker und Essig", "eingelegte zwiebeln"),
            ("2 Zwiebeln, in Zucker und Essig eingelegt", "eingelegte zwiebeln"),
            ("2 Zwiebeln, in Salzwasser eingelegt", "eingelegte zwiebeln"),
            ("2 Zwiebeln, in Ringe geschnitten", "zwiebel"),
            ("200 g Lachs, gebeizt", "gebeizter lachs"),
            ("200 g Lachsfilet, hausgebeizt, in Scheiben", "gebeizter lachs"),
            ("200 g Lachs, graved", "gebeizter lachs"),
            ("2 Forellenfilets, gebeizt", "gebeizte forelle"),
            ("200 g Lachs, gravad", "gebeizter lachs"),
            ("200 g Lachs, mild gebeizt", "gebeizter lachs"),
            ("200 g Lachs, selbst gebeizt", "gebeizter lachs"),
            ("200 g Lachs, frisch gebeizt", "gebeizter lachs"),
            ("1 Lachsseite, gebeizt", "gebeizter lachs"),
            ("200 g Kabeljau, gebeizt", "gebeizter kabeljau"),
            ("200 g Lachs, mild geräuchert", "räucherlachs"),
            ("200 g Lachs, leicht gebeizt", "gebeizter lachs"),
            ("2 Saiblinge, gebeizt", "gebeizter saibling"),
            ("300 g Fischfilet, gebeizt", "gebeizter fisch"),
        ],
    )
    def test_preserved_form_after_the_noun_names_the_food(self, line, name):
        # Smoked or dried food is another histamine entry than the fresh one.
        assert parse_ingredient(line).name == name

    @pytest.mark.parametrize("milk", ["Milch", "Buttermilch", "Sahne", "Joghurt"])
    @pytest.mark.parametrize(
        ("rest", "food"),
        [
            (" und mit Rotwein abgelöscht", "rotwein"),
            (" und mit Rotwein aufgegossen", "rotwein"),
            (" und in Rotwein weich gekocht", "rotwein"),
            (" und in etwas Rotwein kurz gekocht", "rotwein"),
            (" und in Rotwein gar gekocht", "rotwein"),
            (" und in Rotwein ziehen gelassen", "rotwein"),
            (" und in Rotwein-Sauce serviert", "rotwein"),
            (", in Rotwein gekocht", "rotwein"),
            (" (Rotwein)", "rotwein"),
            (" bzw. mit Rotwein", "rotwein"),
            (" nach Belieben Rotwein", "rotwein"),
            (" für die Sauce mit Rotwein", "rotwein"),
            (" über Nacht und mit Rotwein abgelöscht", "rotwein"),
            (" und in Rotwein gexyzt", "rotwein"),
            (" (mit Sojasauce)", "sojasauce"),
            (", mit Sojasauce mariniert", "sojasauce"),
            ("; mit Sojasauce mariniert", "sojasauce"),
            (", in Sojasauce mariniert", "sojasauce"),
            (" und mit Sojasauce gewürzt", "sojasauce"),
            (" nach Belieben mit Sojasauce", "sojasauce"),
            (" zum Marinieren mit Sojasauce", "sojasauce"),
            (" und mit Parmesan überbacken", "parmesan"),
            (" und mit Thunfisch gefüllt", "thunfisch"),
            (" und in Tomatensauce serviert", "tomatensauce"),
            (" und in Spinat gewickelt", "spinat"),
            (" und in Schinken gewickelt", "schinken"),
            (", dazu Sauerkraut", "sauerkraut"),
        ],
    )
    def test_soaked_vegetable_never_hides_a_food_behind_its_milk(self, milk, rest, food):
        # "eingelegt" left in the name keeps the line unchecked, else the food has to be named.
        name = parse_ingredient(f"2 Zwiebeln, eingelegt in {milk}{rest}").name
        assert "eingelegt" in name or food in name

    @pytest.mark.parametrize(
        "rest",
        [
            "",
            " über Nacht",
            " (ca. 200 ml)",
            " (3,5 % Fett)",
            ", gut abgetropft und trocken getupft",
            " und in Ringe geschnitten",
            ", mit Salz gewürzt",
            ", ohne Salz",
            " zum Servieren",
        ],
    )
    def test_soaked_vegetable_with_harmless_words_behind_is_fresh(self, rest):
        assert parse_ingredient(f"2 Zwiebeln, eingelegt in Milch{rest}").name == "zwiebel und milch"

    def test_words_behind_the_medium_do_not_hide_the_pickling(self):
        # In a list they would stick to the vegetable: "eingelegte gurken im keller" is no pickle.
        line = "Salz, 2 Gurken, eingelegt in {}"
        night = parse_ingredient(line.format("Wasser über Nacht und mit Rotwein abgelöscht")).name
        assert night == "salz und eingelegte gurken"
        assert "eingelegt in essig" in parse_ingredient(line.format("Essig im Keller")).name

    def test_second_vegetable_soaked_in_water_keeps_its_amount_out_of_the_name(self):
        line = "1 Gurke und 1 Zwiebel, eingelegt in Wasser über Nacht"
        assert parse_ingredient(line).name == "gurke und zwiebel"

    def test_food_in_brackets_in_front_of_a_soaked_vegetable_is_not_hidden(self):
        assert "eingelegt" in parse_ingredient("2 Zwiebeln (Rotwein), eingelegt in Milch").name

    @pytest.mark.parametrize(
        "joining",
        (
            *(" und ", " oder ", " sowie ", " plus ", " bzw. ", " beziehungsweise ", " und/oder "),
            *(" & ", " + ", "+", "/", " / ", " oder auch ", ", oder ", " alternativ "),
        ),
    )
    def test_every_joining_word_keeps_the_foods_on_both_sides_of_it(self, joining: str) -> None:
        for line, name in (
            ("2 Zwiebeln, eingelegt in Joghurt{}Sojasauce", "zwiebel und joghurt und sojasauce"),
            (
                "Zucchini{}Paprika, eingelegt in Sesamöl",
                "eingelegte zucchini und eingelegte paprika",
            ),
        ):
            if "," not in joining or line.startswith("2"):
                assert parse_ingredient(line.format(joining)).name == name

    def test_unlisted_food_or_other_qualifier_keeps_the_comma_rule(self):
        assert parse_ingredient("2 Zitronen, eingelegt").name == "zitrone"
        assert parse_ingredient("400 g Tomaten, geschält").name == "tomate"
        assert parse_ingredient("200 g Lachs, ohne Haut").name == "lachs"
        assert parse_ingredient("200 g Lachs, frisch").name == "lachs"
        assert parse_ingredient("600 g Fisch, frisch mariniert").name == "fisch"
        assert parse_ingredient("600 g Fisch, mild gesalzen").name == "fisch"
        assert parse_ingredient("600 g Hirschrücken, gebeizt").name == "hirschrücken"

    def test_umlauts_kept(self):
        result = parse_ingredient("100 g Brühwürfel")
        assert "ü" in result.name

    def test_leading_trailing_whitespace(self):
        result = parse_ingredient("  100 g Mehl  ")
        assert result.name == "mehl"


class TestParsedIngredientDataclass:
    """ParsedIngredient is a proper named container."""

    def test_is_named_container(self):
        p = parse_ingredient("200 g Mehl")
        # Must expose the four fields
        assert hasattr(p, "amount")
        assert hasattr(p, "unit")
        assert hasattr(p, "name")
        assert hasattr(p, "raw")

    def test_amount_is_float_or_none(self):
        p = parse_ingredient("200 g Mehl")
        assert isinstance(p.amount, float)

    def test_amount_none_when_missing(self):
        p = parse_ingredient("Salz")
        assert p.amount is None


class TestPluralNormalization:
    """FIX 2 — Plural → Singular normalization for SIGHI lookup compatibility."""

    @pytest.mark.parametrize(
        ("line", "name"),
        [
            ("3 Essiggurken", "essiggurke"),
            ("2 Gewürzgurken", "gewürzgurke"),
            ("100 g Cornichons", "cornichon"),
            ("2 Salzgurken", "salzgurke"),
            ("Senfgurken", "senfgurke"),
        ],
    )
    def test_pickles_plural_normalized(self, line, name):
        assert parse_ingredient(line).name == name

    def test_tomatoes_plural_normalized(self):
        result = parse_ingredient("1 Dose Tomaten")
        assert result.name == "tomate"

    def test_onions_plural_normalized(self):
        result = parse_ingredient("2 Zwiebeln")
        assert result.name == "zwiebel"

    def test_eggs_plural_normalized(self):
        result = parse_ingredient("3 Eier")
        assert result.name == "ei"

    def test_potatoes_plural_normalized(self):
        result = parse_ingredient("500 g Kartoffeln")
        assert result.name == "kartoffel"

    def test_walnuts_plural_normalized(self):
        result = parse_ingredient("50 g Walnüsse")
        assert result.name == "walnuss"

    def test_strawberries_plural_normalized(self):
        result = parse_ingredient("200 g Erdbeeren")
        assert result.name == "erdbeere"

    def test_bananas_plural_normalized(self):
        result = parse_ingredient("2 Bananen")
        assert result.name == "banane"

    def test_mushrooms_plural_normalized(self):
        result = parse_ingredient("100 g Champignons")
        assert result.name == "champignon"

    def test_prawns_plural_normalized(self):
        result = parse_ingredient("200 g Garnelen")
        assert result.name == "garnele"

    def test_sardines_plural_normalized(self):
        result = parse_ingredient("1 Dose Sardinen")
        assert result.name == "sardine"

    def test_olives_plural_normalized(self):
        result = parse_ingredient("50 g Oliven")
        assert result.name == "olive"

    def test_non_plural_not_falsely_normalized(self):
        # "mehl" is not a plural — must not be changed
        result = parse_ingredient("200 g Mehl")
        assert result.name == "mehl"

    def test_salt_not_normalized(self):
        # "salz" is singular — unchanged
        result = parse_ingredient("Salz")
        assert result.name == "salz"


class TestQualifierStripping:
    """FIX 3 — 'zum/zur …' qualifier phrases stripped from ingredient name."""

    def test_strips_for_garnishing(self):
        result = parse_ingredient("Petersilie zum Garnieren")
        assert result.name == "petersilie"

    def test_strips_for_serving(self):
        result = parse_ingredient("Basilikum zum Servieren")
        assert result.name == "basilikum"

    def test_strips_for_sprinkling(self):
        result = parse_ingredient("Käse zum Bestreuen")
        assert result.name == "käse"

    def test_strips_for_decoration(self):
        result = parse_ingredient("Kräuter zur Deko")
        assert result.name == "kräuter"

    def test_strips_for_the_tin(self):
        result = parse_ingredient("Butter für die Form")
        assert result.name == "butter"

    def test_strips_for_the_baking_tray(self):
        result = parse_ingredient("Öl fürs Blech")
        assert result.name == "öl"

    def test_schuss_is_unit(self):
        result = parse_ingredient("1 Schuss Rotwein zum Ablöschen")
        assert result.unit == "schuss"
        assert result.name == "rotwein"

    def test_regular_ingredient_not_stripped(self):
        # "Olivenöl" has no "zum/zur" — must not be changed
        result = parse_ingredient("2 EL Olivenöl")
        assert result.name == "olivenöl"


# --- Chefkoch lines from real imports (hardening) ----------------
# Before, names got lost ("TL, gestr. Hühnerbrühepulver" -> "") or carried
# fillers/units ("liter rotwein", "n. b. butterschmalz"), so neither SIGHI nor
# the lactose and trait knowledge base found them.


@pytest.mark.parametrize(
    ("line", "name", "unit"),
    [
        ("1 Pck. Vanillezucker", "vanillezucker", "packung"),
        ("1 Pack Blätterteig", "blätterteig", "packung"),
        ("2 Packs Mozzarella", "mozzarella", "packung"),
        ("4 Mandarinen", "mandarine", None),
        ("1 Dose Mandarinen, abgetropft", "mandarine", "dose"),
        ("1 Büchse Mandarinen, abgetropft", "mandarine", "dose"),
        ("2 Büchsen Lachs", "lachs", "dose"),
        ("Büchsen-Lachs", "büchsen-lachs", None),
        ("3 Clementinen", "clementine", None),
        ("3 Klementinen", "klementine", None),
        ("1 Klementine", "klementine", None),
        ("2 Kiwis", "kiwi", None),
        ("1 Pack Choi", "pak choi", None),  # the cabbage, not a pack
        ("2 Packs Choi", "pak choi", None),
        ("4 Nori Blätter geröstet", "noriblätter geröstet", None),
        ("2 Pak-Choi, halbiert", "pak choi", None),
        ("4 Nori-Blätter", "noriblätter", None),
        ("4 Nori Blätter", "noriblätter", None),
        ("1 Nori-Blatt", "noriblatt", None),
        ("1 Packung Nori Blaetter", "noriblätter", "packung"),
        ("2 Cervelas", "cervelat", None),
        ("1 kg Gschwellti", "kartoffel", "kg"),
        ("1 TL Vanille-Extrakt", "vanilleextrakt", "tl"),
        ("2 TL, gestr. Hühnerbrühepulver", "hühnerbrühepulver", "tl"),
        ("100 g Leicht & Cremig", "leicht & cremig", "g"),
        ("1 EL, voll Zucker", "zucker", "el"),
        ("gut 200 g Mehl", "mehl", "g"),
        ("1 TL, gehäuft Paprikapulver, edelsüßes", "paprikapulver", "tl"),
        ("0.7 Liter Rotwein", "rotwein", "l"),
        ("2 cl Rum", "rum", "cl"),
        ("etwas Ingwer", "ingwer", None),
        ("n. B. Butterschmalz (zum Braten)", "butterschmalz", None),
        ("evtl. Saucenbinder", "saucenbinder", None),
        ("ca. 200 g Mehl", "mehl", "g"),
        ("2 Kugeln Mozzarella", "mozzarella", "kugel"),
        ("2 Zweig/e Basilikum", "basilikum", "zweig"),
        ("1 kleine Zwiebel(n)", "zwiebel", None),
        ("4 große Zwiebel(n) (gewürfelt)", "zwiebel", None),
        ("3 Stangen Lauch", "lauch", "stange"),
        ("1 Msp. Muskat", "muskat", "msp"),
        ("2 Blatt Gelatine", "gelatine", "blatt"),
        ("200 g saure Sahne", "saure sahne", "g"),
        ("1 EL Vollkornmehl", "vollkornmehl", "el"),
        ("1 EL mittelscharfer Senf", "mittelscharfer senf", "el"),
    ],
)
def test_chefkoch_noise_is_removed(line: str, name: str, unit: str | None) -> None:
    parsed = parse_ingredient(line)
    assert parsed.name == name
    assert parsed.unit == unit
    assert parsed.raw == line


@pytest.mark.parametrize(
    ("line", "amount", "unit"),
    [
        ("1 ½ EL Öl", 1.5, "el"),
        ("1 1/2 TL Salz", 1.5, "tl"),
        ("1/2 TL Salz", 0.5, "tl"),
        ("2 - 3 Zwiebeln", 2.0, None),
    ],
)
def test_mixed_numbers_and_slash_fractions(line: str, amount: float, unit: str | None) -> None:
    parsed = parse_ingredient(line)
    assert parsed.amount == amount
    assert parsed.unit == unit


@pytest.mark.parametrize(
    ("line", "name", "unit"),
    [
        # Swiss portals (accuracy audit)
        ("3 Zweiglein Thymian", "thymian", "zweig"),
        ("2 Päckli Strudelteige", "strudelteige", "packung"),
        ("2 Briefchen Safran", "safran", "packung"),
        ("1 Kistchen Erdbeeren", "erdbeere", "kistchen"),
        ("2 Kistli Cherrytomaten", "cherrytomaten", "kistchen"),
        # "Schälchen"/"Schale" as a punnet, but "Schale" before a citrus fruit is peel
        ("1 Schälchen Himbeeren", "himbeere", "schale"),
        ("1 Schaelchen Himbeeren", "himbeere", "schale"),
        ("2 Schalen Heidelbeeren", "heidelbeere", "schale"),
        ("1 Schale Kresse", "kresse", "schale"),
        ("1 Schale von 1 Zitrone", "schale von 1 zitrone", None),
        ("1 Schale einer Bio-Orange", "schale einer bio-orange", None),
        ("1 Schale (Bio-)Zitrone", "schale zitrone", None),
        ("1 Schale Limette, abgerieben", "schale limette", None),
        ("1 Schale, abgerieben", "schale", None),
        ("Schale 1 Mandarine", "schale 1 mandarine", None),
        ("1 Schale Klementine", "schale klementine", None),
        ("2 Schalotten", "schalotten", None),
        ("3 cm Ingwer", "ingwer", "cm"),
        ("100 g Bratspeck in Tranchen", "bratspeck", "g"),
        ("500 g Eglifilets ohne Haut", "eglifilets", "g"),
        # The cut as a second choice takes its "oder" along.
        ("500 g Eglifilets mit oder ohne Haut", "eglifilets", "g"),
        ("500 g Lachs im Stück oder in Tranchen", "lachs", "g"),
        ("500 g Lachs mit Butter oder ohne Haut", "lachs mit butter oder", "g"),
        ("500 g Rindfleisch im Stück oder in Würfeln", "rindfleisch", "g"),
        ("50 g gesalzene, geröstete Pistazien", "geröstete pistazien", "g"),
        ("300 g Rüebli , in Würfeli", "rüebli", "g"),
        # a lower-case line keeps its first part: no noun follows
        ("tomate, gewürfelt", "tomate", None),
    ],
)
def test_swiss_units_and_cut_qualifiers(line: str, name: str, unit: str | None) -> None:
    parsed = parse_ingredient(line)
    assert parsed.name == name
    assert parsed.unit == unit


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("1 Bundzwiebel mit dem Grün , fein geschnitten", "bundzwiebel"),
        ("Pfeffer aus der Mühle", "pfeffer"),
    ],
)
def test_serving_qualifiers_at_the_end(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name", "unit"),
    [
        # Chefkoch nests notes in brackets; no stray bracket may stay in the name.
        ("500 ml Milch (ca. 250–500 ml (abhängig von der Saucenmenge))", "milch", "ml"),  # noqa: RUF001
        ("3 EL Käse (frisch geriebener (z. B. Parmesan oder Pecorino))", "käse", "el"),
        ("150 g Kerne (gemischte nach Wahl (z. B. Kürbiskerne, Leinsamen))", "kerne", "g"),
        # Chefkoch's size abbreviations, also in front of a unit
        ("7 m.-große Champignons", "champignon", None),
        ("1 m.-große Möhre(n)", "möhre", None),
        ("1 kl. Dose/n Tomaten, stückige (ca. 400 g)", "tomate", "dose"),
    ],
)
def test_chefkoch_brackets_and_size_words(line: str, name: str, unit: str | None) -> None:
    parsed = parse_ingredient(line)
    assert parsed.name == name
    assert parsed.unit == unit


@pytest.mark.parametrize(
    ("line", "name"),
    [
        # Chefkoch writes the flavour of ice cream in brackets: it names ice cream, not ice cubes.
        ("200 g Eis (Vanille)", "vanilleeis"),
        ("4 Kugeln Eis (Schoko)", "schokoeis"),
        ("1 Becher Eis (Schokolade)", "schokoladeneis"),
        ("4 Kugeln Eis (Erdbeere)", "erdbeereis"),
        ("200 g Eis (Stracciatella)", "stracciatellaeis"),
        ("200 g Fruchteis (Sorbet)", "fruchtsorbet"),
        ("4 Kugeln Erdbeereis (Wassereis)", "erdbeersorbet"),
        ("200 g Eis (Sorbet)", "sorbet"),
        ("200 g Vanilleeis (Sorbet)", "vanilleeis"),
        ("200 g Vanille-Eis (Sorbet)", "vanille-eis"),
        ("Vanille Erdbeer Eis (Sorbet)", "vanille erdbeer eis"),
        ("Vanille-Kirsch-Eis (Sorbet)", "vanille-kirsch-eis"),
        ("Schokokirscheis (Sorbet)", "schokokirscheis"),
        ("200 g gemischtes Fruchteis (Sorbet)", "gemischtes fruchtsorbet"),
        ("4 Kugeln selbstgemachtes Erdbeereis (Sorbet)", "selbstgemachtes erdbeersorbet"),
        # Any other bracket stays a note, and plain "Eis" stays plain.
        ("Eis (Würfel)", "eis"),
        ("200 g Eis (zum Servieren)", "eis"),
        ("200 g Eis", "eis"),
        ("2 EL Mandeln (Vanille)", "mandel"),
    ],
)
def test_flavour_bracket_names_ice_cream(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


class TestThousandsDot:
    """ "1.000 g" is a kilo: the dot before three digits groups thousands in front of g and ml."""

    @pytest.mark.parametrize(
        ("line", "amount", "unit", "name"),
        [
            ("1.000 g Mehl", 1000.0, "g", "mehl"),
            ("1.500 g Sauerkraut", 1500.0, "g", "sauerkraut"),
            ("2.500 ml Milch", 2500.0, "ml", "milch"),
            ("12.500 g Reis", 12500.0, "g", "reis"),
            ("1.000g Mehl", 1000.0, "g", "mehl"),
            ("1.000 Gramm Mehl", 1000.0, "g", "mehl"),
            ("ca. 1.200 g Poulet", 1200.0, "g", "poulet"),
            ("1.000-1.500 g Kartoffeln", 1000.0, "g", "kartoffel"),
        ],
    )
    def test_dot_before_three_digits_is_thousands(
        self, line: str, amount: float, unit: str, name: str
    ) -> None:
        result = parse_ingredient(line)
        assert (result.amount, result.unit, result.name) == (amount, unit, name)

    @pytest.mark.parametrize(
        ("line", "amount", "unit"),
        [
            ("1.250 kg Mehl", 1.25, "kg"),
            ("1.000 l Wasser", 1.0, "l"),
            ("1.5 kg Mehl", 1.5, "kg"),
            ("1.25 g Agar", 1.25, "g"),
            ("0.500 g Safran", 0.5, "g"),
            ("1,5 g Mehl", 1.5, "g"),
            ("1.000 Glas Honig", 1.0, "glas"),
            ("800-1.000 g Mehl", 800.0, "g"),
        ],
    )
    def test_other_dots_stay_decimals(self, line: str, amount: float, unit: str) -> None:
        result = parse_ingredient(line)
        assert (result.amount, result.unit) == (pytest.approx(amount), unit)

    def test_a_kilo_and_a_half_carries_the_dish(self) -> None:
        built = build_recipe_dict(
            "https://example.org/eintopf",
            "eintopf",
            {
                "title": "Eintopf",
                "ingredients": ["1.500 g Sauerkraut", "300 g Kartoffeln", "1 Zwiebel"],
                "instructions": "Alles schmoren.",
            },
        )
        roles = {i["canonical_name"]: i["role"] for i in built["ingredients"]}
        assert roles["sauerkraut"] == "defining", roles
