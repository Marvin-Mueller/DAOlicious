"""Golden tests for the ingredient icon stamp (docs/features/ingredient-icons.md)."""

from __future__ import annotations

import json
import re
from pathlib import Path

import pytest

from daolicious_ingest import departments, ingredient_icons
from daolicious_ingest.ingredient_icons import icon_of

_REPO = Path(__file__).resolve().parents[2]
_SPRITE = _REPO / "src" / "DAOlicious.Web" / "wwwroot" / "img" / "ingredients.svg"


@pytest.mark.parametrize(
    ("name", "raw", "icon"),
    [
        # The head of a compound decides; the longer stem wins.
        ("Cherrytomaten", None, "tomato"),
        ("Knoblauchzehen", None, "garlic"),
        ("Schlagsahne", None, "cream"),
        ("Sauerrahm", None, "tub"),
        ("Crème fraîche", None, "tub"),
        ("Saure Sahne", None, "tub"),
        ("Kokosmilch", None, "can"),
        ("Kichererbsen", None, "chickpea"),
        ("Zuckerschoten", None, "pea"),
        ("Süsskartoffel", None, "potato"),
        ("Paprika (Gemüse)", None, "bell-pepper"),
        ("Eier", None, "egg"),
        ("Störsteak", None, "fish"),
        ("Lachssteak", None, "salmon"),
        ("Hairückenfilet", None, "fish"),
        ("Störrückenfilet", None, "fish"),
        ("Bodenseefelchen", None, "fish"),
        ("Goldbutter", None, "butter"),
        ("Waffelchen", None, None),
        ("Rindersteak", None, "meat"),
        ("Schalotte", None, "onion"),
        ("Ei", None, "egg"),
        ("Pilze (allgemein)", None, "mushroom"),
        # "-frei" adjectives say what is missing.
        ("laktosefreie Sahne", None, "cream"),
        ("glutenfreie Nudeln", None, "pasta"),
        # A generic canonical name leaves the decision to the line's own words.
        ("gemüse allgemein", "1 Zwiebel, gehackt", "onion"),
        (None, "Salz und Pfeffer", "salt"),
        ("Nüsse (allgemein)", "30 g Pinienkerne", "nut"),
        ("Nüsse (allgemein)", "30 g Macadamia", None),
        ("Nüsse (allgemein)", None, "nut"),
        # The raw fallback reads only the line's head, never a preparation note.
        ("Gelatine", "6 Blatt Gelatine, in kaltem Wasser eingeweicht", "gelatine"),
        ("Gemüsebrühe", "1 Würfel Gemüsebrühe (für 500 ml Wasser)", "broth"),
        (None, "1 Würfel Gemüsebrühe (für 500 ml Wasser)", "broth"),
        ("Hefe", "1 Würfel Hefe, in lauwarmer Milch aufgelöst", "yeast"),
        (None, "1 Würfel Hefe, in lauwarmer Milch aufgelöst", "yeast"),
        ("Zimt", "1 TL Zimt und Zucker", "cinnamon"),
        (None, "1 TL Zimt und Zucker", "cinnamon"),
        (None, "200 g Mehl für die Form", "flour"),
        # Known traps: a shorter stem must not catch them.
        ("Tomatenmark", "2 EL Tomatenmark", None),
        ("Tomaten-Doppelkonzentrat", "2 EL Tomaten-Doppelkonzentrat", None),
        ("Rinderragout", "500 g Rinderragout", "meat"),
        ("Quitten-Gelee", "2 EL Quitten-Gelee", "jam"),
        ("Holunder-Gelee", "2 EL Holunder-Gelee", "jam"),
        ("Hähnchenragout", "500 g Hähnchenragout", "chicken"),
        ("Pouletragout", "500 g Pouletragout", "chicken"),
        ("Schweinemedaillons", "4 Schweinemedaillons", "meat"),
        ("Erdnussbutter", None, "jar"),
        ("Granatapfel", None, "pomegranate"),
        ("Muskatnuss", None, None),
        ("Wildschwein", None, "meat"),
        ("Paprikapulver", "1 TL Paprika", None),
        ("Paprika", "1 TL Paprika", None),
        ("Paprika", "1 Prise Paprika", None),
        ("Paprika", "2 rote Paprika, gewürfelt", "bell-pepper"),
        ("Cayennepfeffer", None, "chili"),
        ("Kräuterbutter", None, None),
        ("Nussbutter", None, "jar"),
        (None, "1 TL Paprika edelsüss", None),
        ("Brei", None, None),
        ("Schnittlauch", None, "chives"),
        ("Bärlauch", None, "herb"),
        # Stage 2 (icons 41 to 93): compounds and traps of the new stems.
        ("Frühlingszwiebeln", None, "leek"),
        ("Lauch", None, "leek"),
        ("Rosenkohl", None, "cabbage"),
        ("Blumenkohl", None, "cauliflower"),
        ("Kohlrabi", None, "kohlrabi"),
        ("Kidneybohnen", None, "can"),
        ("grüne Bohnen", None, "bean"),
        ("Mais", None, "corn"),
        ("Maisstärke", None, "flour"),
        ("Orangensaft", None, "juice"),
        ("Zitronensaft", None, "lemon"),
        ("Agavendicksaft", None, "syrup"),
        ("Olivenöl", None, "oil"),
        ("Oliven", None, "olive"),
        ("Kokosnuss", None, "coconut"),
        ("Kokosmilch", None, "can"),
        ("Kirschwasser", None, "spirits"),
        ("Kirschen", None, "cherry"),
        ("Erdbeeren", None, "berry"),
        ("Haferflocken", None, "grain"),
        ("Haferdrink", None, "milk"),
        ("Mandeldrink", None, "milk"),
        ("Mandeln", None, "nut"),
        ("Vanillezucker", None, "sachet"),
        ("Vanilleschote", None, "vanilla"),
        ("Kakaopulver", None, "cocoa"),
        ("Kakaobutter", None, None),
        ("Blätterteig", None, "dough"),
        ("Teigwaren", None, "pasta"),
        ("Kürbiskerne", None, "seeds"),
        ("Hokkaido-Kürbis", None, "pumpkin"),
        ("Butternut", None, "pumpkin"),
        ("Weissweinessig", None, "vinegar"),
        ("Essiggurken", None, "cucumber"),
        ("Sojasauce", None, "sauce-bottle"),
        ("Fischsauce", None, "sauce-bottle"),
        ("Thunfisch", None, "fish"),
        ("Thonsteak", None, "fish"),
        ("Dosenthon", None, "fish"),
        ("Tunasteak", None, "fish"),
        ("Thonsalat", None, None),
        ("Putenbrust", None, "chicken"),
        ("Rohschinken", None, "meat"),
        ("Speckwürfel", None, "bacon"),
        ("Bratwurst", None, "sausage"),
        ("geflügelwiener", None, "sausage"),
        ("poulet cervelas", None, "sausage"),
        ("Frankfurter Kräuter", None, "herb"),
        ("Riesengarnelen", None, "shrimp"),
        ("Miesmuscheln", None, "mussel"),
        ("Räuchertofu", None, "tofu"),
        ("Trockenhefe", None, "yeast"),
        ("Zartbitterschokolade", None, "chocolate"),
        ("Gemüsebouillon", None, "broth"),
        ("Pfefferminztee", None, "tea"),
        ("Dijon-Senf", None, "mustard"),
        ("Büffelmozzarella", None, "mozzarella"),
        ("Rote Bete", None, "beetroot"),
        ("Randen", None, "beetroot"),
        ("Aprikosenkonfitüre", None, "jam"),
        ("Ahornsirup", None, "syrup"),
        ("Weintrauben", None, "grape"),
        ("Ingwer", None, "ginger"),
        ("Staudensellerie", None, "celery"),
        ("Selleriesalz", None, "salt"),
        ("Hafer-Drink", None, "milk"),
        ("Wacholderbeeren", None, None),
        ("Meerrettich", None, None),
        ("Pflanzenkohle (E 153)", None, None),
        # Stage 3 (icons 94 to 124): new icons, split families and their traps.
        ("Lachsfilet", None, "salmon"),
        ("Räucherlachs", None, "salmon"),
        ("Seelachs", None, "fish"),
        ("Sardellenfilets", None, "fish"),
        ("Rinderhack", None, "mince"),
        ("Hackfleisch gemischt", None, "mince"),
        ("Schweinefilet", None, "meat"),
        ("Putenbrustfilet", None, "chicken"),
        ("Filet", None, None),
        ("Fleischkäse", None, "meat"),
        ("Tintenfischringe", None, "squid"),
        ("Krabben", None, "shrimp"),
        ("Austern", None, "mussel"),
        ("Maroni", None, "chestnut"),
        ("Datteln", None, "date"),
        ("Datteltomaten", None, "tomato"),
        ("Tortillas", None, "flatbread"),
        ("Laugenbrezel", None, "pretzel"),
        ("Gnocchi", None, "gnocchi"),
        ("Schupfnudeln", None, "gnocchi"),
        ("Semmelknödel", None, "dumpling"),
        ("Tortellini", None, "ravioli"),
        ("Spätzle", None, "pasta"),
        ("Mie-Nudeln", None, "noodles"),
        ("Reisnudeln", None, "noodles"),
        ("Lasagneblätter", None, "pasta"),
        ("Camembert", None, "soft-cheese"),
        ("Weichkäse", None, "soft-cheese"),
        ("Rum", None, "spirits"),
        ("Eierlikör", None, "spirits"),
        ("Prosecco", None, "sparkling"),
        ("Nori-Algen", None, "seaweed"),
        ("Sojasprossen", None, "sprout"),
        ("Kohlsprossen", None, "cabbage"),
        ("Sternanis", None, "star-anise"),
        ("Lorbeerblätter", None, "bay-leaf"),
        ("Backpulver", None, "sachet"),
        ("Agar-Agar", None, "gelatine"),
        ("Vanilleeis", None, "ice-cream"),
        ("Erdbeereis", None, "ice-cream"),  # not the "reis" at its end
        ("Himbeerreis", None, "rice"),
        ("Zitronen-Eis", None, "ice-cream"),
        ("Kaffeeeis", None, "ice-cream"),
        ("Spaghetti-Eis", None, "ice-cream"),
        ("Demi-glace", None, None),
        ("Eiswürfel", None, "ice"),
        ("Milchreis", None, "rice"),
        ("Pesto", None, "jar"),
        ("Tahini", None, "jar"),
        ("Mayonnaise", None, "jar"),
        ("Ketchup", None, "sauce-bottle"),
        ("Erdnüsse", None, "peanut"),
        ("Erdnussöl", None, "oil"),
        ("Basilikum", None, "basil"),
        ("Thai-Basilikum", None, "basil"),
        ("Rosmarin", None, "rosemary"),
        ("Dill", None, "dill"),
        ("Petersilie", None, "herb"),
        ("Löffelbiskuits", None, "biscuit"),
        ("Biskuitteig", None, "dough"),
        ("Kopfsalat", None, "leaf"),
        ("Kartoffelsalat", None, None),
        ("Walnusskerne", None, "nut"),
        ("Mandelblättchen", None, "nut"),
        ("Gelbe Rüben", None, "carrot"),
        ("Rote Rübe", None, "beetroot"),
        ("Steckrüben", None, "radish"),
        ("Rhabarber", None, "celery"),
        ("Pelati", None, "tomato"),
        ("Suppengrün", None, "carrot"),
        ("Tempeh", None, "tofu"),
        ("Kamillentee", None, "tea"),
        ("Grapefruit", None, "orange"),
        ("Quitten", None, "pear"),
        (None, None, None),
    ],
)
def test_icon_of(name: str | None, raw: str | None, icon: str | None) -> None:
    assert icon_of(name, raw) == icon


def test_annotate_stamps_lines_and_substitutes() -> None:
    recipe = {
        "ingredients": [
            {"raw": "200 ml Sahne", "canonical_name": "Sahne"},
            {"raw": "2 EL Tomatenmark", "canonical_name": "Tomatenmark", "icon": "tomato"},
        ],
        "flags": [
            {
                "suggested_substitution": {"to_display": "Kokosmilch"},
                "alternatives": [
                    {"to_display": "Laktosefreier Rahm"},
                    {"to_display": "Hafercuisine"},
                ],
            }
        ],
    }
    departments.annotate(recipe)
    departments.annotate(recipe)  # idempotent

    assert recipe["ingredients"][0]["icon"] == "cream"
    assert "icon" not in recipe["ingredients"][1]  # a stale stamp goes
    flag = recipe["flags"][0]
    assert flag["suggested_substitution"]["icon"] == "can"
    assert flag["alternatives"][0]["icon"] == "cream"
    assert "icon" not in flag["alternatives"][1]


def test_annotate_drops_a_stale_substitute_icon() -> None:
    recipe = {
        "ingredients": [],
        "flags": [{"suggested_substitution": {"to_display": "", "icon": "can"}}],
    }
    departments.annotate(recipe)
    assert "icon" not in recipe["flags"][0]["suggested_substitution"]


def test_vocabulary_has_no_duplicate_stem_and_folded_spelling() -> None:
    data = json.loads(
        Path(ingredient_icons.__file__).with_name("ingredient_icons.json").read_text("utf-8")
    )
    stems = [s for words in data["icons"].values() for s in words] + data["none"]
    assert len(stems) == len(set(stems))
    assert all(re.fullmatch(r"=?[a-z]+( [a-z]+)*", s) for s in stems), "lower case, umlauts folded"


def test_sprite_and_vocabulary_in_step() -> None:
    symbols = set(re.findall(r'<symbol id="([a-z-]+)"', _SPRITE.read_text("utf-8")))
    assert symbols == ingredient_icons.icon_ids()


def _fixture_lines() -> list[tuple[str | None, str]]:
    """(canonical name, raw) of every line in the demo recipes and the golden recipe fixtures."""
    files = sorted((_REPO / "ingest" / "sample_recipes").glob("*.json"))
    fixtures = _REPO / "ingest" / "tests" / "fixtures"
    files += [fixtures / "golden_roles.json", fixtures / "golden_splits.json"]
    golden = _REPO / "tests" / "DAOlicious.Ingest.Cli.Tests" / "Golden"
    files.append(golden / "verdicts-golden.json")
    lines: list[tuple[str | None, str]] = []

    def walk(node: object) -> None:
        if isinstance(node, dict):
            if isinstance(node.get("raw"), str):
                lines.append((node.get("canonical_name"), node["raw"]))
            for value in node.values():
                walk(value)
        elif isinstance(node, list):
            for value in node:
                walk(value)

    for path in files:
        walk(json.loads(path.read_text(encoding="utf-8")))
    return lines


def test_most_demo_and_fixture_lines_get_an_icon() -> None:
    # Spices, pastes and generic "Gemüse" stay plain by design; everything a person picks up
    # should be found by its drawing, so a vocabulary change that drops common lines fails here.
    lines = _fixture_lines()
    plain = [raw for name, raw in lines if icon_of(name, raw) is None]
    assert len(lines) > 200
    assert len(plain) / len(lines) <= 0.05, plain
