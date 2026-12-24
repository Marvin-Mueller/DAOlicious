"""A food after "mit" in the title: what the dish is about, or served with it?"""

from __future__ import annotations

import pytest

from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.title_side import dish_part, names_only_a_companion


@pytest.mark.parametrize(
    ("title", "expected"),
    [
        ("Lachs aus dem Ofen mit Zitrone", "Lachs aus dem Ofen"),
        ("Kabeljau auf Tomaten mit Oliven", "Kabeljau"),
        ("Salmon with lemon", "Salmon"),
        ("Mitternachtssuppe", "Mitternachtssuppe"),
        ("Mit Käse überbackene Tomaten", "Mit Käse überbackene Tomaten"),
    ],
)
def test_dish_part(title: str, expected: str) -> None:
    assert dish_part(title) == expected


@pytest.mark.parametrize(
    ("title", "name", "others"),
    [
        ("Lachs mit Zitrone", "zitrone", ["lachsfilet", "dill"]),
        ("Salmon with lemon", "lemon", ["salmon"]),
        ("Miesmuscheln in Weißwein", "weißwein", ["miesmuschel"]),
        # The food in front of the frame word is the dish.
        ("Kürbissuppe mit Ingwer", "ingwer", ["kürbis", "gemüsebouillon"]),
        ("Randensalat mit Meerrettich", "meerrettich", ["rande"]),
        ("Käsekuchen mit Erdbeeren", "erdbeere", ["käse", "ei"]),
        # A dish known by its own name.
        ("Brownies mit Baumnüssen", "baumnuss", ["schokolade", "mehl"]),
        ("Vegane Brownies mit Himbeeren", "himbeere", ["vegane butter", "mehl"]),
        ("Panna cotta mit Beeren", "beere", ["rahm"]),
        ("Topfen mit Beeren", "beere", ["topfen"]),
        # The same food in another cut, and with its own adjective in the line.
        ("Schweinsbraten mit Dunkelbier", "bier", ["schweinshals"]),
        ("Rote Linsensuppe mit Tomaten", "tomate", ["rote linse"]),
        ("Sommerküche: Lachs mit Zitrone", "zitrone", ["lachs"]),
        # What is missing hides neither the dish next to it nor a dish known by its name.
        ("Laktosefreier Käsekuchen mit Erdbeeren", "erdbeere", ["laktosefreier käse", "ei"]),
        ("Glutenfreie Brownies mit Himbeeren", "himbeere", ["glutenfreies mehl"]),
        ("Kürbissuppe ohne Rahm mit Ingwer", "ingwer", ["kürbis"]),
        ("Pollos con limón", "limón", ["pollo"]),
        # Only the sauce keeps its food, not what is served next to it.
        ("Poulet mit Zitrone und Tomatensauce", "zitrone", ["pouletbrust", "tomate"]),
        # A sauce that is served as it is, and cream or curry powder on the side.
        ("Lachs mit Pesto", "pesto", ["lachs"]),
        ("Lachs mit Basilikumpesto", "pesto", ["lachs"]),
        ("Poulet mit Curry", "currypulver", ["pouletbrust"]),
        ("Poulet in Erdnusscurry", "currypulver", ["pouletbrust", "erdnussbutter"]),
        ("Lachs mit Sauerrahm", "sauerrahm", ["lachs"]),
        ("Kürbissuppe mit Rahm", "rahm", ["kürbis"]),
        ("Kürbissuppe mit Kokosrahm", "kokosrahm", ["kürbis"]),
        ("Linsensuppe mit Haferrahm", "haferrahm", ["linse"]),
        # The missing food is cut off with everything said about it.
        ("Brownies ohne Zucker mit Himbeeren", "himbeere", ["mehl"]),
        ("Brownies (ohne Zucker) mit Himbeeren", "himbeere", ["mehl"]),
        ("Kürbissuppe ohne geriebenen Käse mit Ingwer", "ingwer", ["kürbis"]),
        ("Kürbissuppe ohne Nudeln mit Ingwer", "ingwer", ["kürbis"]),
        ("Kohlenhydratarme Kürbissuppe mit Ingwer", "ingwer", ["kürbis"]),
        ("Warmer Kartoffelsalat mit Radieschen", "radieschen", ["kartoffel"]),
        ("Fischknödel mit Dill", "dill", ["fisch"]),
        # A ball of meat, fish or fruit is a dish of its own.
        ("Rindfleischklösse mit Zitrone", "zitrone", ["rindfleisch"]),
        ("Fleisch-Knödel mit Zitrone", "zitrone", ["fleisch"]),
        ("Lachsknödel mit Spinat", "spinat", ["lachsfilet"]),
        ("Pouletknödel mit Zitrone", "zitrone", ["pouletbrust"]),
        ("Hackknödel mit Tomaten", "tomate", ["hackfleisch"]),
        ("Hackklösse mit Zitrone", "zitrone", ["hackfleisch"]),
        ("Rindsklösse mit Tomaten", "tomate", ["rindshackfleisch"]),
        ("Chicken dumplings with lemon", "lemon", ["chicken"]),
        ("Fish dumplings with lemon", "lemon", ["fish"]),
        ("Pork and ginger dumplings with lemon", "lemon", ["pork", "ginger"]),
        ("Zwetschgenknödel mit Zimt", "zimt", ["zwetschge"]),
        # Behind the sauce word stands another food, and that is what is served.
        ("Lachs mit Pesto-Kartoffeln", "kartoffel", ["lachs"]),
        ("Salmon with pesto potatoes", "potato", ["salmon"]),
        ("Kürbissuppe mit Curry-Croutons", "crouton", ["kürbis"]),
        # Cream of its own kind, as a topping, or in a sauce named after something else.
        ("Kürbissuppe mit Kochsahne", "kochsahne", ["kürbis"]),
        ("Kürbissuppe mit Kochrahm", "kochrahm", ["kürbis"]),
        ("Kürbissuppe mit Kaffeerahm", "kaffeerahm", ["kürbis"]),
        ("Kürbissuppe mit Reissahne", "reissahne", ["kürbis"]),
        ("Kürbissuppe mit Mandelsahne", "mandelsahne", ["kürbis"]),
        ("Kürbissuppe mit Cashew-Sahne", "cashewsahne", ["kürbis"]),
        ("Kürbissuppe mit Schlag-Rahm", "schlagrahm", ["kürbis"]),
        ("Zwetschgenkuchen mit Zimtsahne", "sahne", ["zwetschge"]),
        ("Poulet in Senfrahm", "rahm", ["pouletbrust", "senf"]),
        # A colour alone names no food.
        ("Poulet in rotem Curry", "rote zwiebel", ["pouletbrust"]),
        ("Poulet in rotem Erdnusscurry", "rote zwiebel", ["pouletbrust"]),
        ("Chicken in green curry", "green beans", ["chicken"]),
        ("Poulet in cremigem Senfrahm", "creme fraiche", ["pouletbrust", "senf"]),
        ("Lachs mit rotem Pesto", "rote zwiebel", ["lachs"]),
        ("Beef in red wine sauce", "white wine", ["beef", "red wine"]),
        # A dumpling of berries or cherries is a dish of its own.
        ("Erdbeerknödel mit Vanille", "vanille", ["erdbeere"]),
        ("Himbeerknödel mit Schokolade", "schokolade", ["himbeere"]),
        ("Kirschknödel mit Zimt", "zimt", ["kirsche"]),
        # French "jus de" is juice.
        ("Saumon avec jus de citron", "citron", ["saumon"]),
        ("Saumon avec jus d'orange", "orange", ["saumon"]),
        ("Lachs mit Pesto aus Basilikum auf Linsen", "linse", ["lachs", "basilikum"]),
        ("Ohne Zucker gebackene Brownies mit Himbeeren", "himbeere", ["mehl"]),
        ("Ohne Ei gebackene Kürbissuppe mit Ingwer", "ingwer", ["kürbis"]),
        ("Filling chicken soup with ginger", "ginger", ["chicken"]),
    ],
)
def test_companion(title: str, name: str, others: list[str]) -> None:
    assert names_only_a_companion([name], title, others)


@pytest.mark.parametrize(
    ("title", "name", "others"),
    [
        # Without a connector, or named before it, the title means the food.
        ("Tomatensuppe", "tomate", ["rahm"]),
        ("Tomatensalat mit Tomatenvinaigrette", "tomate", ["zwiebel"]),
        ("Lachs mit Zitrone", "lachsfilet", ["zitrone"]),
        # Starches and frames are filled by what follows.
        ("Pasta mit Tomatensauce", "tomate", ["pasta", "pastawasser"]),
        ("Spaghetti mit Tomaten", "tomate", ["spaghetti"]),
        ("Reis mit Tomaten", "tomate", ["reis"]),
        ("Gnocchi mit Salbeibutter", "butter", ["gnocchi"]),
        ("Kuchen mit Erdbeeren", "erdbeere", ["mehl", "ei"]),
        ("Dinkelkuchen mit Zwetschgen", "zwetschge", ["dinkelmehl"]),
        ("Omelette mit Champignons", "champignon", ["ei"]),
        ("Eis mit Erdbeeren", "erdbeere", ["rahm"]),
        ("Milchreis mit Himbeeren", "himbeere", ["milchreis"]),
        # A line that only repeats the frame word names no other dish.
        ("Curry mit Tomaten", "tomate", ["currypulver", "zwiebel"]),
        ("Salat mit Tomaten", "tomate", ["salatgurke"]),
        ("Cremige Suppe mit Tomaten", "tomate", ["creme fraiche"]),
        # A line that shares only an adjective names no dish either.
        ("Vegane Lasagne mit Linsen", "linse", ["butter"]),
        ("Vegane Lasagne mit Linsen", "linse", ["vegane butter"]),
        ("Vegane Quiche mit Lauch", "lauch", ["vegane margarine"]),
        ("Rotes Curry mit Erdnüssen", "erdnuss", ["rote currypaste"]),
        ("Weisse Lasagne mit Spinat", "spinat", ["weisswein"]),
        ("Weisse Lasagne mit Spinat", "spinat", ["weisskohl"]),
        ("Zuckerfreier Kuchen mit Bananen", "banane", ["zuckerersatz"]),
        ("Frischer Salat mit Tomaten", "tomate", ["frischkäse"]),
        # Starches and frames the vocabulary does not know, in every language with a connector.
        ("Fettuccine mit Champignons", "champignon", ["fettuccine"]),
        ("Orecchiette mit Brokkoli", "brokkoli", ["orecchiette"]),
        ("Rice with mushrooms", "mushroom", ["rice"]),
        ("Bread with tomatoes", "tomato", ["bread"]),
        ("Arroz con tomate", "tomate", ["arroz"]),
        ("Riz avec champignons", "champignon", ["riz"]),
        ("Pâtes avec tomates", "tomate", ["pâtes"]),
        ("Crêpes mit Käse", "käse", ["mehl", "ei", "milch"]),
        ("Waffeln mit Erdbeeren", "erdbeere", ["mehl", "ei"]),
        ("Focaccia mit Tomaten", "tomate", ["mehl", "hefe"]),
        # The dish comes after a time or a place.
        ("Schnell auf dem Tisch: Tomatensuppe", "tomate", ["zwiebel"]),
        ("Soulfood im Winter: Linsensuppe", "linse", ["karotte"]),
        ("Lachs im Winter \u2013 mit Tomaten", "tomate", ["lachs"]),
        # Nothing is named.
        ("Schnelles Abendessen mit Zucchini", "zucchini", ["reis"]),
        # A seasoning in front of a starch is not the dish.
        ("Knoblauch-Spaghetti mit Tomaten", "tomate", ["knoblauch", "spaghetti"]),
        ("Zitronenrisotto mit Spargel", "spargel", ["zitrone", "risottoreis"]),
        # A sauce is what it is named after.
        ("Poulet in Erdnusssauce", "erdnussbutter", ["pouletbrust"]),
        ("Poulet mit Erdnuss-Sauce", "erdnussbutter", ["pouletbrust"]),
        ("Chicken in peanut sauce", "peanut butter", ["chicken"]),
        ("Chicken in creamy peanut butter sauce", "peanut butter", ["chicken"]),
        ("Poulet in Tomaten-Rahm-Sauce", "tomate", ["pouletbrust"]),
        ("Poulet in Tomaten- und Rahmsauce", "tomate", ["pouletbrust"]),
        ("Poulet mit Zitrone und Tomatensauce", "tomate", ["pouletbrust", "zitrone"]),
        ("Pollo con salsa de tomate", "tomate", ["pollo"]),
        ("Poulet in Sauce aus Tomaten und Rahm", "rahm", ["pouletbrust", "tomate"]),
        # A food the title says is missing is not the dish, whatever replaces it.
        ("Käsefreie Lasagne mit Spinat", "spinat", ["lasagneblatt"]),
        ("Käsefreie Lasagne mit Spinat", "spinat", ["veganer käse"]),
        ("Käse-freie Pizza mit Tomaten", "tomate", ["veganer käse"]),
        ("Käse- und fleischfreie Lasagne mit Spinat", "spinat", ["veganer käse"]),
        ("Lasagne ohne Käse und Fleisch mit Spinat", "spinat", ["veganer käse", "fleischersatz"]),
        ("Fleischlose Lasagne mit Linsen", "linse", ["zwiebel"]),
        ("Fleischlose Lasagne mit Linsen", "linse", ["fleischersatz"]),
        ("Fleischlose Bolognese mit Linsen", "linse", ["fleischtomate"]),
        ("Cheese-free lasagne with spinach", "spinach", ["vegan cheese"]),
        ("Dairy and cheese free pizza with tomatoes", "tomato", ["vegan cheese"]),
        ("Lasagna sin pollo con tomate", "tomate", ["pollo vegano"]),
        # A food in front of a starch is part of the frame.
        ("Kartoffelgnocchi mit Pilzen", "pilz", ["kartoffel", "mehl"]),
        ("Kürbis-Gnocchi mit Spinat", "spinat", ["kürbis", "mehl"]),
        ("Kürbisspätzle mit Käse", "käse", ["kürbis", "mehl"]),
        ("Lachs-Fettuccine mit Spinat", "spinat", ["lachs", "fettuccine"]),
        ("Potato pancakes with mushrooms", "mushroom", ["potato"]),
        ("Kartoffelknödel mit Spinat", "spinat", ["kartoffel"]),
        ("Kartoffelklösse mit Spinat", "spinat", ["kartoffel"]),
        ("Kartoffelklöße mit Spinat", "spinat", ["kartoffel"]),
        ("Kartoffelrösti mit Spinat", "spinat", ["kartoffel"]),
        ("Linsenpilaw mit Tomaten", "tomate", ["linse"]),
        ("Potato dumplings with spinach", "spinach", ["potato"]),
        # In a stuffed dish the food is the filling.
        ("Gefüllte Champignons mit Frischkäse", "frischkäse", ["champignon"]),
        ("Champignons mit Frischkäse gefüllt", "frischkäse", ["champignon"]),
        ("Stuffed peppers with feta", "feta", ["pepper"]),
        ("Tomates rellenos con pollo", "pollo", ["tomate"]),
        ("Zucchini mit Ricottafüllung", "ricotta", ["zucchini"]),
        ("Zucchini with ricotta filling", "ricotta", ["zucchini"]),
        # A sauce by another name.
        ("Poulet mit Erdnusspesto", "erdnuss", ["pouletbrust"]),
        ("Poulet mit Pesto aus Erdnüssen", "erdnüsse", ["pouletbrust"]),
        ("Poulet in Erdnusscurry", "erdnussbutter", ["pouletbrust"]),
        ("Chicken in peanut curry", "peanut butter", ["chicken"]),
        ("Poulet in Senfrahm", "senf", ["pouletbrust"]),
        ("Poulet an Pilzsahne", "pilz", ["pouletbrust"]),
        ("Chicken with mushroom gravy", "mushroom", ["chicken"]),
        ("Rindsfilet mit Portweinjus", "portwein", ["rindsfilet"]),
        ("Linsensalat mit Erdnussdressing", "erdnussbutter", ["linse"]),
        ("Poulet an Curry-Sauce", "currypulver", ["pouletbrust"]),
        ("Poulet an Currysauce", "currypulver", ["pouletbrust"]),
        ("Chicken with curry sauce", "curry powder", ["chicken"]),
        ("Chicken with pesto sauce", "pesto", ["chicken"]),
        ("Lachs mit Pesto-Sauce", "pesto", ["lachs"]),
        ("Lachs mit Pesto aus Basilikum auf Linsen", "basilikum", ["lachs", "linse"]),
        ("Poulet in rotem Erdnusscurry", "erdnussbutter", ["pouletbrust"]),
        ("Lachs mit Rote-Bete-Pesto", "rote bete", ["lachs"]),
        ("Beef in red wine sauce", "red wine", ["beef", "white wine"]),
        # The food keeps its colour, in the plural and inflected too.
        ("Chicken with red onion sauce", "red onions", ["chicken"]),
        ("Chicken with red onion gravy", "red onions", ["chicken"]),
        ("Chicken with white bean sauce", "white beans", ["chicken"]),
        ("Poulet mit roter Johannisbeersauce", "rote johannisbeeren", ["pouletbrust"]),
        ("Poulet mit roter Zwiebelsauce", "rote zwiebel", ["pouletbrust", "zwiebel"]),
        ("Poulet mit Sauce aus roten Zwiebeln", "rote zwiebel", ["pouletbrust", "zwiebel"]),
        ("Poulet mit Roter Bete Sauce", "rote bete", ["pouletbrust"]),
        ("Rindsfilet mit Jus aus Portwein", "portwein", ["rindsfilet"]),
        # What is missing is often more than one word.
        ("Pizza ohne geriebenen Käse mit Tomaten", "tomate", ["veganer käse"]),
        ("Pizza ohne Schinken & Käse mit Tomaten", "tomate", ["veganer käse"]),
        ("Kürbis (ohne Schale) Gnocchi mit Spinat", "spinat", ["kürbis"]),
        # How much of something is in it names no food.
        ("Kohlenhydratarme Pizza mit Tomaten", "tomate", ["kohlrabi"]),
        ("Kohlenhydratarmer Auflauf mit Brokkoli", "brokkoli", ["kohlrabi"]),
        ("Käsereiche Pizza mit Tomaten", "tomate", ["käse"]),
        # A theme word in front of the dish is not the dish.
        ("Spargel: Risotto mit Käse", "käse", ["spargel", "risottoreis"]),
        ("Spargel \u2013 Risotto mit Käse", "käse", ["spargel", "risottoreis"]),
    ],
)
def test_no_companion(title: str, name: str, others: list[str]) -> None:
    assert not names_only_a_companion([name], title, others)


def _roles(title: str, lines: list[str], steps: list[str]) -> dict[str, str]:
    raw = {"title": title, "source_url": "", "ingredients": lines, "instructions": steps}
    built = build_recipe_dict("", "t", raw)
    return dict(zip(lines, (line["role"] for line in built["ingredients"]), strict=True))


def test_a_squeeze_of_lemon_is_not_the_salmon() -> None:
    roles = _roles(
        "Lachs mit Zitrone",
        ["600 g Lachsfilet", "1 Zitrone", "2 EL Olivenöl"],
        ["Den Lachs mit Öl bestreichen und backen.", "Mit Zitrone servieren."],
    )
    assert roles["600 g Lachsfilet"] == "defining"
    assert roles["1 Zitrone"] != "defining"


@pytest.mark.parametrize(
    ("title", "lines", "steps", "main"),
    [
        (
            "Gemüsecurry mit Tofu",
            ["250 g Tofu", "300 g Karotten", "2 dl Kokosmilch"],
            ["Den Tofu braten.", "Karotten und Kokosmilch zugeben und köcheln."],
            "250 g Tofu",
        ),
        (
            "Eier in Tomatensauce",
            ["4 Eier", "800 g Tomaten", "1 Zwiebel"],
            ["Die Zwiebel dünsten.", "Die Tomaten einkochen.", "Eier in die Tomaten schlagen."],
            "800 g Tomaten",
        ),
        (
            "Shakshuka mit Tomaten",
            ["4 Eier", "800 g Tomaten", "1 Zwiebel"],
            ["Die Zwiebel dünsten.", "Die Tomaten einkochen.", "Eier in die Tomaten schlagen."],
            "800 g Tomaten",
        ),
    ],
)
def test_a_companion_that_carries_the_dish_stays_defining(
    title: str, lines: list[str], steps: list[str], main: str
) -> None:
    assert _roles(title, lines, steps)[main] == "defining"
