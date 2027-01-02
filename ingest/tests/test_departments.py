"""test_departments.py -- store department per ingredient line (ADR 0024)."""

from __future__ import annotations

import json
import re
import sqlite3
from pathlib import Path

import pytest

from daolicious_ingest import departments, ingredient_icons
from daolicious_ingest.departments import OTHER, annotate, department_of
from daolicious_ingest.write_db import create_schema, upsert_recipe


@pytest.mark.parametrize(
    ("name", "expected"),
    [
        ("kartoffel", "produce"),
        # An additive never moves the food it is in or left out of.
        ("Wurst ohne Geschmacksverstärker", "meat-fish"),
        ("Speck ohne Glutamat", "meat-fish"),
        ("Joghurt ohne Süssstoff", "dairy"),
        ("Rahm mit Vanillepaste", "dairy"),
        ("Vanillepaste", "spices"),
        ("Glutamat", "pantry"),
        ("Kartoffeln", "produce"),
        ("Schlagsahne", "dairy"),
        ("laktosefreie Sahne", "dairy"),
        ("Kokosmilch", "pantry"),  # longer stem beats "milch"
        ("Hafersahne", "chilled"),
        ("Eier", "dairy"),
        ("Lachsfilet", "meat-fish"),
        ("frischer Thon", "meat-fish"),
        ("Thonsalat", "meat-fish"),
        ("Mahi-Mahi", "meat-fish"),
        ("Rinderragout", "meat-fish"),
        ("Schweinemedaillons", "meat-fish"),
        ("Pouletragout", "meat-fish"),
        ("Rindermedaillons", "meat-fish"),
        ("Rinder-Medaillons", "meat-fish"),
        ("Tofu-Medaillons", "chilled"),
        ("Wildgans-Eier", "dairy"),
        ("Wildganseier", "dairy"),
        ("Wildtauben Eier", "dairy"),
        ("Wildgans", "meat-fish"),
        ("Putenragout", "meat-fish"),
        ("Hähnchenragout", "meat-fish"),
        ("Entenragout", "meat-fish"),
        ("Quitten-Gelee", "pantry"),
        ("Holunder-Gelee", "pantry"),
        ("Holunderbeer Gelee", "pantry"),
        ("Tomaten-Doppelkonzentrat", "pantry"),
        ("Tomaten Doppelkonzentrat", "pantry"),
        ("Hähnchenbrustfilet", "meat-fish"),
        ("Paprikaschote", "produce"),
        ("Paprika edelsüß", "spices"),
        ("Tomatenmark", "pantry"),
        ("Gemüsebouillon", "pantry"),
        ("Crème fraîche", "dairy"),
        ("Rote Bete", "produce"),
        ("Muskatnuss", "spices"),
        ("TK-Erbsen", "frozen"),  # frozen marker wins
        ("Erbsen, tiefgekühlt", "frozen"),
        ("Erdbeereis", "frozen"),  # not the "reis" at its end
        ("Himbeerreis", "pantry"),
        ("Zitronen-Eis", "frozen"),
        ("Pfirsicheis", "frozen"),
        ("Kaffeeeis", "frozen"),
        ("Spaghetti-Eis", "frozen"),
        ("Zitroneneistee", "drinks"),  # iced tea, no ice cream
        ("Fruchteistee", "drinks"),
        ("Fruchteis-Tee", "drinks"),
        ("Zitroneneis Tee", "drinks"),
        ("Himbeer-Eis Tee", "drinks"),
        ("Fruchteis-Likör", "drinks"),
        ("Fruchteis-Waffeln", OTHER),
        ("Fruchteis-Pulver", OTHER),
        ("Erdbeereis-Kugeln", "frozen"),
        ("Speiseeiskugeln", "frozen"),
        ("Mangoeistee", "drinks"),
        ("Himbeeren für Vanilleeis", "produce"),
        ("Himbeeren für Erdbeereis", "produce"),
        ("Waffeln für Vanilleeis", OTHER),
        ("Himbeeren für Eis, gefroren", "frozen"),
        ("Weißwein", "drinks"),
        ("Baguette", "bakery"),
        ("Fettuccine", "pantry"),
        ("Pappardelle", "pantry"),
        ("Linguine", "pantry"),
        ("Kritharaki", "pantry"),
        ("Knöpfli", "chilled"),
        ("Glutenfreie Ravioli ohne Weizenstärke", "chilled"),
        ("Hafer-Kochcreme", "chilled"),  # the knowledge base's oat cream substitute
        ("Hafermilch", "chilled"),  # like "Haferdrink", not next to the milk
        ("Glutenfreier Reis", "pantry"),  # "-freier" must not reach the stem "eier"
        ("Laktosefreier Tofu", "chilled"),
        ("Laktosefreie Sahne", "dairy"),
        ("Pfefferkörner", "spices"),
        ("Knoblauchzehen", "produce"),
        ("Zitronenschale", "produce"),
    ],
)
def test_department_of_known_ingredients(name: str, expected: str) -> None:
    assert department_of(name) == expected


@pytest.mark.parametrize("name", ["", None, "Wasser", "Brei", "123"])
def test_unknown_or_empty_lands_in_other(name: str | None) -> None:
    assert department_of(name) == OTHER


@pytest.mark.parametrize(
    "name",
    [
        "wiener",
        "geflügel-wiener",
        "wiener vom rind",
        "Wienerle",
        "frankfurterli",
        "servelas",
        "poulet-cervelas",
        "Wiener 200 g",
        "Wiener am Stück",
        "Wiener extra dick",
        "Wiener für Hot Dogs",
    ],
)
def test_sausages_named_after_a_city_are_meat(name: str) -> None:
    assert department_of(name) == "meat-fish"


@pytest.mark.parametrize(
    ("name", "expected"),
    [
        ("wiener boden", OTHER),
        ("wiener brötchen", "bakery"),
        ("frankfurter kranz", OTHER),
        ("cervelasalat", "produce"),
        ("Tortenboden, Wiener", OTHER),
        ("Tortenboden (Wiener)", OTHER),
        ("Wiener Bio-Griessler", department_of("Griessler")),
        ("Frankfurter Bio Kräuter", department_of("Kräuter")),
        ("Wiener extra griffiges Mehl", department_of("Mehl")),
        ("Senf für Wiener", department_of("Senf")),
        ("Senf für 4 heiße Wiener und Frankfurter", department_of("Senf")),
        ("Semmeln für Wiener", department_of("Semmeln")),
        ("Semmeln für Servelas", department_of("Semmeln")),
        ("Brötchen (Wiener)", "bakery"),
        ("Frankfurter 7 Kräuter", department_of("Kräuter")),
        ("Kräuter, Frankfurter", department_of("Kräuter")),
        ("Grüne Soße (Frankfurter)", department_of("Grüne Soße")),
    ],
)
def test_a_city_word_before_another_food_is_no_sausage(name: str, expected: str) -> None:
    assert department_of(name) == expected


def test_short_stems_match_whole_words_only() -> None:
    # "ei" must not catch every word ending in -ei.
    assert department_of("Ei") == "dairy"
    assert department_of("Polenta-Brei") == "pantry"


def test_marked_stems_match_whole_words_and_plurals_only() -> None:
    assert department_of("Haie") == "meat-fish"
    assert department_of("Renken") == "meat-fish"
    assert department_of("Pad Thai") == "other"
    assert department_of("gebrochene Mandeln") == "pantry"
    assert department_of("Schalotten") == "produce"
    assert department_of("Goldbutter") == "dairy"
    assert department_of("Blaufelchen") == "meat-fish"
    assert department_of("Waffelchen") == "other"
    assert department_of("Rapfenfilet") == "meat-fish"
    assert department_of("Berliner Krapfen") == "other"
    assert department_of("Barben") == "meat-fish"
    assert department_of("Kingfish-Steaks") == "meat-fish"
    assert department_of("Kingfishfilet") == "meat-fish"
    assert department_of("Kingfisher") == "drinks"
    assert department_of("Rhabarber") == "produce"


def test_a_finished_bake_counts_only_without_another_food() -> None:
    assert department_of("Glutenfreier Kuchen ohne Weizenstärke") == "bakery"
    assert department_of("Glutenfrei Paniertes") == "meat-fish"
    assert department_of("Glutenfreies Schneckengebäck") == "bakery"
    assert department_of("Glutenfreie Gebäckstangen ohne Weizenstärke") == "bakery"
    assert department_of("Glutenfreie Muffins") == "bakery"
    assert department_of("Glutenfreie Gebäckhörnchen") == "bakery"
    assert department_of("Butter für Muffins") == "dairy"
    assert department_of("Butter für Kuchen") == "dairy"
    assert department_of("Öl für die Nuggets") == "pantry"
    assert department_of("Reiskuchen") == "other"


def test_the_purpose_of_a_line_does_not_pick_the_shelf() -> None:
    assert department_of("Butter für Plätzchen") == "dairy"
    assert department_of("Butter für Guetzli") == "dairy"
    assert department_of("Erbsen für Suppe tiefgekühlt") == "frozen"
    assert department_of("Papier für Kekse") == "pantry"


def test_every_spelling_of_a_patty_and_a_spice_lands_on_one_shelf() -> None:
    patties = ("Kartoffelplätzchen", "Süßkartoffel-Plätzchen", "Reibe-Plätzchen", "Fisch Plätzchen")
    for name in patties:
        assert department_of(name) == "chilled", name
    for name in ("Leckerli-Gewürz", "Leckerligewürz", "Plätzchen-Gewürz"):
        assert department_of(name) == "spices", name
    assert department_of("Mandelplätzchen") == "pantry"
    for name in (
        "Kartoffelpuffer",
        "Kartoffel-Puffer",
        "Süßkartoffelpuffer",
        "Zucchinipuffer",
        "Zucchini-Puffer",
        "Gemüsepuffer",
        "Linsenpuffer",
        "Puffer",
    ):
        assert department_of(name) == "chilled", name


def test_marshmallows_are_no_bacon_and_syrup_is_no_bake() -> None:
    for name in (
        "Marshmallows",
        "Mäusespeck",
        "Mäuse-Speck",
        "Smarties",
        "Pancakesirup",
        "Pancake-Sirup",
    ):
        assert department_of(name) == "pantry", name
    for name in ("Brioche", "Scones", "Pancakes"):
        assert department_of(name) == "bakery", name


def test_a_frozen_bake_is_found_by_the_written_line() -> None:
    recipe = {
        "ingredients": [
            {"canonical_name": "strudel", "raw": "1 Strudel, tiefgekühlt"},
            {"canonical_name": "strudel", "raw": "1 Strudel mit Sahne"},
        ]
    }
    annotate(recipe)
    assert [line["department"] for line in recipe["ingredients"]] == ["frozen", "bakery"]


def test_a_cut_makes_a_fish_of_the_breadcrumb_word() -> None:
    assert department_of("Brosmen") == "pantry"
    for name in ("Brosmen Filet", "Brosmen-Filets", "Brosmen Rückenfilet", "Brosmen Steaks"):
        assert department_of(name) == "meat-fish"
        assert ingredient_icons.icon_of(name) == "fish"


def test_names_that_borrow_a_food_word_stand_with_the_real_food() -> None:
    for name in ("Erdnuss-Butter", "Erdnuss Butter", "Bier-Hefe", "Chicken broth", "Beef broth"):
        assert department_of(name) == "pantry", name
    assert ingredient_icons.icon_of("Erdnuss-Butter") == ingredient_icons.icon_of("Erdnussbutter")
    assert ingredient_icons.icon_of("Bier-Hefe") == "yeast"
    assert ingredient_icons.icon_of("Chicken broth") == "broth"
    for name in ("Karotten-Gravlax", "Karottenlachs", "Möhrenlachs", "Rüeblilachs"):
        assert department_of(name) == "produce", name
        assert ingredient_icons.icon_of(name) == "carrot", name
    assert department_of("Randen-Gravlax") == "meat-fish"
    assert department_of("Erdnuss, Butter") == "dairy"
    assert ingredient_icons.icon_of("Ochsenherz-Kohl") == "cabbage"
    for name in ("Tomätchen", "Kirschtomätchen", "Kirsch-Tomätchen", "Ochsenherztomätchen"):
        assert department_of(name) == "produce", name
        assert ingredient_icons.icon_of(name) == "tomato", name


def test_savoury_patties_stand_together_however_they_are_written() -> None:
    foods = ("Fisch", "Thunfisch", "Rotkohl", "Blumenkohl", "Räucherlachs", "Rindfleisch", "Linsen")
    for food in foods:
        for name in (f"{food}-Plätzchen", f"{food} Plätzchen", f"{food}plätzchen"):
            assert department_of(name) == "chilled", name
            assert ingredient_icons.icon_of(name) is None, name
    for name in ("Schokolinsen-Plätzchen", "Schoko-Linsen-Plätzchen", "Vanille-Plätzchen"):
        assert department_of(name) == "pantry", name


def test_the_glaze_for_eel_is_a_sauce() -> None:
    names = ("Unagi-Sauce", "Unagi Sauce", "Unagisauce", "Unagisoße", "Unagi Tare", "Aal-Sauce")
    for name in (*names, "Aalsauce"):
        assert department_of(name) == "pantry"
        assert ingredient_icons.icon_of(name) == "sauce-bottle"
    assert department_of("Unagi") == "meat-fish"


def test_foreign_fish_names_are_fish() -> None:
    for name in ("Smoked salmon", "Saumon fumé", "Haddock", "Cod fillets", "Sea bass", "Eels"):
        assert department_of(name) == "meat-fish", name
    assert ingredient_icons.icon_of("Salmon fillets") == "salmon"
    assert ingredient_icons.icon_of("Haddock") == "fish"
    for name in ("Fish sauce", "Fish stock", "Fish broth", "Fumet de poisson"):
        assert department_of(name) == "pantry", name
    assert ingredient_icons.icon_of("Fish stock") == "broth"
    assert department_of("Brochettes") == "other"
    assert department_of("Eel sauce") == department_of("Unagi sauce") == "pantry"
    assert ingredient_icons.icon_of("Eel sauce") == "sauce-bottle"
    for name in ("Fish seasoning", "Salmon rub", "Trout spices", "Épices pour poisson"):
        assert department_of(name) == "spices", name
        assert ingredient_icons.icon_of(name) is None, name
    for name in ("Salmon spice crusted with dill", "Salmon rub-roasted"):
        assert department_of(name) == "meat-fish", name
    assert department_of("Milkshake") == "other"


def test_sole_is_a_fish_only_as_a_fillet() -> None:
    for name in ("Fillet of sole", "Fillets of sole", "Sole fillet", "4 sole fillets"):
        assert department_of(name) == "meat-fish"
        assert ingredient_icons.icon_of(name) == "fish"


def test_only_roe_is_caviar_from_the_fish_counter() -> None:
    for name in ("Blinis au caviar", "Caviar", "Black caviar", "Salmon caviar", "Caviar pasta"):
        assert department_of(name) == "meat-fish", name
        assert ingredient_icons.icon_of(name) == "fish", name
    for name in ("Balsamic caviar", "Caviar de légumes", "Seaweed caviar", "Lime caviar"):
        assert department_of(name) != "meat-fish", name
        assert ingredient_icons.icon_of(name) != "fish", name
    assert ingredient_icons.icon_of("Balsamico-Caviar") == "vinegar"
    assert department_of("Eggplant caviar") == department_of("Caviar d'aubergine") == "pantry"
    assert ingredient_icons.icon_of("Eggplant caviar") == "eggplant"


def test_what_goes_with_cured_fish_is_not_the_fish() -> None:
    for name in (
        "Gravlax",
        "Gravad Lax",
        "Graved Lachs",
        "Gravlax gewürzt",
        "Graved Lachs - Senfsauce",
        "Gravlax Dillsauce",
        "Graved Lachs Honig-Senf-Sauce",
        "Beizlachs Senfdressing",
    ):
        assert department_of(name) == "meat-fish", name
        assert ingredient_icons.icon_of(name) == "salmon", name
    for name in (
        "Gravlaxsauce",
        "Gravlax-Sauce",
        "Gravlax-Senf-Dill-Sauce",
        "Graved Lachssauce",
        "Gravlax Dressing",
    ):
        assert department_of(name) == "pantry", name
        assert ingredient_icons.icon_of(name) == "sauce-bottle", name
    for name in (
        "Gravlax-Gewürz",
        "Graved Lachsgewürz",
        "Gravlax-Beize",
        "Gewürz für Gravlax",
        "Gravlax Dill-Gewürz",
        "Gravlax Senf-Dill-Beize",
    ):
        assert department_of(name) == "spices", name
        assert ingredient_icons.icon_of(name) != "salmon", name
    for name in (
        "Lachs mit Gravlaxsauce",
        "Lachs mit Gravlax-Gewürz",
        "Graved Lachs + Senfsauce",
        "Lachsfilet in Gravlaxsauce",
        "Lachs mit hausgemachter Gravlaxsauce",
        "Lachs mit Gravlax Senfsauce",
        "Lachs mit Gravlax Senfsauce und Dill",
        "Lachs mit Gravlaxsauce und Dill",
        "Lachs mit Gravlaxsauce oder Senfsauce",
    ):
        assert department_of(name) == "meat-fish", name
        assert ingredient_icons.icon_of(name) == "salmon", name
    for name in (
        "Nudeln mit Graved-Lachs-Sauce",
        "Nudeln mit Graved Lachs Honig-Senf-Sauce",
        "Nudeln in Gravlax Dillsauce",
        "Nudeln ohne Gravlax Dillsauce",
        "Nudeln ohne Gravlaxsauce",
        "Nudeln mit Graved Lachs Honig-Senf-Sauce und Dill",
        "Nudeln mit Tofu-Gravlax Senfsauce",
    ):
        assert department_of(name) == "pantry", name
        assert ingredient_icons.icon_of(name) == "pasta", name
    assert department_of("Baguette mit Graved Lachs Dill Sauce und Gurken") == "bakery"
    assert ingredient_icons.icon_of("Baguette mit Graved Lachs Dill Sauce und Gurken") == "bread"
    assert department_of("Dill für Gravlax") == "produce"
    assert ingredient_icons.icon_of("Dill für Gravlax") == "dill"
    assert department_of("Senfsauce für Gravlax") == department_of("Senfsauce")
    assert ingredient_icons.icon_of("Senfsauce für Gravlax") is None


def test_a_frozen_food_with_a_sauce_for_cured_fish_stays_frozen() -> None:
    for name, icon in (
        ("400 g Lachs in Gravlaxsauce tiefgekühlt", "salmon"),
        ("Lachs in Gravlaxsauce TK", "salmon"),
        ("Lachs in Gravlaxsauce und Dill, tiefgekühlt", "salmon"),
        ("Nudeln mit Gravlaxsauce TK", "pasta"),
        ("Garnelen mit Gravlax-Senfsauce tiefgefroren", "shrimp"),
    ):
        assert department_of(name) == "frozen", name
        assert ingredient_icons.icon_of(name) == icon, name


def test_plants_cured_like_salmon_stand_with_the_plant() -> None:
    for name, department, icon in (
        ("Tofu-Gravlax", "chilled", "tofu"),
        ("Tofu-Graved-Lachs in Scheiben", "chilled", "tofu"),
        ("Möhrengravlax", "produce", "carrot"),
        ("Karotten-Gravlax", "produce", "carrot"),
        ("Rüebli-Gravlax", "produce", "carrot"),
        ("Rüebligravlax", "produce", "carrot"),
        ("Rübli-Gravlax", "produce", "carrot"),
        ("Tofu-Gravlax Senfsauce", "chilled", "tofu"),
        ("Tofu-Gravlax Honig-Senf-Sauce", "chilled", "tofu"),
        ("Tofu-Gravlax Dill", "chilled", "tofu"),
        ("Tofu-Gravlax gewürzt", "chilled", "tofu"),
        ("Karotten-Gravlax-Sauce", "pantry", "sauce-bottle"),
        ("Tofu-Gravlax Sauce", "pantry", "sauce-bottle"),
        ("Tofu-Gravlax-Senf-Sauce", "pantry", "sauce-bottle"),
    ):
        assert department_of(name) == department, name
        assert ingredient_icons.icon_of(name) == icon, name


def test_order_lists_every_department_once_with_other_last() -> None:
    order = departments.departments()
    assert order[-1] == OTHER
    assert len(order) == len(set(order))
    assert "frozen" in order


def test_annotate_lines_and_substitutes_idempotent() -> None:
    recipe = {
        "ingredients": [
            {"raw": "200 ml Sahne", "canonical_name": "sahne"},
            {"raw": "1 Prise Zauberpulver", "canonical_name": ""},
            {"raw": "2 Zwiebeln", "canonical_name": "unbekannt"},
        ],
        "flags": [
            {
                "display_name": "Sahne",
                "suggested_substitution": {"to_display": "Laktosefreie Sahne"},
                "alternatives": [{"to_display": "Hafersahne"}, {"to_display": ""}],
            },
            {"display_name": "Tomate", "suggested_substitution": None},
        ],
    }
    annotate(recipe)
    once = json.dumps(recipe, sort_keys=True)
    annotate(recipe)
    assert json.dumps(recipe, sort_keys=True) == once

    lines = recipe["ingredients"]
    assert [line["department"] for line in lines] == ["dairy", OTHER, "produce"]  # raw as fallback
    flag = recipe["flags"][0]
    assert flag["suggested_substitution"]["department"] == "dairy"
    assert flag["alternatives"][0]["department"] == "chilled"
    assert "department" not in flag["alternatives"][1]


def test_substitute_named_with_its_food_stands_with_its_kind() -> None:
    cake = {"to_display": "Glutenfreier Kuchen mit Äpfeln", "shelved_as": "Glutenfreier Kuchen"}
    celery = {"to_display": "Glutenfrei panierter Sellerie", "shelved_as": "Sellerie"}
    annotate({"ingredients": [], "flags": [{"alternatives": [cake, celery]}]})
    assert (cake["department"], cake.get("icon")) == ("bakery", None)
    assert (celery["department"], celery.get("icon")) == ("produce", "celery")


@pytest.mark.parametrize(
    "food",
    ["Cordon bleu", "Fischstäbchen", "Tintenfischringe", "Karpfenstücke", "Hähnchennuggets"],
)
def test_breaded_food_stands_with_meat_and_fish(food: str) -> None:
    swap = {"to_display": f"{food} mit glutenfreier Panade", "shelved_as": food}
    annotate({"ingredients": [], "flags": [{"alternatives": [swap]}]})
    assert swap["department"] == "meat-fish"


def test_upsert_stores_department(tmp_path) -> None:
    conn = sqlite3.connect(str(tmp_path / "r.db"))
    create_schema(conn)
    upsert_recipe(
        conn,
        {
            "id": "web-1",
            "title": "Gratin",
            "source_url": "https://example.org/gratin",
            "verdict": 0,
            "has_unfixable_core": False,
            "ingredients": [{"raw": "800 g Kartoffeln", "canonical_name": "kartoffel"}],
            "flags": [],
        },
        ingested_at="2026-12-07T00:00:00Z",
    )
    stored = json.loads(conn.execute("SELECT ingredients_json FROM recipes").fetchone()[0])
    assert stored[0]["department"] == "produce"
    conn.close()


def test_order_matches_the_runtime_list() -> None:
    # The C# runtime sorts by its own copy of the order (ShoppingDepartments.Order).
    source = (
        Path(__file__).resolve().parents[2]
        / "src"
        / "DAOlicious.Runtime"
        / "ShoppingDepartments.cs"
    ).read_text(encoding="utf-8")
    block = source[source.index("Order { get; } =") :]
    block = block[: block.index("];")]
    # An entry is either the key itself or the name of a constant that holds it.
    named = dict(re.findall(r'const string (\w+) = "([a-z-]+)"', source))
    entries = re.findall(r'"([a-z-]+)"|\b([A-Z]\w+)\b', block.split("[", 1)[1])
    keys = [key or named[name] for key, name in entries]
    assert tuple(keys) == departments.departments()


def _display_names(node: object) -> set[str]:
    if isinstance(node, dict):
        names = set()
        for key, value in node.items():
            if key in ("toDisplay", "to_display") and isinstance(value, str):
                names.add(value)
            else:
                names |= _display_names(value)
        return names
    if isinstance(node, list):
        return set().union(*(_display_names(item) for item in node)) if node else set()
    return set()


def test_every_substitute_in_the_knowledge_base_has_a_department() -> None:
    # A substitute in "Other" would move a swapped line away from its shelf; a new
    # substitute needs a stem in departments.json.
    data = Path(__file__).resolve().parents[2] / "src" / "DAOlicious.Knowledge" / "data"
    names: set[str] = set()
    for file in ("substitutions.json", "traits.json"):
        text = (data / file).read_text(encoding="utf-8")
        text = re.sub(r"^\s*//.*$", "", text, flags=re.MULTILINE)  # the files carry comments
        names |= _display_names(json.loads(text))
    assert names
    assert sorted(n for n in names if department_of(n) == OTHER) == []
