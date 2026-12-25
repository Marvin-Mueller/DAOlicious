"""A bracketed alternative "(oder B)" joins the name as "A oder B".

Since #499 the knowledge base rates both alternatives of an "A oder B" line, so neither one
hides a flag. "200 g Rahm (oder Milch)" said the same in brackets, but the bracket was dropped
as a note and only the cream was rated. The lines below are written for this test.
"""

from __future__ import annotations

import re
from pathlib import Path

import pytest

from daolicious_ingest.amount_and_unit import NUMBER_WORDS, UNIT_PATTERNS, strip_leading_noise
from daolicious_ingest.cooking_context import detect_context
from daolicious_ingest.heat_state import HEATED, detect_heat
from daolicious_ingest.kept_fish import COALFISH, FISH_ENDINGS, names_fish
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.structural_role import build_ingredient_signals


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("200 g Rahm (oder Milch)", "rahm oder milch"),
        ("1 EL Butter (oder Margarine)", "butter oder margarine"),
        ("100 g Schmand (oder saure Sahne)", "schmand oder saure sahne"),
        ("2 Tomaten (oder Gurken)", "tomate oder gurken"),
        ("Petersilie (oder Koriander), gehackt", "petersilie oder koriander"),
        ("1 dl Rahm ( Oder Milch )", "rahm oder milch"),
    ],
)
def test_bracketed_alternative_joins_the_name(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Reis (oder Kichererbsen aus der Dose)", "reis oder kichererbsen aus der dose"),
        ("reis (oder kichererbsen aus der dose)", "reis oder kichererbsen aus der dose"),
        ("reis (oder kichererbsen aus der büchse)", "reis oder kichererbsen aus der büchse"),
        ("Reis (oder 1 Dose Kichererbsen (400 g))", "reis oder kichererbse"),
        ("Reis (alternativ: 1 Dose Kichererbsen)", "reis oder kichererbse"),
        ("Reis (wahlweise Kichererbsen)", "reis oder kichererbse"),
        ("Reis (oder auch Lachs, geräuchert)", "reis oder räucherlachs"),
        ("Reis (oder ein kleines Stück Butter)", "reis oder butter"),
        ("Reis (oder dunkle Schokolade mit Nüssen)", "reis oder dunkle schokolade mit nüssen"),
        ("1 dl Weisswein (oder Bouillon oder Wasser)", "weisswein oder bouillon oder wasser"),
        ("Reis (oder Hirse bzw. Tomaten)", "reis oder hirse oder tomate"),
        ("Milch (wahlweise auch Hafermilch)", "milch oder hafermilch"),
        ("Reis (oder 1 ganz reife Tomate)", "reis oder ganz reife tomate"),
        # No shopping department and a hyphen, still foods.
        ("Reis (oder auch Miso)", "reis oder miso"),
        ("Reis (oder stattdessen Kimchi)", "reis oder kimchi"),
        ("Reis (oder auch Sardellen-Paste)", "reis oder sardellen-paste"),
        ("Rahm (wahlweise Soja-Rahm)", "rahm oder soja-rahm"),
        ("Reis (alternativ: Miso)", "reis oder miso"),
        ("Rahm (wahlweise Miso), Zwiebeln", "rahm und miso und zwiebel"),
        ("Mehl (oder Vollkorn-Dinkelmehl)", "mehl oder vollkorn-dinkelmehl"),
        ("Reis (oder selbst gemachte Mayonnaise)", "reis oder selbst gemachte mayonnaise"),
        ("Reis (oder 1 / 2 dl Sojasauce)", "reis oder sojasauce"),
        ("Reis (oder 200 g Mais / 2 Tomaten)", "reis oder mais oder tomate"),
        ("Reis (oder ein paar Tropfen Essig)", "reis oder essig"),
        ("Reis (oder ein paar Eier)", "reis oder ei"),
        ("Reis (oder ein halbes Päckchen Trockenhefe)", "reis oder trockenhefe"),
        ("Reis (oder eine halbe Dose Mais)", "reis oder mais"),
        ("Reis (oder ein guter Schuss Rotwein)", "reis oder rotwein"),
        ("Reis (oder ein bisschen Butter)", "reis oder butter"),
        ("Schokolade (oder weisse Schokolade)", "schokolade oder weisse schokolade"),
        ("Öl (oder Fett)", "öl oder fett"),
        ("Kohl (oder roter Kohl)", "kohl oder roter kohl"),
        ("Zwiebel (oder rote Zwiebel)", "zwiebel"),
        # What opens the offer is no part of the name, and the food needs no department.
        ("Reis (oder im Winter Sauerkraut)", "reis oder sauerkraut"),
        ("Reis (oder im Winter Sauerkraut), Zwiebeln", "reis und sauerkraut und zwiebel"),
        ("Reis (oder im Winter Sauerkraut) und Zwiebeln", "reis und zwiebeln oder sauerkraut"),
        ("Reis (oder für Mutige Kimchi)", "reis oder kimchi"),
        ("Reis (oder als Alternative Kimchi)", "reis oder kimchi"),
        ("Reis (oder als Ersatz: Miso)", "reis oder miso"),
        ("Reis (oder am besten Miso)", "reis oder miso"),
        ("Reis (oder am besten Parmesan)", "reis oder parmesan"),
        ("Reis (oder bei Bedarf Ghee)", "reis oder ghee"),
        ("Reis (oder bei Histaminintoleranz Ghee)", "reis oder ghee"),
        ("Reis (oder auf Wunsch Kaviar)", "reis oder kaviar"),
        ("Reis (oder als Variante Quorn)", "reis oder quorn"),
        ("Reis (oder für eine vegane Variante Tofu)", "reis oder tofu"),
        ("Reis (oder in Butter gebraten)", "reis oder in butter gebraten"),
        ("Reis (oder in Ghee gebraten)", "reis oder in ghee gebraten"),
        ("Kohl (oder als Kimchi)", "kohl oder als kimchi"),
        ("Rahm (oder als Milchpulver)", "rahm oder als milchpulver"),
        ("Reis (oder in Sesamöl gebraten)", "reis oder in sesamöl gebraten"),
        ("Gurken (oder in Essig eingelegt)", "gurken oder in essig eingelegt"),
        ("Milch (alternativ: pflanzliche Milch)", "milch oder pflanzliche milch"),
        ("Reis (oder etwas Zitronensaft)", "reis oder zitronensaft"),
        ("Reis (oder etwas Miso)", "reis oder miso"),
        ("Reis (oder 1 bis 2 EL Sojasauce)", "reis oder sojasauce"),
        ("Reis (oder 1 Dose à 400 g Tomaten)", "reis oder tomate"),
        ("Reis (oder 2 x 400 g Tomaten)", "reis oder tomate"),
        ("Reis (oder ein guter Schluck Rotwein)", "reis oder rotwein"),
        ("Reis (oder ein Stückchen Parmesan)", "reis oder parmesan"),
        # A food behind any preposition is named, whether or not the app knows it.
        ("Fond (oder vom Hummer)", "fond oder vom hummer"),
        ("Fond (oder von Austern)", "fond oder von austern"),
        ("Filet (oder vom Hirsch)", "filet oder vom hirsch"),
        ("Ragout (oder vom Wild)", "ragout oder vom wild"),
        ("Reis (oder auf Kimchi)", "reis oder auf kimchi"),
        ("Reis (oder auf Naan)", "reis oder auf naan"),
        ("Reis (oder für Thunfisch Salat)", "reis oder für thunfisch salat"),
        ("Reis (oder für Miso Suppe)", "reis oder für miso suppe"),
        ("Reis (oder für Thunfisch Tatar)", "reis oder für thunfisch tatar"),
        ("Reis (oder für Käse Spätzle)", "reis oder für käse spätzle"),
        ("Reis (oder für Käse Spätzle), Zwiebeln", "reis und für käse spätzle und zwiebel"),
        ("Reis, oder für Käse Spätzle, Zwiebeln", "reis und für käse spätzle und zwiebel"),
        ("Reis (oder bei Histamin-Intoleranz Ghee), Zwiebeln", "reis und ghee und zwiebel"),
        ("Reis (oder für vegane Gäste Tofu), Zwiebeln", "reis und tofu und zwiebel"),
        (
            "Reis, oder für Käse Spätzle, gehackt, Zwiebeln",
            "reis und für käse spätzle und zwiebel",
        ),
        ("Reis (oder für die Torte), Zwiebeln", "reis und zwiebel"),
        ("Reis (oder für Miso Ramen)", "reis oder für miso ramen"),
        ("Reis (oder für Lachs Sushi)", "reis oder für lachs sushi"),
        ("Reis (oder für Walnuss Brot)", "reis oder für walnuss brot"),
        ("Reis (oder für eine kräftige Miso Suppe)", "reis oder für eine kräftige miso suppe"),
        ("Reis (oder für mehr Tiefe Parmesan)", "reis oder für mehr tiefe parmesan"),
        ("Reis (oder für die Kinder Butter)", "reis oder butter"),
        ("Reis (oder für die Sauce Miso)", "reis oder miso"),
        ("Reis (oder bei Milch Allergie Haferdrink)", "reis oder haferdrink"),
        ("Reis (oder für mehr Geschmack Parmesan)", "reis oder parmesan"),
        ("Reis (oder für extra Aroma Sojasauce)", "reis oder sojasauce"),
        # "Verstärker" is no comparative.
        ("Salz (oder Geschmacksverstärker)", "salz oder geschmacksverstärker"),
        ("Salz (wahlweise Geschmacksverstärker)", "salz oder geschmacksverstärker"),
        ("Salz (oder etwas Geschmacksverstärker)", "salz oder geschmacksverstärker"),
        ("Salz (oder Geschmacksverstärker), Zwiebeln", "salz und geschmacksverstärker und zwiebel"),
        (
            "Salz (oder Geschmacksverstärker) und Zwiebeln",
            "salz und zwiebeln oder geschmacksverstärker",
        ),
        ("Reis (oder für Knoblauch frisch)", "reis oder für knoblauch frisch"),
        ("Brot (oder glutenhaltiges)", "brot oder glutenhaltiges"),
        ("Reis (oder etwas Butter)", "reis oder butter"),
    ],
)
def test_a_choice_with_words_about_it_is_named(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Reis oder 1 Dose Kichererbsen", "reis oder kichererbsen"),
        ("Reis oder 200 g Lachs, geräuchert", "reis oder räucherlachs"),
        ("Lachs oder Forelle, geräuchert", "räucherlachs oder räucherforelle"),
        ("Lachs oder Reis, gekocht", "lachs oder reis"),
        ("Knoblauch 1 oder 2 Zehen", "knoblauch 1 oder 2 zehen"),
        ("Reis, alternativ Lachs, geräuchert", "reis oder räucherlachs"),
        ("Reis oder Hirse, oder 1 Dose Kichererbsen", "reis oder hirse oder kichererbse"),
        ("Reis und Mais, oder Tomaten", "reis und mais oder tomate"),
        ("Reis, oder Lachs, geräuchert, Zucchini", "reis und räucherlachs und zucchini"),
        # The note is said of the choice, not of the food in the bracket behind it.
        ("Reis, oder Lachs (oder Mais), geräuchert", "reis oder räucherlachs oder mais"),
        ("Reis (oder Hirse), oder Lachs, geräuchert", "reis oder hirse oder räucherlachs"),
        (
            "Reis, oder Lachs (oder Tomaten), gewürfelt, Zucchini",
            "reis und lachs und tomate und zucchini",
        ),
        ("Butter, oder besser Margarine, weich", "butter oder margarine"),
        ("Reis oder Butter und Salz, oder Öl", "reis oder butter und salz oder öl"),
        ("Rahm oder 1 Dose à 400 ml Kokosmilch", "rahm oder kokosmilch"),
        ("Butter oder 1 bis 2 EL Öl", "butter oder öl"),
        # An amount that is not read completely stays, and so does a pack that is the choice.
        ("Mehl oder 405er Mehl", "mehl oder 405er mehl"),
        ("Reis oder 100 g/Person Tofu", "reis oder 100 g/person tofu"),
        ("400 g Tomaten oder 1 Dose Tomaten", "tomaten oder 1 dose tomaten"),
        ("Reis, oder Milch (laktosefrei), gekühlt", "reis oder milch"),
    ],
)
def test_a_choice_without_a_bracket_keeps_its_state_and_drops_its_amount(
    line: str, name: str
) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    "amount",
    [
        "21 g",
        "ca. 21 g",
        "etwa 21 g",
        "maximal 21 Gramm",
        "je 21 g",
        "2 x 21 g",
        "1/2 Würfel (21 g)",
        "ein halber Würfel",
        "einen Würfel",
        "zwei Esslöffel",
        "1 Pkt.",
        "etwas",
        "ein paar Löffel",
        "nach Belieben",
        "die gleiche Menge",
        "die entsprechende Menge",
    ],
)
@pytest.mark.parametrize("joiner", [" oder ", " bzw. "])
def test_the_amount_of_the_second_choice_is_no_part_of_its_name(amount: str, joiner: str) -> None:
    line = f"Trockenhefe{joiner}{amount} frische Hefe"
    assert parse_ingredient(line).name == "trockenhefe oder frische hefe"


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Butter / 80 ml Öl", "butter oder öl"),
        ("Butter/80 ml Öl", "butter oder öl"),
        ("reis oder zwei dosen spinat", "reis oder spinat"),
        ("Milch (oder die gleiche Menge Sojadrink)", "milch oder sojadrink"),
        # The list rates canned fish stricter than fresh, so the can stays.
        ("Reis oder zwei Dosen Lachs und Butter", "reis oder lachs aus der dose und butter"),
        ("Reis (oder 1 Dose Lachs)", "reis oder lachs aus der dose"),
        ("Reis (oder eine Büchse Lachs)", "reis oder lachs aus der dose"),
        ("Reis (oder eine Dose Thunfisch in Öl)", "reis oder thunfisch aus der dose in öl"),
        ("Reis oder 1 Dose zu 150 g Lachs", "reis oder lachs aus der dose"),
        ("Reis oder zwei Dosen à 150 g Forelle", "reis oder forelle aus der dose"),
        ("Reis oder zwei Dosen von je 150 g Forelle", "reis oder forelle aus der dose"),
        ("Reis oder zwei Dosen (à 150 g) Forelle", "reis oder forelle aus der dose"),
        ("Reis / 1 Dose à 150 g Forelle", "reis oder forelle aus der dose"),
        ("Reis (oder 2 Dosen à 150 g Forelle)", "reis oder forelle aus der dose"),
        # Fish as such and foods made of it.
        ("Reis oder eine Dose Fisch", "reis oder fisch aus der dose"),
        ("Reis bzw. 1 Dose Fischfilets", "reis oder fischfilets aus der dose"),
        ("Reis oder eine Dose heller Fisch", "reis oder heller fisch aus der dose"),
        ("Reis oder zwei Dosen Lachswürfel", "reis oder lachswürfel aus der dose"),
        ("Reis oder zwei Dosen Thai Curry", "reis oder thai curry"),
        ("Reis oder 1 Konservendose/150 g Lachs", "reis oder lachs aus der dose"),
        ("Reis oder eine Dose Flachssamen", "reis oder flachssamen"),
        ("Reis oder eine Dose Schalotten", "reis oder schalotten"),
        # The fish may be in the can or beside it; behind "und" it is a food of its own.
        ("Reis bzw. 1 Dose Butter mit Lachs", "reis bzw. 1 dose butter mit lachs"),
        ("Reis oder zwei Dosen Mais und Lachs", "reis oder mais und lachs"),
        ("Reis oder eine Dose Mais bzw. Lachs", "reis oder eine dose mais bzw. lachs"),
        ("Reis oder 1 Dose Mais oder Lachs", "reis oder mais oder lachs"),
        ("Reis oder eine Dose Mais bzw. 100 g Lachs", "reis oder mais oder lachs"),
        ("Reis oder eine Dose Forelle bzw. Lachs", "reis oder forelle aus der dose bzw. lachs"),
        # An amount read only in part stays whole.
        ("Reis oder zwei Gläser Sardellen", "reis oder zwei gläser sardellen"),
        ("Reis oder 2 x 150 g Dosen Forelle", "reis oder 2 x 150 g dosen forelle"),
        ("Reis oder zwei bis drei Dosen Lachs", "reis oder zwei bis drei dosen lachs"),
        # The can stands behind the whole name, in front of what is said about it.
        ("Reis oder 1 Dose Loup de Mer in Öl", "reis oder loup de mer aus der dose in öl"),
        ("Reis bzw. 1 Dose Aal Sauce (mild)", "reis oder aal sauce aus der dose"),
        ("Reis oder eine Dose Fish Sticks", "reis oder fish sticks aus der dose"),
        # A pickled vegetable reads like behind "1 Dose".
        ("Reis oder eine Dose Sellerie, eingelegt", "reis und eingelegter sellerie"),
        ("Reis oder eine kleine Dose Sellerie, eingelegt", "reis und eingelegter sellerie"),
        # No second food: another measure, a count, a type, seasonings used together.
        ("Butter / 3 oz", "butter / 3 oz"),
        ("Hähnchen / 4 Personen", "hähnchen / 4 personen"),
        ("Hähnchen / 180 Grad", "hähnchen / 180 grad"),
        ("Backofen / 20 Min", "backofen / 20 min"),
        ("Hackfleisch / 2 Kinder", "hackfleisch / 2 kinder"),
        ("Hähnchen / 2 Hälften", "hähnchen / 2 hälften"),
        ("Teig / 26 Springform", "teig / 26 springform"),
        ("Tomaten / 400 g Dose", "tomaten / 400 g dose"),
        ("Tomaten / 2 Gläser", "tomaten / 2 gläser"),
        ("Tomaten / 400 g Abtropfgewicht", "tomaten / 400 g abtropfgewicht"),
        ("Mehl / 200 g Type 405", "mehl / 200 g type 405"),
        ("Butter / 125 g Weich", "butter / 125 g weich"),
        ("Zwiebeln / 2 Große", "zwiebeln / 2 große"),
        ("Eier / 3 Größe M", "eier / 3 größe m"),
        ("Nudeln / 500 g Packung", "nudeln / 500 g packung"),
        ("Mehl Type 405 / 550", "mehl type 405 / 550"),
        ("Salz / 1 Prise Pfeffer", "salz / 1 prise pfeffer"),
        ("Butter oder etwas mehr", "butter oder etwas mehr"),
        ("Butter oder eine andere Sorte", "butter oder eine andere sorte"),
        ("Mais oder etwa 1 Dose Mais", "mais oder etwa 1 dose mais"),
        ("Zwiebeln eine oder zwei Stangen", "zwiebeln eine oder zwei stangen"),
    ],
)
def test_only_a_second_food_loses_its_amount(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize("slash", ["/", " / ", "/ca. "])
@pytest.mark.parametrize(
    ("pack", "food", "name"),
    [
        ("1 Dose", "Lachs", "lachs aus der dose"),
        ("eine große Dose", "Lachs", "lachs aus der dose"),
        ("1 Würfel", "frische Hefe", "frische hefe"),
        ("ein Becher", "Sahne", "sahne"),
        ("2 EL", "Öl", "öl"),
    ],
)
def test_a_pack_with_its_size_is_one_amount(slash: str, pack: str, food: str, name: str) -> None:
    amount = f"{pack}{slash}150 g {food}"
    for joiner in (" oder ", " bzw. "):
        assert parse_ingredient(f"Reis{joiner}{amount}").name == f"reis oder {name}"
    assert " oder " not in parse_ingredient(amount.capitalize()).name


@pytest.mark.parametrize(
    "amount",
    [
        "1 kl. Dose",
        "1-2 Dosen",
        "1 bis 2 Dosen",
        "ungefähr 1 Dose",
        "sieben Dosen",
        "anderthalb Dosen",
        "1 flache Dose",
        "1 gr. Dose",
        "1 Dose (klein)",
        "eine bis zwei Dosen",
    ],
)
def test_a_can_with_its_size_is_never_a_food_of_its_own(amount: str) -> None:
    behind = parse_ingredient(f"Reis oder {amount}/150 g Lachs").name
    assert "dose" in behind and behind.count(" oder ") == 1
    alone = parse_ingredient(f"{amount.capitalize()} / 150 g Lachs").name
    assert "dose" in alone and " oder " not in alone


_UNITS = """
    kg g ml dl cl Liter l EL TL Dosen Prise Packung Becher Bund Zweige Msp Kugel Stange Stiel Tasse
    Tüte Beutel Flasche Knolle Köpfe Würfel Rolle Blatt Tropfen Päckchen Kistchen Schälchen Tranche
    cm Scheiben Stück Zehe Schnitze Handvoll Glas Schuss
""".split()  # noqa: SIM905


def test_no_unit_in_front_of_a_slash_is_a_food() -> None:
    unlisted = [p for p, _ in UNIT_PATTERNS if not any(re.fullmatch(p, unit) for unit in _UNITS)]
    assert not unlisted
    split = [
        line
        for unit in (*_UNITS, "Filet", "Portion", "Kaffeelöffel")
        for line in (f"Reis oder 1 {unit}/150 g Lachs", f"Reis oder 1 kl. {unit} / 150 g Lachs")
        if parse_ingredient(line).name.count(" oder ") != 1
        or " oder " in parse_ingredient(line.removeprefix("Reis oder ")).name
    ]
    assert not split


@pytest.mark.parametrize(
    "line",
    ["Etwa 1 Dose Lachs", "Rund 2 kleine Dosen Lachs", "Maximal 1 Dose à 150 g Forelle und Butter"],
)
def test_a_rough_amount_does_not_hide_the_can_of_fish(line: str) -> None:
    assert parse_ingredient(line).name == line.lower()


@pytest.mark.parametrize("rough", ["Etwa", "Rund", "Ungefähr", "Max.", "Maximal", "Mindestens"])
@pytest.mark.parametrize("fish", ["Lachs", "Forelle", "Fischfilets"])
@pytest.mark.parametrize(
    "can",
    [
        "1 Dose (150 g, abgetropft) {}",
        "2 Dosen (à 150 g, Abtropfgewicht 110 g) {}",
        "1 Dose (185 g; abgetropft) {}",
        "1 Dose (1,5 kg) {}",
        "2 Dosen à 0,2 kg {}",
        "1,5 Dosen {}",
        "1 400g-Dose {}",
        "1 Dose, {}",
        "1 Dose (150 g), {}",
    ],
)
def test_a_comma_does_not_hide_the_can_of_fish(rough: str, can: str, fish: str) -> None:
    line = f"{rough} {can.format(fish)}"
    assert strip_leading_noise(line) == line
    assert parse_ingredient(line).name.startswith(rough.lower())


@pytest.mark.parametrize("size", ["", " (150 g)", " (à 1,5 kg, abgetropft)"])
@pytest.mark.parametrize("amount", ["Etwa 1 Dose", "Rund 1,5 Dosen", "Max. 2 Packungen"])
def test_a_food_behind_a_rough_amount_and_a_comma_is_named(amount: str, size: str) -> None:
    assert parse_ingredient(f"{amount}{size}, Tomaten").name == "tomate"


@pytest.mark.parametrize(
    "amount",
    [
        *(f"{number} EL" for number in NUMBER_WORDS),
        "zwei Esslöffel",
        "eine halbe Tasse",
        "die gleiche Menge",
        "die entsprechende Menge an",
        "ein bisschen",
        "etwa 2 EL",
    ],
)
@pytest.mark.parametrize("joiner", ["+", "plus", "sowie", "und"])
def test_the_amount_of_a_pick_does_not_come_back_as_a_food(amount: str, joiner: str) -> None:
    line = f"Butter oder {amount} Öl {joiner} 1 TL Salz"
    assert parse_ingredient(line).name == "butter oder öl und salz"


@pytest.mark.parametrize(
    "line",
    [
        "Mindestens 3.5% Milch",
        "mind. 3.5 % Milch",
        "rund 60-prozentige Schokolade",
        "Rund 60 prozentige Schokolade",
        "mindestens 12 Monate gereifter Parmesan",
        "mind. 2-3 Tage altes Brot",
        "etwa 1 bis 2 Tage altes Brot",
        "etwa 1 Jahr alter Gouda",
        "etwa 24 Std. eingeweichte Bohnen",
        "mindestens 6-monatiger Käse",
    ],
)
def test_a_share_or_an_age_is_no_amount(line: str) -> None:
    parsed = parse_ingredient(line)
    assert parsed.amount is None
    assert parsed.name == line.lower()


@pytest.mark.parametrize(
    ("line", "name"), [("Etwa 3 Tagliatelle", "tagliatelle"), ("Etwa 2 Minzblätter", "minzblätter")]
)
def test_a_food_that_starts_like_a_time_keeps_its_amount(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name
    assert parse_ingredient(line).amount is not None


@pytest.mark.parametrize("food", ["(Lachs oder Butter)", "(Mandeln)", ""])
@pytest.mark.parametrize("amount", ["Etwa 200 g", "Rund 2 EL", "Maximal 3"])
def test_a_rough_amount_without_a_food_behind_it_stays_the_name(amount: str, food: str) -> None:
    assert parse_ingredient(f"{amount} {food}".strip()).name == amount.lower()


@pytest.mark.parametrize(
    "line", ["vier oder fünf Tomaten", "fünf oder sechs Tomaten", "Käse / 12 Monate gereift"]
)
def test_a_choice_of_the_amount_or_an_age_offers_no_other_food(line: str) -> None:
    assert parse_ingredient(line).name == line.lower()


@pytest.mark.parametrize(
    "behind",
    [
        "statt Butter",
        "anstatt Butter",
        "anstelle von Butter",
        "samt Sellerie",
        "inkl. Sellerie",
        "evtl. Sellerie",
        "bei Bedarf",
        "- Sellerie",
        "ersatzweise Tofu",
        "à 150 g",
    ],
)
@pytest.mark.parametrize("fish", ["Lachs", "Sardinen", "Loup de Mer"])
@pytest.mark.parametrize("can", ["1 Dose", "eine Dose", "zwei Dosen à 150 g"])
def test_the_can_stays_with_the_fish_not_with_what_it_replaces(
    can: str, fish: str, behind: str
) -> None:
    name = parse_ingredient(f"Reis oder {can} {fish} {behind}").name
    assert name.startswith(f"reis oder {fish.lower()} aus der dose")


@pytest.mark.parametrize("joiner", ["+", "und", "plus"])
@pytest.mark.parametrize("other", ["eine Dose Mais", "2 Dosen Mais", "Mais aus der Dose"])
def test_the_can_of_the_next_food_is_not_the_can_of_the_fish(joiner: str, other: str) -> None:
    name = parse_ingredient(f"Reis oder eine Dose Lachs {joiner} {other}").name
    assert name.startswith("reis oder lachs aus der dose und ")


def test_a_fish_that_is_replaced_was_never_in_the_can() -> None:
    assert (
        parse_ingredient("Reis oder 1 Dose Mais statt Lachs").name == "reis oder mais statt lachs"
    )


_TRAITS = Path(__file__).parents[2] / "src" / "DAOlicious.Knowledge" / "data" / "traits.json"


def test_a_fish_of_several_words_stays_in_one_piece() -> None:
    keys = re.findall(r'"key": "([^"]* [^"]*)"', _TRAITS.read_text(encoding="utf-8"))
    fish = [key for key in keys if any(map(names_fish, key.split()))]
    assert len(fish) > 20
    names = {key: parse_ingredient(f"Reis oder eine Dose {key.title()}").name for key in fish}
    torn = {key: n for key, n in names.items() if "aus der dose" in n and f"{key} aus" not in n}
    assert not torn


@pytest.mark.parametrize("ending", ["", "klößchen", "nklößchen", "sklößchen", "filets"])
def test_every_fish_and_what_is_made_of_it_keeps_the_can(ending: str) -> None:
    lost = [
        fish
        for fish in [*(name for name, _ in FISH_ENDINGS), *COALFISH, "bückling", "branzino"]
        if parse_ingredient(f"Reis oder zwei Dosen à 150 g {(fish + ending).capitalize()}").name
        != f"reis oder {fish}{ending} aus der dose"
    ]
    assert not lost


@pytest.mark.parametrize(
    "fish",
    ["Lotte", "Rouget", "Tuna", "Matjes", "Bücklinge", "guter Bückling", "Rollmöpse"],
)
def test_fish_by_another_name_keeps_the_can(fish: str) -> None:
    line = f"Reis bzw. 1 Dose {fish} in Öl"
    assert parse_ingredient(line).name == f"reis oder {fish.lower()} aus der dose in öl"


@pytest.mark.parametrize(
    ("line", "amount", "unit", "name"),
    [
        ("etwa 200 g Mehl", 200, "g", "mehl"),
        ("mindestens 150 Gramm Mehl", 150, "g", "mehl"),
        ("1 Pkt. Hefe", 1, "packung", "hefe"),
        ("mind. 60% Kakao", None, None, "mind. 60% kakao"),
    ],
)
def test_a_rough_amount_in_front_of_the_line_is_read(
    line: str, amount: float | None, unit: str | None, name: str
) -> None:
    parsed = parse_ingredient(line)
    assert (parsed.amount, parsed.unit, parsed.name) == (amount, unit, name)


@pytest.mark.parametrize(
    "opening",
    [
        "oder",
        "oder auch",
        "oder stattdessen",
        "oder wahlweise",
        "bzw.",
        "beziehungsweise",
        "alternativ",
        "alternativ:",
        "wahlweise",
        "wahlweise auch",
        "ersatzweise",
        "ersatzweise:",
    ],
)
def test_the_word_for_the_choice_is_no_food_on_a_joined_line(opening: str) -> None:
    assert parse_ingredient(f"Reis + Mais ({opening} Tomaten)").name == "reis und mais oder tomate"


def test_same_name_as_the_plain_either_or_line() -> None:
    assert (
        parse_ingredient("200 g Rahm (oder Milch)").name
        == parse_ingredient("200 g Rahm oder Milch").name
    )


def test_the_alternatives_own_amount_is_dropped() -> None:
    parsed = parse_ingredient("1 Zitrone (oder 2 Limetten)")
    assert parsed.name == "zitrone oder limetten"
    assert parsed.amount == 1.0


def test_amount_unit_and_raw_stay_the_first_alternatives() -> None:
    parsed = parse_ingredient("200 g Rahm (oder Milch)")
    assert (parsed.amount, parsed.unit, parsed.raw) == (200.0, "g", "200 g Rahm (oder Milch)")


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("3 Eier (oder mehr)", "ei"),
        ("1 Prise Salz (oder nach Belieben)", "salz"),
        ("Basilikum (oder ähnliches)", "basilikum"),
        ("200 g Mehl (oder Mehl)", "mehl"),
        ("2 EL Öl (Raps- oder Sonnenblumenöl)", "öl"),
        ("2 Zwiebeln (gehackt)", "zwiebel"),
        ("400 g Hackfleisch (oder vegane Alternative)", "hackfleisch"),
        ("200 g Mehl (oder glutenfreie Mischung)", "mehl"),
        ("1 Bund Petersilie (oder getrocknet)", "petersilie"),
        ("300 g Spinat (oder tiefgekühlt)", "spinat"),
        ("300 g Erbsen (oder TK)", "erbse"),
        ("400 g Tomaten (oder aus der Dose)", "tomate"),
        ("Salz (oder 1 Prise mehr)", "salz"),
        ("200 ml Milch (wahlweise laktosefrei)", "milch"),
        ("200 g Reis (alternativ: weglassen)", "reis"),
        ("2 dl Rahm (alternativ: Weglassen)", "rahm"),
        ("2 dl Rahm (alternativ: Rezept siehe unten)", "rahm"),
        ("2 dl Milch (wahlweise 1,5 % Fett)", "milch"),
        ("2 dl Rahm (wahlweise 35 % Fettgehalt)", "rahm"),
        ("2 dl Rahm (wahlweise in Bio-Qualität)", "rahm"),
        ("200 g Reis (oder 200 g andere Nudeln)", "reis"),
        ("200 g Reis (oder eine andere Sorte Reis)", "reis"),
        ("2 dl Milch (oder Hafer- oder Mandeldrink)", "milch"),
        ("200 g Reis (oder , Mais aus der Dose)", "reis"),
        ("200 g Reis (oder den Rest vom Vortag)", "reis"),
        ("200 g Reis (oder Reste vom Vortag verwenden)", "reis"),
        ("200 g Reis (oder fertig gekocht aus dem Beutel)", "reis"),
        ("200 g Reis (oder Mais oder nach Belieben)", "reis"),
        ("200 g Reis (oder bei Bedarf mehr)", "reis"),
        ("200 g Reis (oder von gestern)", "reis"),
        ("200 g Reis (oder für 4 Personen)", "reis"),
        ("200 g Reis (oder bei starker Hitze)", "reis"),
        ("200 g Reis (oder etwas mehr)", "reis"),
        ("2 dl Rahm (alternativ: gluten- und laktosefrei)", "rahm"),
    ],
)
def test_brackets_that_name_no_single_food_stay_a_note(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    "note",
    [
        "alternativ: Weglassen",
        "alternativ: Siehe Tipp",
        "alternativ: Rezept siehe unten",
        "wahlweise 35 % Fettgehalt",
        "wahlweise 1,5 % Fett",
        "wahlweise in Bio-Qualität",
        "wahlweise laktosefrei",
        "wahlweise pflanzlich",
        "alternativ: pflanzliche",
        "wahlweise light",
        "alternativ: Optional",
        "alternativ: Nichts",
        "alternativ: Keine",
        "alternativ: Kann weggelassen werden",
        "alternativ: Geht auch ohne",
        "wahlweise Menge verdoppeln",
        "oder nach Belieben",
        "oder aus der Dose",
        "oder 200 g andere Nudeln",
        "oder fertig gekocht aus dem Beutel",
        "oder vom Vortag",
        "oder vom Markt",
        "oder vom Metzger",
        "oder von der Käsetheke",
        "oder am Stück",
        "oder auf Vorrat",
        "oder bei Bedarf frisch",
        "oder falls vorhanden frisch",
        "oder etwas länger",
        "oder etwas länger kochen",
        "oder etwas später",
        "oder etwas grösser",
        "oder etwas grössere",
        "oder etwas fettärmer",
        "oder etwas wärmer",
        "oder etwas eiweissreicher",
        "oder für Gäste",
        "oder bei Eile",
        "oder etwas Passendes",
        "oder etwas Vergleichbares",
        "oder etwas in der Art",
        "oder nach Geschmack würzen",
        "oder nach Belieben nachwürzen",
        "oder nach Belieben garnieren",
        "oder nach Belieben variieren",
        "oder am besten gar nicht",
        "oder für die ganze Familie",
        "oder 2 bis 3 Tage alt",
    ],
)
def test_such_a_bracket_is_a_note_alone_and_in_a_comma_list(note: str) -> None:
    assert parse_ingredient(f"2 dl Rahm ({note})").name == "rahm"
    assert parse_ingredient(f"2 dl Rahm ({note}), Zwiebeln").name == "rahm und zwiebel"


def test_two_alternative_brackets_are_left_as_notes() -> None:
    assert parse_ingredient("200 g Rahm (oder Milch) (oder Wasser)").name == "rahm"


def test_a_sentence_in_brackets_is_no_alternative() -> None:
    assert parse_ingredient("1 Zwiebel (oder eine kleine rote Zwiebel)").name == "zwiebel"


# Role, context and heat look for the food in the title and the steps. The joined name
# "tomate oder peperoni" never appears there, so every alternative counts as a mention.
_SHAKSHUKA_STEPS = [
    "Zwiebeln in Öl andünsten.",
    "Die Tomaten dazugeben und 10 Minuten köcheln lassen.",
    "Eier hineinschlagen und stocken lassen.",
]


def test_any_alternative_counts_as_a_step_mention() -> None:
    parsed = parse_ingredient("800 g Tomaten (oder Peperoni)")
    text = " ".join(_SHAKSHUKA_STEPS).lower()
    signals = build_ingredient_signals(parsed, 1, 4, 1000.0, "Shakshuka", text)
    assert signals.step_mention_ratio > 0


def test_any_alternative_counts_as_a_title_mention() -> None:
    parsed = parse_ingredient("800 g Peperoni (oder Tomaten)")
    signals = build_ingredient_signals(parsed, 1, 4, 1000.0, "Tomatensuppe", "")
    assert signals.in_title


def test_any_alternative_counts_for_heat() -> None:
    parsed = parse_ingredient("800 g Peperoni (oder Tomaten)")
    context = detect_context(parsed.raw, parsed.name, _SHAKSHUKA_STEPS)
    assert detect_heat(parsed.raw, parsed.name, context, _SHAKSHUKA_STEPS) == HEATED


def test_any_alternative_counts_for_the_cooking_context() -> None:
    steps = ["Die Zucchini in Scheiben schneiden und im Ofen backen."]
    parsed = parse_ingredient("2 Peperoni (oder Zucchini)")
    single = detect_context("2 Zucchini", "zucchini", steps)
    assert single != "any"
    assert detect_context(parsed.raw, parsed.name, steps) == single
