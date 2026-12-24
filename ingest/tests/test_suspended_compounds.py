"""A suspended compound ("Gemüse-/Hühnerbrühe") is read as the two whole foods it names.

As written, the first food was lost or wrong: "Weiß-/Rotwein" named no wine the knowledge base
lists, and "Rinder-, Gemüse- oder Hühnerbrühe" kept only "rinder-", so the line had no rating at
all. The lines below are written for this test.
"""

from __future__ import annotations

import re
from pathlib import Path

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.structural_role import assign_role, build_ingredient_signals
from daolicious_ingest.suspended_compounds import write_out


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("1 l Gemüse-/Hühnerbrühe", "gemüsebrühe oder hühnerbrühe"),
        ("1 l Gemüse- / Hühnerbrühe, heiss", "gemüsebrühe oder hühnerbrühe"),
        ("1 l Gemüse- oder Hühnerbrühe", "gemüsebrühe oder hühnerbrühe"),
        ("100 ml Weiß-/Rotwein", "weißwein oder rotwein"),
        ("2 EL Zitronen- bzw. Limettensaft", "zitronensaft oder limettensaft"),
        ("200 g Weizen-/Dinkelmehl (Type 550)", "weizenmehl oder dinkelmehl"),
        ("Sonnenblumen-/Kürbiskerne zum Bestreuen", "sonnenblumenkerne oder kürbiskerne"),
        (
            "1 l Rinder-, Gemüse- oder Hühnerbrühe",
            "rinderbrühe oder gemüsebrühe oder hühnerbrühe",
        ),
        (
            "1 l Rinder-, Gemüse- bzw. Hühnerbrühe",
            "rinderbrühe oder gemüsebrühe oder hühnerbrühe",
        ),
        (
            "1 l Rinder-, Gemüse-/Hühnerbrühe",
            "rinderbrühe oder gemüsebrühe oder hühnerbrühe",
        ),
        (
            "1 l Rinder-/Gemüse- oder Hühnerbrühe",
            "rinderbrühe oder gemüsebrühe oder hühnerbrühe",
        ),
        ("Gemüse-/Hühnerbrühe/Wasser", "gemüsebrühe oder hühnerbrühe oder wasser"),
        (
            "Rindsbouillon (oder Gemüse-/Hühnerbouillon)",
            "rindsbouillon oder gemüsebouillon oder hühnerbouillon",
        ),
        # Joined with "und" both are used, so none is offered as a choice.
        ("100 ml Zitronen- und Orangensaft", "zitronensaft und orangensaft"),
        ("1 l Gemüse- & Hühnerbrühe", "gemüsebrühe & hühnerbrühe"),
        (
            "1 l Rinder-, Gemüse- und Hühnerbrühe",
            "rinderbrühe und gemüsebrühe und hühnerbrühe",
        ),
        (
            "3 EL Sojasauce und Zitronen- und Orangensaft",
            "sojasauce und zitronensaft und orangensaft",
        ),
        ("100 g Hasel- und/oder Walnüsse", "haselnüsse oder walnüsse"),
        ("2 EL Tomaten-/Paprikamark", "tomatenmark oder paprikamark"),
        ("1 TL Senf- und Pfefferkörner", "senfkörner und pfefferkörner"),
        ("5 dl Malz- oder Weizenbier", "malzbier oder weizenbier"),
        # Without "nuss" the first nut is lost, and "Haselmehl" would pass for a flour.
        ("100 g Hasel- und Walnussmehl", "haselnussmehl und walnussmehl"),
        ("100 g Hasel-/Walnussmehl", "haselnussmehl oder walnussmehl"),
        ("100 g Hasel- und Walnusskerne", "haselnusskerne und walnusskerne"),
        ("100 g Hasel-/Walnusskerne", "haselnusskerne oder walnusskerne"),
        ("2 EL Hasel- und Walnussöl", "haselnussöl und walnussöl"),
        ("2 EL Hasel-/Walnussöl", "haselnussöl oder walnussöl"),
        ("2 EL Hasel- und Walnussmus", "haselnussmus und walnussmus"),
        ("2 EL Hasel-/Walnussmus", "haselnussmus oder walnussmus"),
        ("50 g Erd-, Hasel- und Walnüsse", "erdnüsse und haselnüsse und walnüsse"),
        ("100 g Mandel- und Haselnussmehl", "mandelmehl und haselnussmehl"),
        ("100 g Hasel- und Mandelkerne", "haselnusskerne und mandelkerne"),
        # A first food without milk gets none from the second.
        ("2 EL Kakao- oder Magermilchpulver", "kakaopulver oder magermilchpulver"),
        # "Erd-" and "Baum-" are the nut in front of a nut product, and only there.
        ("100 g Erd- und Mandelmehl", "erdnussmehl und mandelmehl"),
        ("100 g Erd- und Mandelbutter", "erdnussbutter und mandelbutter"),
        ("100 g Erd- und Mandelmus", "erdnussmus und mandelmus"),
        ("100 g Erd- und Mandelkerne", "erdnusskerne und mandelkerne"),
        ("1 dl Erd- und Sonnenblumenöl", "erdnussöl und sonnenblumenöl"),
        ("100 g Baum- und Mandelmehl", "baumnussmehl und mandelmehl"),
        ("200 g Erd- und Himbeeren", "erdbeeren und himbeeren"),
        # Nor in front of what is made of berries.
        ("100 g Erd- und Himbeermus", "erdbeermus und himbeermus"),
        ("2 dl Erd- und Himbeermilch", "erdbeermilch und himbeermilch"),
        ("100 g Erd- und Himbeermarmelade", "erdbeermarmelade und himbeermarmelade"),
        ("100 g Him-/Brombeergelee", "himbeergelee oder brombeergelee"),
        ("2 dl Holunder-/Himbeersirup", "holundersirup oder himbeersirup"),
        # "Fischweinsauce" would hide the fish and read as pork.
        ("2 dl Fisch-/Weissweinsauce", "fischsauce oder weissweinsauce"),
        ("2 dl Fisch- und Weissweinsauce", "fischsauce und weissweinsauce"),
        ("2 dl Curry- und Kokosmilchsuppe", "currysuppe und kokosmilchsuppe"),
        ("2 dl Hasel- und Mandelmilch", "haselnussmilch und mandelmilch"),
        # The whole list in the bracket is the alternative.
        (
            "1 l Wasser (oder Rinder-, Gemüse- und Hühnerbrühe)",
            "wasser oder rinderbrühe und gemüsebrühe und hühnerbrühe",
        ),
        # "Soja-" alone hid the wheat of soy sauce.
        ("1 EL Soja-/Fischsauce", "sojasauce oder fischsauce"),
        # "Vollkorn-" alone hid the wheat, whatever the case, the hyphen or a word in between.
        ("200 g Vollkorn- und Mandelmehl", "vollkornmehl und mandelmehl"),
        ("200 g vollkorn- und haselnussmehl", "vollkornmehl und haselnussmehl"),
        ("VOLLKORN- UND WALNUSSMEHL", "vollkornmehl und walnussmehl"),
        ("200 g Vollkorn\u2013 und Mandelmehl", "vollkornmehl und mandelmehl"),
        ("200 g Bio-Vollkorn- und Mandelmehl", "bio-vollkornmehl und mandelmehl"),
        ("Vollkorn- und fein gemahlenes Mandelmehl", "vollkornmehl und fein gemahlenes mandelmehl"),
        (
            "Vollkorn- und sehr fein gemahlenes Mandelmehl",
            "vollkornmehl und sehr fein gemahlenes mandelmehl",
        ),
        (
            "Vollkorn- bzw. sehr fein gemahlenes Mandelmehl",
            "vollkornmehl oder sehr fein gemahlenes mandelmehl",
        ),
        ("200 g Vollkorn-und Mandelmehl", "vollkornmehl und mandelmehl"),
        ("200 g vollkorn-oder mandelmehl", "vollkornmehl oder mandelmehl"),
        ("200 g Vollkorn-&Mandelmehl", "vollkornmehl & mandelmehl"),
        ("4 Vollkorn- und Maistortillas", "vollkorntortillas und maistortillas"),
        ("rinder-, gemüse- oder hühnerbrühe", "rinderbrühe oder gemüsebrühe oder hühnerbrühe"),
        # Typed small, the slash is a choice too.
        ("vollkorn-/mandelmehl", "vollkornmehl oder mandelmehl"),
        ("rot- bzw. weisswein", "rotwein oder weisswein"),
    ],
)
def test_both_foods_are_named_in_full(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


def test_amount_unit_and_raw_stay() -> None:
    parsed = parse_ingredient("1 l Gemüse-/Hühnerbrühe")
    assert (parsed.amount, parsed.unit, parsed.raw) == (1.0, "l", "1 l Gemüse-/Hühnerbrühe")


@pytest.mark.parametrize(
    ("text", "written"),
    [
        # The longest listed head: ground meat, not meat; wine vinegar, not vinegar.
        ("Rinder-/Schweinehackfleisch", "Rinderhackfleisch/Schweinehackfleisch"),
        ("Rot-/Weissweinessig", "Rotweinessig/Weissweinessig"),
        ("Hirsch-/Rindertrockenfleisch", "Hirschtrockenfleisch/Rindertrockenfleisch"),
        ("Apfel-/Birnendicksaft", "Apfeldicksaft/Birnendicksaft"),
        ("Geflügel-/Schweineleberwurst", "Geflügelleberwurst/Schweineleberwurst"),
        # Here the part before the head is the word's own first part.
        ("Blut-/Leberwurst", "Blutwurst/Leberwurst"),
        ("Zartbitter-/Vollmilchschokolade", "Zartbitterschokolade/Vollmilchschokolade"),
        # What the first word already carries is not repeated.
        ("Rotwein-/Weissweinessig", "Rotweinessig/Weissweinessig"),
        ("Rinderhack-/Schweinehackfleisch", "Rinderhackfleisch/Schweinehackfleisch"),
        ("Voll-/Magermilchpulver", "Vollmilchpulver/Magermilchpulver"),
        ("Kakao-/Milchpulver", "Kakaopulver/Milchpulver"),
        ("Kakao-/Magermilchpulver", "Kakaopulver/Magermilchpulver"),
        ("Kokos-/Vollmilchpulver", "Kokosmilchpulver/Vollmilchpulver"),
        ("Gemüse-/Hühnerbrühpulver", "Gemüsebrühpulver/Hühnerbrühpulver"),
        ("Gemüse-/Hühnerbrühepulver", "Gemüsebrühepulver/Hühnerbrühepulver"),
        ("Gemüse-/Hühnerbouillonpulver", "Gemüsebouillonpulver/Hühnerbouillonpulver"),
        ("Tomaten-/Zwiebelsuppenpulver", "Tomatensuppenpulver/Zwiebelsuppenpulver"),
        ("Vanille-/Schokoladenpuddingpulver", "Vanillepuddingpulver/Schokoladenpuddingpulver"),
        ("Soja-/Erbsenproteinpulver", "Sojaproteinpulver/Erbsenproteinpulver"),
        # "Hummus" ends in "mus" but is another food.
        ("Kürbis-/Randenhummus", "Kürbishummus/Randenhummus"),
        ("Pilz-/Tomatenrahmsauce", "Pilzrahmsauce/Tomatenrahmsauce"),
        ("Tomaten-/Rahmsauce", "Tomatensauce/Rahmsauce"),
        ("Pilz-/Käsesauce", "Pilzsauce/Käsesauce"),
        ("Pilz-/Schmandsauce", "Pilzsauce/Schmandsauce"),
        # Cream, cheese or wine in front of a sauce, soup or powder belongs to both.
        ("Pilz-/Tomatenrahmsoße", "Pilzrahmsoße/Tomatenrahmsoße"),
        ("Pilz-/Tomatenrahmsosse", "Pilzrahmsosse/Tomatenrahmsosse"),
        ("Champignon-/Kräutersahnesauce", "Champignonsahnesauce/Kräutersahnesauce"),
        ("Champignon-/Kräutersahnesoße", "Champignonsahnesoße/Kräutersahnesoße"),
        ("Champignon-/Kräutersahnesosse", "Champignonsahnesosse/Kräutersahnesosse"),
        ("Pilz-/Tomatenrahmsuppe", "Pilzrahmsuppe/Tomatenrahmsuppe"),
        ("Pilz-/Tomatenkäsesauce", "Pilzkäsesauce/Tomatenkäsesauce"),
        ("Rot-/Weissweinsauce", "Rotweinsauce/Weissweinsauce"),
        ("Erdbeer-/Himbeerjoghurtpulver", "Erdbeerjoghurtpulver/Himbeerjoghurtpulver"),
        ("Soja-/Pfefferrahmsauce", "Sojasauce/Pfefferrahmsauce"),
        ("Vanille-/Magermilchpulver", "Vanillepulver/Magermilchpulver"),
        ("Pilz-/Buttermilchsauce", "Pilzbuttermilchsauce/Buttermilchsauce"),
        ("Kräuter-/Frischkäsesauce", "Kräuterfrischkäsesauce/Frischkäsesauce"),
        ("Milch-/Magermilchpulver", "Milchpulver/Magermilchpulver"),
        ("Rahm-/Pilzrahmsauce", "Rahmsauce/Pilzrahmsauce"),
        # Only a kind of wine shares the wine.
        ("Fisch-/Rotweinsoße", "Fischsoße/Rotweinsoße"),
        ("Fisch-/Weissweinsuppe", "Fischsuppe/Weissweinsuppe"),
        ("Kirsch-/Rotweinsauce", "Kirschsauce/Rotweinsauce"),
        ("Hirsch-/Rotweinsauce", "Hirschsauce/Rotweinsauce"),
        ("Rotwein-/Weissweinsauce", "Rotweinsauce/Weissweinsauce"),
        ("Kirsch-/Rotweinessig", "Kirschessig/Rotweinessig"),
        ("Sherry-/Weissweinessig", "Sherryweinessig/Weissweinessig"),
        ("Champagner-/Rotweinessig", "Champagnerweinessig/Rotweinessig"),
        ("Sherry-/Weissweinsauce", "Sherrysauce/Weissweinsauce"),
        ("Kirsch-/Apfelwein", "Kirschwein/Apfelwein"),
        # A plant's milk, butter or cream is not shared as dairy.
        ("Curry-/Kokosmilchsauce", "Currysauce/Kokosmilchsauce"),
        ("Spinat-/Kokosmilchsuppe", "Spinatsuppe/Kokosmilchsuppe"),
        ("Pilz-/Haselnussmilchsauce", "Pilzsauce/Haselnussmilchsauce"),
        ("Tomaten-/Erdnussbuttersauce", "Tomatensauce/Erdnussbuttersauce"),
        ("Spinat-/Hafersahnesauce", "Spinatsauce/Hafersahnesauce"),
        ("Pilz-/Sojacremesauce", "Pilzsauce/Sojacremesauce"),
        # These are dairy although a plant stands in front.
        ("Gemüse-/Haferrahmsuppe", "Gemüserahmsuppe/Haferrahmsuppe"),
        ("Pilz-/Haselnussrahmsauce", "Pilzrahmsauce/Haselnussrahmsauce"),
        ("Curry-/Kokosrahmsuppe", "Curryrahmsuppe/Kokosrahmsuppe"),
        ("Pilz-/Sojakäsesauce", "Pilzkäsesauce/Sojakäsesauce"),
        ("Fisch-/Kräuternussbuttersauce", "Fischbuttersauce/Kräuternussbuttersauce"),
        ("Fisch-/Nussbuttersauce", "Fischbuttersauce/Nussbuttersauce"),
        # Whatever stands behind the dairy goes with it.
        ("Pilz-/Käsecremesauce", "Pilzkäsecremesauce/Käsecremesauce"),
        ("Pilz-/Frischkäsecremesuppe", "Pilzfrischkäsecremesuppe/Frischkäsecremesuppe"),
        ("Speck-/Kräuterkäsefonduesauce", "Speckkäsefonduesauce/Kräuterkäsefonduesauce"),
        ("Rahm-/Pilzrahmcremesuppe", "Rahmcremesuppe/Pilzrahmcremesuppe"),
        ("Curry-/Kokosmilchcremesuppe", "Currycremesuppe/Kokosmilchcremesuppe"),
        ("Pilz-/Tomatencremesauce", "Pilzcremesauce/Tomatencremesauce"),
        ("Pilz-/Rahmweinsauce", "Pilzsauce/Rahmweinsauce"),
        ("Fisch-/Kräuterrahmweissweinsauce", "Fischrahmweissweinsauce/Kräuterrahmweissweinsauce"),
        # A sauce shares its mustard, tomatoes, nuts or fish the same way.
        ("Honig-/Dillsenfsauce", "Honigsenfsauce/Dillsenfsauce"),
        ("Basilikum-/Kirschtomatensauce", "Basilikumtomatensauce/Kirschtomatensauce"),
        ("Curry-/Kokoserdnusssauce", "Curryerdnusssauce/Kokoserdnusssauce"),
        ("Rinder-/Kirschtomatensuppe", "Rindertomatensuppe/Kirschtomatensuppe"),
        ("Pilz-/Senfsauce", "Pilzsauce/Senfsauce"),
        # "Schwein" ends in "wein" but is no wine.
        ("Rind-/Schweinsauce", "Rindsauce/Schweinsauce"),
        # A first food with a powder of its own does not take the longer one.
        ("Back-/Vanillepuddingpulver", "Backpulver/Vanillepuddingpulver"),
        ("Curry-/Gemüsebrühpulver", "Currypulver/Gemüsebrühpulver"),
        # Three shared letters are chance ("Kirsch-" and "schokolade").
        ("Kirsch-/Zartbitterschokolade", "Kirschschokolade/Zartbitterschokolade"),
    ],
)
def test_shared_head(text: str, written: str) -> None:
    assert write_out(text) == written


def _dairy_names() -> list[str]:
    """Every one-word dairy of the lactose table, and the ones only traits.json names."""
    table = Path(__file__).parents[2] / "src/DAOlicious.Knowledge/data/lactose.json"
    names = re.findall(
        r'"canonicalName": "([a-zäöüß]+)",\s*"load": "(?:High|Low)"', table.read_text("utf-8")
    )
    assert len(names) > _FEWEST_DAIRY_NAMES
    return [*names, *_TRAIT_DAIRY.split()]


_FEWEST_DAIRY_NAMES = 25
_TRAIT_DAIRY = """
    obers topfen skyr burrata feta halloumi pecorino sbrinz greyerzer vacherin camembert raclette
    appenzeller tilsiter fontina taleggio provolone scamorza reblochon gorgonzola roquefort paneer
    bechamel hollandaise bearnaise
"""


# SharedDairyTests.cs rates the written name: none is free of lactose.
@pytest.mark.parametrize("name", _dairy_names())
@pytest.mark.parametrize(
    "dish", ["sauce", "soße", "suppe", "cremesauce", "cremesoße", "cremesuppe"]
)
def test_the_first_food_keeps_the_dairy_both_share(name: str, dish: str) -> None:
    first = write_out(f"Pilz-/Kräuter{name}{dish}").split("/")[0].lower()
    shared = first.removeprefix("pilz").removesuffix(dish)
    assert shared
    assert name.endswith(shared)


@pytest.mark.parametrize(
    "text",
    [
        # One product, not a choice.
        "Salz- und Pfeffermischung",
        "Hefe- und Sauerteiggebäck",
        # What is left out of a food names no second food.
        "ei- und glutenfreie Nudeln",
        "nuss- und glutenfreies Vollkornbrot",
        "nuss-und sehr glutenfreies Vollkornbrot",
        "Soja- und laktosefreie Kokosmilch",
        "zucker- und fettarmer Magerquark",
        # The wine, not a "Weinsaft".
        "Wein- oder Traubensaft",
        "Rotwein-oder Traubensaft",
        # A dash behind a space ends the first food.
        "Wein \u2013 oder Traubensaft",
        # "Schwein" ends in "wein" but is no compound of it.
        "Rind-/Schwein",
        # Neither "Fischwein" nor "Hirschwein" is a wine, and both would read as pork.
        "Fisch-/Rotwein",
        "Hirsch- und Rotwein",
        # Nor is "Alkohol" a cabbage.
        "Zucker- und Alkohol",
        # A head that is not listed.
        "Kräuter-/Gewürzmischung",
        # A longer head that is not listed: smoked venison is no fresh venison.
        "Hirsch-/Rinderräucherfleisch",
        # The last word is the head itself, so it shares nothing.
        "Voll-/Milch",
        # Hyphens inside a word and plain choices.
        "Nori-Blätter/Reis",
        "Rahm/Milch",
        "Zehe/n Knoblauch",
    ],
)
def test_other_text_stays(text: str) -> None:
    assert write_out(text) == text


@pytest.mark.parametrize(
    ("line", "title", "steps"),
    [
        ("500 g Rinder-/Schweinehackfleisch", "Hackfleischpfanne", "hackfleisch anbraten."),
        (
            "500 g Rinderhackfleisch oder Schweinehackfleisch",
            "Hackfleischpfanne",
            "hackfleisch anbraten.",
        ),
        ("500 g Rinder- und Schweinehackfleisch", "Hackfleischpfanne", "hackfleisch anbraten."),
        ("100 g Sonnenblumen-/Kürbiskerne", "Kernesuppe", "kerne rösten."),
    ],
)
def test_the_shared_part_names_the_line(line: str, title: str, steps: str) -> None:
    parsed = parse_ingredient(line)
    signals = build_ingredient_signals(parsed, 0, 2, 1000.0, title, steps, [parsed.name, "zwiebel"])
    assert signals.in_title
    assert signals.step_mention_ratio == 1.0
    assert assign_role(signals) == "defining"


def test_the_shared_part_does_not_name_the_line_next_to_another_one() -> None:
    parsed = parse_ingredient("1 l Rinder-/Gemüsebrühe")
    signals = build_ingredient_signals(
        parsed, 0, 2, 1000.0, "Eintopf", "brühe angiessen.", [parsed.name, "hühnerbrühe"]
    )
    assert signals.step_mention_ratio == 0.0


@pytest.mark.parametrize(
    ("text", "written"),
    [
        ("Kicher- und grüne Erbsen", "Kichererbsen und grüne Erbsen"),
        ("Kidney- oder weiße Bohnen", "Kidneybohnen oder weiße Bohnen"),
        ("Kidney- und Kichererbsen", "Kidneybohnen und Kichererbsen"),
        ("Kicher- und Kidneybohnen", "Kichererbsen und Kidneybohnen"),
        ("kicher-/kidneybohnen", "kichererbsen oder kidneybohnen"),
        ("Kicher-, Kidney- und weiße Bohnen", "Kichererbsen und Kidneybohnen und weiße Bohnen"),
        ("Soja-, Kidney- und Kichererbsen", "Sojabohnen und Kidneybohnen und Kichererbsen"),
        ("Kidney-, Kichererbsen und Mais", "Kidneybohnen, Kichererbsen und Mais"),
        ("Kicher - und Kidneybohnen", "Kichererbsen und Kidneybohnen"),
        ("Kidney- und Paprika", "Kidneybohnen und Paprika"),
        ("Kicher- und Blumenkohl", "Kichererbsen und Blumenkohl"),
        # Made of the pulse.
        ("Kicher- und Erbsenmehl", "Kichererbsenmehl und Erbsenmehl"),
        ("Kicher- und Kidneybohnenmus", "Kichererbsenmus und Kidneybohnenmus"),
        # Other pulses that only another pulse explains.
        ("Mungo- und Kichererbsen", "Mungobohnen und Kichererbsen"),
        ("Zucker- und Buschbohnen", "Zuckererbsen und Buschbohnen"),
        ("Zucker- und Kichererbsen", "Zuckererbsen und Kichererbsen"),
        ("Soja- und Kichererbsenmehl", "Sojamehl und Kichererbsenmehl"),
    ],
)
def test_a_shortened_pulse_keeps_its_own_name(text: str, written: str) -> None:
    assert write_out(text) == written


@pytest.mark.parametrize("text", ["Kicher-Erbsen", "Kidney-Bohnen", "Steak-and-Kidney-Pie"])
def test_a_pulse_written_with_a_hyphen_stays(text: str) -> None:
    assert write_out(text) == text


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("200 g Kicher- und grüne Erbsen", "kichererbsen und grüne erbsen"),
        ("1 Dose Kidney- und Kichererbsen, abgetropft", "kidneybohnen und kichererbsen"),
        ("200 g Kicher- bzw. grüne Erbsen", "kichererbsen oder grüne erbsen"),
    ],
)
def test_a_line_names_both_pulses(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name
