"""Tests for state_behind.py: how a food is kept, behind the comma of a line with more words."""

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Kartoffeln und Forelle, geräuchert", "kartoffeln und räucherforelle"),
        ("kartoffeln und forelle, geräuchert", "kartoffeln und räucherforelle"),
        ("Kartoffeln mit Forelle, geräuchert", "kartoffeln mit räucherforelle"),
        ("Zucchini und Lachs, kalt geräuchert, in Scheiben", "zucchini und räucherlachs"),
        ("Kartoffeln und Lachs, gebeizt", "kartoffeln und gebeizter lachs"),
        ("Reis und Kabeljau, gesalzen", "reis und gesalzener kabeljau"),
        ("Reis und Kabeljau, getrocknet", "reis und getrockneter kabeljau"),
        ("Kartoffeln und Rindfleisch, getrocknet", "kartoffeln und getrocknetes rindfleisch"),
        # The food need not stand right in front of the comma, nor the state right behind it.
        ("Wilder Lachs, geräuchert", "wilder räucherlachs"),
        ("Forelle mit Kopf, geräuchert", "räucherforelle mit kopf"),
        ("Lachs mit Haut, gesalzen", "gesalzener lachs"),
        ("Lachs aus Norwegen, geräuchert", "räucherlachs aus norwegen"),
        ("Lachs mit Dill, gebeizt", "gebeizter lachs mit dill"),
        ("Forelle und Kartoffeln, geräuchert", "räucherforelle und kartoffeln"),
        ("Forelle und Lachs, geräuchert", "räucherforelle und räucherlachs"),
        ("200 g wilder Lachs (Bio), geräuchert", "wilder räucherlachs"),
        ("Forelle, ohne Haut, geräuchert", "räucherforelle"),
        ("Lachs, in Stücken, geräuchert", "räucherlachs"),
        ("Forelle, am besten geräuchert", "räucherforelle"),
        ("Forelle, möglichst geräuchert", "räucherforelle"),
        ("Forelle, über Buchenholz geräuchert", "räucherforelle"),
        ("Lachs in Scheiben, gesalzen", "gesalzener lachs"),
        ("Forelle am Stück, getrocknet", "getrocknete forelle"),
        # A state of the next food ends the note, it does not hide what stands in front of it.
        ("Wilder Lachs, geräuchert, mit getrocknetem Dill", "wilder räucherlachs"),
        ("Forelle mit Haut, geräuchert, dazu gesalzene Butter", "räucherforelle"),
        # A fraction is no choice.
        ("Lachs mit 1/2 TL Dill, gebeizt", "gebeizter lachs mit 1/2 tl dill"),
        ("Forelle mit 1/2 Zitrone, geräuchert", "räucherforelle mit 1/2 zitrone"),
        # Not only patted dry.
        ("Wilde Forelle, gewaschen, luftgetrocknet", "wilde getrocknete forelle"),
        ("Wilde Forelle, gewaschen, getrocknet, geräuchert", "wilde räucherforelle"),
        ("Wilder Lachs (oder Tofu), geräuchert", "wilder räucherlachs oder tofu"),
        # An allergen note or a marinade makes no plant version of the fish.
        ("Wilder Lachs (Fisch, Soja), geräuchert", "wilder räucherlachs"),
        ("Wilder Lachs (Soja, Ingwer), geräuchert", "wilder räucherlachs"),
        ("Lachs auf Karotten, geräuchert", "räucherlachs auf karotten"),
        # "Mit" and a part of the fish end what the dish does without.
        ("Suppe ohne Sahne mit Lachs, geräuchert", "suppe ohne sahne mit räucherlachs"),
        ("Forelle ohne Haut und Lachs, geräuchert", "räucherforelle ohne haut und räucherlachs"),
        # Ham without a name in front, and dried meat with a word there.
        ("Reis und Schinken, luftgetrocknet", "reis und luftgetrockneter schinken"),
        ("Mageres Rindfleisch, getrocknet", "mageres getrocknetes rindfleisch"),
        # Dried food is cut, pitted, seasoned and marinated too.
        ("Rindfleisch, in Streifen geschnitten, getrocknet", "getrocknetes rindfleisch"),
        ("Rindfleisch, gewürzt und getrocknet", "getrocknetes rindfleisch"),
        ("Zwetschgen (entsteint, getrocknet)", "dörrzwetschgen"),
        # So is sulphured, sweetened, cooked, rolled, certified or processed food.
        ("Pflaumen (geschwefelt, getrocknet)", "dörrpflaumen"),
        ("Pflaumen (gezuckert, getrocknet)", "dörrpflaumen"),
        ("Feigen (geschwefelt, getrocknet)", "getrocknete feigen"),
        ("Rindfleisch, gebraten, getrocknet", "getrocknetes rindfleisch"),
        ("Tomaten (blanchiert, getrocknet)", "getrocknete tomaten"),
        ("Rindfleisch, gerollt, getrocknet", "getrocknetes rindfleisch"),
        ("Rindfleisch, abgehangen, getrocknet", "getrocknetes rindfleisch"),
        ("Tomaten (zertifiziert, getrocknet)", "getrocknete tomaten"),
        ("Tomaten (passiert und getrocknet)", "getrocknete tomaten"),
        ("Basilikum (gerebelt, getrocknet)", "getrocknetes basilikum"),
        ("Tomaten (gewaschen, sonnen getrocknet)", "getrocknete tomaten"),
        ("Pflaumen (von Steinen befreit, getrocknet)", "dörrpflaumen"),
        # Dried food is washed or trimmed first as well: one other step keeps it dried.
        ("Pflaumen (gewaschen, geschwefelt, getrocknet)", "dörrpflaumen"),
        ("Pflaumen (geschwefelt, gewaschen, getrocknet)", "dörrpflaumen"),
        ("Pflaumen, gewaschen, entsteint und getrocknet", "dörrpflaumen"),
        ("Pflaumen, entsteint, gewaschen und getrocknet", "dörrpflaumen"),
        ("Pflaumen (gewaschen, getrocknet, ungeschwefelt)", "dörrpflaumen"),
        ("Geschwefelte Pflaumen (gewaschen, getrocknet)", "geschwefelte dörrpflaumen"),
        ("Feigen (gewaschen, gezuckert, getrocknet)", "getrocknete feigen"),
        ("Tomaten (gewaschen, blanchiert, getrocknet)", "getrocknete tomaten"),
        ("Tomaten (gewaschen, unbekannt, getrocknet)", "getrocknete tomaten"),
        (
            "Rindfleisch (pariert, in Streifen geschnitten, getrocknet)",
            "getrocknetes rindfleisch",
        ),
        (
            "Rindfleisch, in Streifen geschnitten, pariert und getrocknet",
            "getrocknetes rindfleisch",
        ),
        ("Rindfleisch, gewaschen und gesalzen, getrocknet", "getrocknetes rindfleisch"),
        (
            "Mageres Rindfleisch (gesalzen, gewaschen, getrocknet)",
            "mageres getrocknetes rindfleisch",
        ),
        # Cooled down after cooking is no cleaning.
        ("Rindfleisch, gekocht und abgekühlt, getrocknet", "getrocknetes rindfleisch"),
        ("Pflaumen (abgekühlt, gekocht, getrocknet)", "dörrpflaumen"),
        ("Pflaumen (ausgekühlt, getrocknet)", "dörrpflaumen"),
        # A bracket at "getrocknet" counts with another step behind it too.
        (
            "Rindfleisch, gewaschen, getrocknet (eingeweicht), in Streifen",
            "getrocknetes rindfleisch",
        ),
        ("Rindfleisch, gewaschen, getrocknet (in Öl), in Scheiben", "getrocknetes rindfleisch"),
        (
            "Rindfleisch, gewaschen, getrocknet (geräuchert), in Scheiben",
            "geräuchertes rindfleisch",
        ),
        ("Lachs, gewaschen und getrocknet (geräuchert), in Scheiben", "räucherlachs"),
        ("Pflaumen (gewaschen, getrocknet [eingeweicht], halbiert)", "dörrpflaumen"),
        # What the bracket of the food says holds with a way of keeping it at the end too.
        (
            "Rindfleisch (gesalzen), gewaschen, getrocknet, mariniert",
            "getrocknetes mariniertes rindfleisch",
        ),
        (
            "Gekochtes Rindfleisch, gewaschen, getrocknet, fein gehackt",
            "gekochtes getrocknetes gehacktes rindfleisch",
        ),
        (
            "Schweinefleisch (aufgetaut, getrocknet [ohne Haut], fein gehackt)",
            "gehacktes schweinefleisch",
        ),
        # So does the dried product by its own name.
        ("Rindfleisch, gewaschen, getrocknet (Jerky)", "getrocknetes rindfleisch"),
        ("Pflaumen, gewaschen, getrocknet (Trockenpflaumen)", "dörrpflaumen"),
        ("Kabeljau, gewaschen, getrocknet (Stockfisch)", "getrockneter kabeljau"),
        # Sorted or plucked is not washed.
        ("Feigen (handverlesen, getrocknet)", "getrocknete feigen"),
        ("Feigen (handverlesen), getrocknet", "getrocknete feigen"),
        ("Pflaumen (erlesen, getrocknet)", "dörrpflaumen"),
        ("Pflaumen (verlesen), getrocknet", "dörrpflaumen"),
        ("Tomaten (handverlesen, getrocknet)", "getrocknete tomaten"),
        ("Handverlesene Tomaten (getrocknet)", "handverlesene getrocknete tomaten"),
        ("Handverlesene Feigen (getrocknet)", "handverlesene getrocknete feigen"),
        ("Basilikum (abgezupft, getrocknet)", "getrocknetes basilikum"),
        ("Basilikum (gezupft), getrocknet", "getrocknetes basilikum"),
        # A step in the bracket of the food is one in front, too.
        ("Rindfleisch (gesalzen), gewaschen, getrocknet", "getrocknetes rindfleisch"),
        ("Rindfleisch (gekocht), gewaschen, getrocknet", "getrocknetes rindfleisch"),
        ("Rindfleisch (Bio) (gewürfelt), gewaschen, getrocknet", "getrocknetes rindfleisch"),
        (
            "Schweinefleisch (in Streifen geschnitten), gewaschen, getrocknet",
            "getrocknetes schweinefleisch",
        ),
        (
            "Mageres Rindfleisch (über Nacht eingeweicht), gewaschen, getrocknet",
            "mageres getrocknetes rindfleisch",
        ),
        ("Pflaumen (entsteint), gewaschen, getrocknet", "dörrpflaumen"),
        # Only dried food is soaked, ground or kept in oil or alcohol.
        ("Pflaumen (gewaschen, getrocknet, eingeweicht)", "dörrpflaumen"),
        ("Pflaumen (gewaschen, getrocknet), über Nacht eingeweicht", "dörrpflaumen"),
        ("Pflaumen (gewaschen, getrocknet, in Rum eingelegt)", "dörrpflaumen"),
        ("Pflaumen (gewaschen, getrocknet), geschwefelt", "dörrpflaumen"),
        ("Feigen (gewaschen, getrocknet, in warmem Wasser eingeweicht)", "getrocknete feigen"),
        ("Feigen (gewaschen, getrocknet, in Öl)", "getrocknete feigen"),
        ("Tomaten (gewaschen, getrocknet und in Öl eingelegt)", "getrocknete tomaten"),
        ("Tomaten, gewaschen, getrocknet und in Öl eingelegt", "getrocknete tomaten"),
        ("Rindfleisch, gewaschen, getrocknet, über Nacht eingeweicht", "getrocknetes rindfleisch"),
        ("Rindfleisch (gewaschen, getrocknet), in Olivenöl", "getrocknetes rindfleisch"),
        ("Basilikum (gewaschen, getrocknet, gerebelt)", "getrocknetes basilikum"),
        # A word nobody listed counts within a step as well.
        ("Rindfleisch (gewaschen in Scheiben, getrocknet)", "getrocknetes rindfleisch"),
        ("Tomaten (halbiert gewaschen, getrocknet)", "getrocknete tomaten"),
        # A cut, salt or oil in the bracket of the food is something done to it.
        ("Pflaumen (ohne Stein), gewaschen, getrocknet", "dörrpflaumen"),
        ("Forelle (gesalzen), getrocknet", "gesalzene forelle"),
        ("Tomaten (gewaschen, halbiert), getrocknet", "getrocknete tomaten"),
        ("Rindfleisch (mit Salz), gewaschen, getrocknet", "getrocknetes rindfleisch"),
        ("Tomaten (in Streifen), gewaschen, getrocknet", "getrocknete tomaten"),
        ("Tomaten (in Öl), gewaschen, getrocknet", "getrocknete tomaten"),
        ("Lachs (à 300 g, mariniert), gewaschen, getrocknet", "getrockneter lachs"),
        # A bracket at a cleaning step is one in front, one at "getrocknet" is a step behind it.
        ("Rindfleisch, gewaschen (gesalzen), getrocknet", "getrocknetes rindfleisch"),
        ("Pflaumen, gewaschen (entsteint), getrocknet", "dörrpflaumen"),
        ("Pflaumen, gewaschen, getrocknet (eingeweicht)", "dörrpflaumen"),
        ("Tomaten, gewaschen, getrocknet (in Öl)", "getrocknete tomaten"),
        ("Forelle, gewaschen, getrocknet (geräuchert)", "räucherforelle"),
        ("Pflaumen (gewaschen, getrocknet), in Rum getränkt", "dörrpflaumen"),
        ("Pflaumen (gewaschen, getrocknet), in Rum mariniert", "dörrpflaumen"),
        ("Pflaumen (gewaschen, getrocknet), rehydriert", "dörrpflaumen"),
        ("Pflaumen (gewaschen, getrocknet), in Grappa", "dörrpflaumen"),
        ("Pflaumen (gewaschen, getrocknet), in heißem Wasser quellen lassen", "dörrpflaumen"),
        ("Pflaumen (gewaschen, getrocknet), zum Einweichen", "dörrpflaumen"),
    ],
)
def test_the_state_goes_to_the_food_it_is_said_of(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Kartoffeln und Forelle, nicht geräuchert", "kartoffeln und forelle"),
        ("Kartoffeln und Forelle, gewürfelt", "kartoffeln und forelle"),
        ("Veganer Lachs, geräuchert", "veganer lachs"),
        ("Zucchini ohne Lachs, geräuchert", "zucchini ohne lachs"),
        ("Sauce für Lachs, geräuchert", "sauce für lachs"),
        # Seasoning is no curing, and salt or drying is said of the last food alone.
        ("Nudeln mit Lachs, gesalzen und gepfeffert", "nudeln mit lachs"),
        ("Lachs mit gebratenem Spargel, gesalzen", "lachs mit gebratenem spargel"),
        ("Lachs mit Tomaten, getrocknet", "lachs mit getrocknete tomaten"),
        ("Forelle in Butter, gesalzen", "forelle in butter"),
        ("Lachs vom Grill, gesalzen", "lachs vom grill"),
        ("Lachs aus dem Ofen, gesalzen", "lachs aus dem ofen"),
        ("Lachs in Dill, getrocknet", "lachs in dill"),
        ("Wilder Lachs (vegan), geräuchert", "wilder lachs"),
        ("Wilder Lachs vegan, geräuchert", "wilder lachs vegan"),
        ("Kartoffeln und Lachs (Tofu), geräuchert", "kartoffeln und lachs"),
        ("Kartoffeln und Lachs (aus Karotten), geräuchert", "kartoffeln und lachs"),
        # The state belongs to the food behind the comma.
        ("Wilder Lachs, geräucherte Forelle", "wilder lachs und geräucherte forelle"),
        ("Forelle, Tofu, geräuchert", "forelle und tofu"),
        # Named after the fish or made of plants, also without a bracket.
        ("Lachs aus Karotten, geräuchert", "lachs aus karotten"),
        ("Lachs aus Seitan, gebeizt", "lachs aus seitan"),
        ("Lachs auf Sojabasis, geräuchert", "lachs auf sojabasis"),
        ("Tofu Typ Lachs, geräuchert", "tofu typ lachs"),
        # What the dish does without runs over several words.
        ("Tofu anstelle von frischem Lachs, geräuchert", "tofu anstelle von frischem lachs"),
        ("Paprikapulver für Fleisch und Fisch, geräuchert", "paprikapulver für fleisch und fisch"),
        ("Tofu statt Speck und Lachs, geräuchert", "tofu statt speck und lachs"),
        ("Tofu, kein Fisch, geräuchert", "tofu und kein fisch"),
        # A word in between would hide the listed name.
        ("Parma Schinken, luftgetrocknet", "parma schinken"),
        ("Serrano Schinken, luftgetrocknet", "serrano schinken"),
        ("Schwarzwälder Schinken, luftgetrocknet", "schwarzwälder schinken"),
        ("Melone und Parma Schinken, luftgetrocknet", "melone und parma schinken"),
        ("Bündner Fleisch, getrocknet", "bündner fleisch"),
        ("Getrocknete Feige, luftgetrocknet", "getrocknete feige"),
        # Choices and pickled vegetables are read by rules of their own.
        ("Kartoffeln oder Forelle, geräuchert", "kartoffeln oder räucherforelle"),
        ("Kartoffeln und Gurken, eingelegt", "kartoffel und eingelegte gurken"),
    ],
)
def test_the_state_stays_away_from_other_foods(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("4 Forellen, gewaschen, getrocknet", "forellen"),
        ("4 Forellen (gewaschen, getrocknet)", "forellen"),
        ("Forelle (ausgenommen, gewaschen, getrocknet)", "forelle"),
        ("Lachsfilet, abgespült und getrocknet", "lachsfilet"),
        ("Lachsfilet (gewaschen und gut getrocknet)", "lachsfilet"),
        ("Petersilie und Forelle, gewaschen und getrocknet", "petersilie und forelle"),
        ("1 Bund Basilikum, gewaschen, getrocknet", "basilikum"),
        ("1 Bund Basilikum (gewaschen, getrocknet)", "basilikum"),
        ("1 Bund gewaschenes Basilikum, getrocknet", "gewaschenes basilikum"),
        ("500 g kleine Tomaten, gewaschen, getrocknet und halbiert", "tomate"),
        ("500 g Tomaten (gewaschen und getrocknet)", "tomate"),
        ("Zwetschgen, gewaschen und getrocknet", "zwetschgen"),
        ("Zwetschgen (gewaschen und getrocknet)", "zwetschgen"),
        ("Lachsfilet, aufgetaut und getrocknet", "lachsfilet"),
        ("Lachsfilet (aufgetaut, getrocknet)", "lachsfilet"),
        ("Aufgetautes Lachsfilet, getrocknet", "aufgetautes lachsfilet"),
        ("Lachsfilet, entgrätet und getrocknet", "lachsfilet"),
        ("Lachsfilet, enthäutet und getrocknet", "lachsfilet"),
        ("Lachsfilet, trocken getupft, getrocknet", "lachsfilet"),
        ("Lachsfilet, trockengetupft, getrocknet", "lachsfilet"),
        ("Lachsfilet, tiefgekühlt, getrocknet", "lachsfilet"),
        ("Lachsfilet, tiefgefroren, getrocknet", "lachsfilet"),
        ("Lachsfilet, von Gräten befreit, getrocknet", "lachsfilet"),
        ("Forelle, von Haut und Gräten befreit, getrocknet", "forelle"),
        ("Forelle, geschuppt und getrocknet", "forelle"),
        ("Forelle, filetiert und getrocknet", "forelle"),
        ("4 Forellen, küchenfertig, getrocknet", "forellen"),
        ("Rindfleisch, gewaschen und getrocknet", "rindfleisch"),
        ("Rindfleisch (gewaschen und getrocknet)", "rindfleisch"),
        ("Rindfleisch, gewaschen, getrocknet, mariniert", "mariniertes rindfleisch"),
        ("Mageres Rindfleisch, gewaschen und getrocknet", "mageres rindfleisch"),
        ("Zwiebeln und Rindfleisch, gewaschen und getrocknet", "zwiebeln und rindfleisch"),
        ("Schweinefleisch vom Hals, gewaschen und getrocknet", "schweinefleisch vom hals"),
        # Several cleaning steps, and words that are no step.
        ("Lachsfilet (aufgetaut, abgespült, entgrätet und getrocknet)", "lachsfilet"),
        ("Lachsfilet, Bio, gewaschen, ohne Haut, getrocknet", "lachsfilet"),
        ("Lachsfilet (gewaschen, aus Norwegen, getrocknet)", "lachsfilet"),
        ("Tomaten, klein, gewaschen und getrocknet", "tomate"),
        ("Rindfleisch, unter kaltem Wasser abgespült, getrocknet", "rindfleisch"),
        ("Forelle, innen und außen gründlich gewaschen, getrocknet", "forelle"),
        ("Lachsfilet, im Kühlschrank aufgetaut, mit Küchenpapier getrocknet", "lachsfilet"),
        ("Rindfleisch, vom Metzger pariert, getrocknet", "rindfleisch"),
        # The bracket of the food names no other step.
        ("Rindfleisch (Bio), gewaschen, getrocknet", "rindfleisch"),
        ("Rindfleisch (aus Italien), gewaschen, getrocknet", "rindfleisch"),
        ("Schweinefleisch (gewaschen), getrocknet", "schweinefleisch"),
        # What the cook does with fresh food too.
        ("Pflaumen (gewaschen, getrocknet, entsteint)", "pflaume"),
        ("Rindfleisch, gewaschen, getrocknet und in Scheiben geschnitten", "rindfleisch"),
        ("Rindfleisch, gewaschen, getrocknet, in Öl angebraten", "rindfleisch"),
        # An amount, a kind or a quality in the bracket of the food is nothing done to it.
        ("4 Forellen (à 300 g), gewaschen und getrocknet", "forellen"),
        ("4 Forellen (à ca. 300 g), gewaschen und getrocknet", "forellen"),
        ("4 Forellen (300 g pro Stück), gewaschen und getrocknet", "forellen"),
        ("4 Forellen (à 300 g, gewaschen, getrocknet)", "forellen"),
        ("4 Lachsfilets (à 150 g, ohne Haut), gewaschen, getrocknet", "lachsfilets"),
        ("2 Lachsfilets (300 Gramm), gewaschen, getrocknet", "lachsfilets"),
        ("4 Tomaten (à 100 g), gewaschen, getrocknet", "tomate"),
        ("6 Pflaumen (à 50 g), gewaschen, getrocknet", "pflaume"),
        ("Lachsfilet (frisch oder TK), gewaschen, getrocknet", "lachsfilet"),
        ("Lachsfilet (Sushi-Qualität), gewaschen, getrocknet", "lachsfilet"),
        ("Lachsfilet (z. B. Wildlachs), gewaschen, getrocknet", "lachsfilet"),
        ("Kabeljau (Rückenfilet), gewaschen, getrocknet", "kabeljau"),
        ("Forelle (wild gefangen), gewaschen, getrocknet", "forelle"),
        ("2 Forellen (Gesamtgewicht 800 g), gewaschen, getrocknet", "forellen"),
        ("500 g Tomaten (Cherry), gewaschen, getrocknet", "tomate"),
        ("Basilikum (oder Petersilie), gewaschen, getrocknet", "basilikum oder petersilie"),
        # Neither is one at a cleaning step or at "getrocknet".
        ("4 Forellen, gewaschen und getrocknet (à 300 g)", "forellen"),
        ("4 Lachsfilets, abgespült und getrocknet (ohne Haut)", "lachsfilets"),
        ("Lachsfilet, aufgetaut (TK), getrocknet", "lachsfilet"),
        ("Lachsfilet, abgespült (unter kaltem Wasser) und getrocknet", "lachsfilet"),
        ("Forelle, küchenfertig (ausgenommen), gewaschen, getrocknet", "forelle"),
        ("500 g Tomaten, gewaschen und getrocknet (halbiert)", "tomate"),
        ("1 Bund Basilikum, gewaschen, getrocknet (Blätter abgezupft)", "basilikum"),
        # A cleaning step in the bracket of the food is enough.
        ("Forelle (küchenfertig), getrocknet", "forelle"),
        ("Lachsfilet (TK, aufgetaut), getrocknet", "lachsfilet"),
        ("Tomaten (gewaschen), getrocknet", "tomate"),
        # Herbs are sorted and plucked.
        ("Basilikum, verlesen, gewaschen, getrocknet", "basilikum"),
        ("Basilikum (Blätter abgezupft), gewaschen, getrocknet", "basilikum"),
        ("Handverlesene Tomaten, gewaschen, getrocknet", "handverlesene tomaten"),
        ("Feigen (handverlesen), gewaschen, getrocknet", "feigen"),
        # A step behind the bracket at "getrocknet" does not make its amount a state.
        ("4 Forellen, gewaschen und getrocknet (à 300 g), in Stücken", "forellen"),
        # Not the dried product.
        ("Kabeljau, gewaschen, getrocknet (kein Stockfisch)", "kabeljau"),
    ],
)
def test_food_that_is_washed_and_patted_dry_stays_fresh(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        # The bracket of the food, next to a food of a department and one only the lists know.
        ("500 g Rindfleisch (gesalzen), gewaschen, getrocknet, {}", "getrocknetes rindfleisch"),
        ("Rindfleisch (gekocht), gewaschen, getrocknet, {}", "getrocknetes rindfleisch"),
        (
            "Schweinefleisch (in Streifen geschnitten), gewaschen, getrocknet, {}",
            "getrocknetes schweinefleisch",
        ),
        ("Pflaumen (mit Zucker), gewaschen, getrocknet, {}", "dörrpflaumen"),
        # At the cleaning step and at "getrocknet".
        ("Rindfleisch, gewaschen (gesalzen), getrocknet, {}", "getrocknetes rindfleisch"),
        ("Rindfleisch, gewaschen, getrocknet (eingeweicht), {}", "getrocknetes rindfleisch"),
        ("Schweinefleisch, gewaschen, getrocknet (in Öl), {}", "getrocknetes schweinefleisch"),
        ("Rindfleisch, gewaschen, getrocknet (geschwefelt), {}", "getrocknetes rindfleisch"),
        ("Rindfleisch, gewaschen, getrocknet (geräuchert), {}", "geräuchertes rindfleisch"),
        ("Lachs, gewaschen, getrocknet (geräuchert), {}", "räucherlachs"),
        # Not the words of the bracket as foods of the list.
        (
            "Rindfleisch (mit Zwiebeln, gewürfelt), gewaschen, getrocknet, {}",
            "getrocknetes rindfleisch",
        ),
        # Still only patted dry.
        ("Rindfleisch, gewaschen, getrocknet, {}", "rindfleisch"),
        ("4 Forellen (à 300 g), gewaschen und getrocknet, {}", "forellen"),
        ("Rindfleisch (Bio), gewaschen, getrocknet, {}", "rindfleisch"),
        ("Lachsfilet (TK, aufgetaut), getrocknet, {}", "lachsfilet"),
        ("Lachs, gewaschen, getrocknet (nicht geräuchert), {}", "lachs"),
    ],
)
@pytest.mark.parametrize("second", ["Butter", "Mandelmus"])
def test_a_bracket_counts_in_a_list_of_foods_too(line: str, name: str, second: str) -> None:
    assert parse_ingredient(line.format(second)).name == f"{name} und {second.lower()}"
    in_front = f"{second}, {line.removeprefix('500 g ').removesuffix(', {}')}"
    if not in_front.startswith(f"{second}, 4 "):
        assert parse_ingredient(in_front).name == f"{second.lower()} und {name}"


def test_a_bracket_of_another_food_says_nothing_of_the_meat() -> None:
    line = "Kartoffeln (gekocht), Rindfleisch, gewaschen, getrocknet"
    assert parse_ingredient(line).name == "kartoffel und rindfleisch"


def test_a_dried_food_next_to_the_fish_does_not_dry_it() -> None:
    line = "4 Forellen, gewaschen, getrocknet, dazu Trockentomaten"
    assert "getrocknete forelle" not in parse_ingredient(line).name


def test_many_digits_next_to_a_cleaning_step_are_read_at_once() -> None:
    line = f"Lachs, gewaschen {'0 1 2 3 4 5 6 7 8 9 ' * 4}mal, getrocknet"
    assert parse_ingredient(line).name == "getrockneter lachs"
