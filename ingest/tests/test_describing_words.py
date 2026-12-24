"""Words that say how a food is are no food of their own, and a beer named by its colour is one."""

from __future__ import annotations

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.structural_role import build_ingredient_signals


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("2 säuerliche, feste Äpfel", "feste äpfel"),
        ("säuerliche, reife kirschen, mehl", "reife kirschen und mehl"),
        ("entrindetes, gewürfeltes Toastbrot", "gewürfeltes toastbrot"),
        ("altbackenes, gewürfeltes Brot", "gewürfeltes brot"),
        ("butter, zimmertemperatur, mehl", "butter und mehl"),
        ("Butter, Zimmertemperatur, Mehl", "butter und mehl"),
        ("butter, raumtemperatur, eier", "butter und ei"),
        ("brot, altbacken, milch", "brot und milch"),
        ("knoblauch, durchgepresst, butter", "knoblauch und butter"),
        ("zwiebeln, geachtelt, speck", "zwiebel und speck"),
        # Without an amount and with a capital the first word looks like a noun.
        ("Säuerliche, feste Äpfel", "feste äpfel"),
        ("Säuerliche, feste Äpfel, geschält", "feste äpfel"),
        ("Säuerliche, feste Äpfel (oder Birnen)", "feste äpfel oder birne"),
        ("Durchwachsener, dünner Speck", "dünner speck"),
        ("Altbackenes, gewürfeltes Brot", "gewürfeltes brot"),
        ("Entrindetes, gewürfeltes Toastbrot", "gewürfeltes toastbrot"),
        ("Knuspriges, frisches Baguette", "frisches baguette"),
        ("Halbfester, milder Käse", "milder käse"),
        ("Streichfähige, weiche Butter", "weiche butter"),
        ("Weiche, milde Butter, laktosefrei", "laktosefrei milde butter"),
        # A word that makes another food of it stays in front too.
        ("Laktosefreie, weiche Butter und Mehl", "laktosefreie weiche butter und mehl"),
        ("Weiche, laktosefreie, milde Butter", "laktosefrei milde butter"),
        ("2 laktosefreie, weiche Butter", "laktosefreie weiche butter"),
        ("vegane, milde butter, mehl", "vegane milde butter und mehl"),
        ("laktosefreie, Lachs, geräuchert", "laktosefreie räucherlachs"),
        ("Glutenfreies, frisches Brot und Butter", "glutenfreies frisches brot und butter"),
        ("Glutenfreie, frische Nudeln oder Reis", "glutenfreie frische nudeln oder reis"),
        ("Alkoholfreies, helles Bier", "alkoholfreies helles bier"),
        ("Zwiebeln, alkoholfreies, helles Bier", "zwiebel und alkoholfreies helles bier"),
        ("Kernlose, grüne Trauben", "grüne trauben"),
        ("Frischgemahlener, schwarzer Pfeffer", "schwarzer pfeffer"),
        ("Reife, rote Tomaten", "rote tomaten"),
        ("2 reife, rote, saftige Tomaten", "saftige tomaten"),
        ("butter, entrindetes, gewürfeltes toastbrot", "butter und gewürfeltes toastbrot"),
        ("Entrindetes, sehr fein gewürfeltes Toastbrot", "sehr fein gewürfeltes toastbrot"),
        ("altbackenes, helles oder dunkles brot", "dunkles brot"),
        # Typed small, the comma rule would name the line after its adjective.
        ("säuerliche, feste äpfel", "feste äpfel"),
        ("reife, eingelegte gurken", "eingelegte gurken"),
        # A second food behind "und" or "oder" stays, and so does the one behind the state.
        ("Säuerliche, feste Äpfel und Butter", "feste äpfel und butter"),
        ("säuerliche, feste äpfel und walnüsse", "feste äpfel und walnuss"),
        ("Säuerliche, feste Äpfel oder Walnüsse", "feste äpfel oder walnuss"),
        ("säuerliche, feste äpfel oder walnüsse", "feste äpfel oder walnuss"),
        ("Säuerliche, feste Äpfel & Butter", "feste äpfel und butter"),
        ("säuerliche, feste äpfel & butter", "feste äpfel und butter"),
        ("Säuerliche, feste Äpfel + 20 g Butter", "feste äpfel und butter"),
        ("säuerliche, feste äpfel sowie butter", "feste äpfel und butter"),
        ("Säuerliche, feste Äpfel und etwas Butter", "feste äpfel und butter"),
        ("Säuerliche, feste Äpfel und Butter, gehackt", "feste äpfel und butter"),
        ("100 g säuerliche, feste Äpfel und Butter", "feste äpfel und butter"),
        ("Säuerliche, feste Äpfel oder Birnen und Butter", "feste äpfel und birne und butter"),
        (
            "Säuerliche, feste Äpfel und Butter (oder Margarine)",
            "feste äpfel und butter und margarine",
        ),
        ("Säuerliche, feste Äpfel, oder Birnen", "feste äpfel oder birne"),
        ("Säuerliche, feste Äpfel, Butter und Käse", "feste äpfel und butter und käse"),
        ("Gewürfeltes, mageres Rindfleisch und Speck", "mageres rindfleisch und speck"),
        ("gewürfeltes, mageres rindfleisch und speck", "mageres rindfleisch und speck"),
        ("Gewürfeltes, mageres Rindfleisch oder Speck", "mageres rindfleisch oder speck"),
        ("gewürfeltes, mageres rindfleisch oder speck", "mageres rindfleisch oder speck"),
        ("Gewürfeltes, mageres Rindfleisch & Speck", "mageres rindfleisch und speck"),
        ("Gewürfeltes, mageres Rindfleisch + 20 g Speck", "mageres rindfleisch und speck"),
        ("gewürfeltes, mageres rindfleisch sowie speck", "mageres rindfleisch und speck"),
        ("Geräucherte, feine Forelle, in Würfeln", "geräucherte feine forelle"),
        ("Reife, rote Tomaten und Zwiebeln", "rote tomaten und zwiebel"),
        ("reife, rote tomaten oder zwiebeln", "rote tomaten oder zwiebel"),
        ("Rote, grüne und gelbe Peperoni und Zwiebeln", "gelbe peperoni und zwiebel"),
        # A choice of two states in front of one food is no opening.
        ("Frische oder getrocknete Tomaten, gehackt", "frische oder getrocknete tomaten"),
        ("getrocknete oder frische tomaten, gehackt", "getrocknete oder frische tomaten"),
        ("Geräucherter oder frischer Lachs, in Würfeln", "geräucherter oder frischer lachs"),
        ("Rote und weisse Zwiebeln und Butter, gehackt", "rote und weisse zwiebeln und butter"),
        # Smoked or dried it is another food, so that word stays with it.
        ("geräucherte, feine forelle", "geräucherte feine forelle"),
        ("2 geräucherte, feine Forellen", "geräucherte feine forellen"),
        ("Getrocknete, reife Tomaten, Salz", "getrocknete reife tomaten und salz"),
        ("ungesalzene, weiche butter", "weiche butter"),
        # Dried tomatoes are an entry of their own, whoever dried them.
        ("tomaten, sonnengetrocknet, mehl", "getrocknete tomaten und mehl"),
        ("Tomaten, sonnengetrocknet", "getrocknete tomaten"),
        ("Rindfleisch, sonnengetrocknet, Salz", "getrocknetes rindfleisch und salz"),
        # "-es" without a noun can be meat.
        ("Gehacktes, Zwiebeln", "gehacktes und zwiebel"),
        ("Aufgeschnittenes, Walnüsse", "aufgeschnittenes und walnuss"),
        ("Aufgeschnittenes, Butter, Mehl", "aufgeschnittenes und butter und mehl"),
        ("Gewürfeltes, Spinat", "gewürfeltes und spinat"),
        ("gewürfeltes, zwiebeln", "gewürfeltes und zwiebel"),
        ("1 Dose Gewürfeltes (400 g), Spinat", "gewürfeltes und spinat"),
        ("Geriebenes, Butter", "geriebenes und butter"),
        ("Reis (oder Aufgeschnittenes)", "reis oder aufgeschnittenes"),
        ("1 kg Gewürfeltes, Salz und Pfeffer", "gewürfeltes und salz und pfeffer"),
        ("gewürfeltes, salz und pfeffer", "gewürfeltes und salz und pfeffer"),
        ("Gewürfeltes, Spinat oder Butter", "gewürfeltes und spinat und butter"),
        ("Geriebenes, etwas Butter", "geriebenes und butter"),
        ("geriebenes, etwas butter", "geriebenes und butter"),
        ("Gewürfeltes, evtl. Rahm", "gewürfeltes und rahm"),
        ("Gewürfeltes, 2 Zwiebeln und Salz", "gewürfeltes und zwiebel und salz"),
        ("gewürfeltes, 2 zwiebeln und salz", "gewürfeltes und zwiebel und salz"),
        (
            "Zwiebeln, Gewürfeltes, Spinat und Butter",
            "zwiebel und gewürfeltes und spinat und butter",
        ),
        # Inside a list a capital marks a noun.
        ("Zwiebeln, Gewürfeltes, frisches Brot", "zwiebel und gewürfeltes und frisches brot"),
        (
            "1 kg Schweineschulter, Dunkles, grobes Salz",
            "schweineschulter und dunkles und grobes salz",
        ),
        ("Reis oder Hirse, oder Gewürfeltes", "reis oder hirse oder gewürfeltes"),
    ],
)
def test_describing_words_are_no_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "word"),
    [
        ("rindfleisch, sonnengetrocknet, salz", "sonnengetrocknet"),
        ("sonnengetrocknete, zarte fische, salz", "sonnengetrocknete"),
        ("gesalzene, feine fische", "gesalzene"),
        ("kleine, feste gurken, eingelegt in essig", "kleine"),
        # No entry of their own as dried tomatoes have one.
        ("kirschtomaten, sonnengetrocknet, mehl", "sonnengetrocknet"),
        ("cocktailtomaten, sonnengetrocknet, mehl", "sonnengetrocknet"),
        ("tomatenmark, sonnengetrocknet, mehl", "sonnengetrocknet"),
        ("tomaten, gehackt, sonnengetrocknet, mehl", "sonnengetrocknet"),
        # What is in it is not said.
        ("gefüllte, frische nudeln", "gefüllte"),
        ("Gefüllte, frische Nudeln", "gefüllte"),
        ("gefüllte, grüne oliven", "gefüllte"),
        ("gemischte, frische pilze", "gemischte"),
        ("gefüllte, grüne oliven, salz", "gefüllte"),
        ("Gefüllte, frische Pasta, Rahm", "gefüllte"),
        ("gemischte, frische pilze, butter", "gemischte"),
        ("Gefüllte, frische Nudeln, oder Reis", "gefüllte"),
        ("Gefüllte, frische Nudeln und Butter", "gefüllte"),
        ("Säuerliche, feste Äpfel und Lachs, geräuchert", "räucherlachs"),
        ("Reis, Gefüllte, frische Nudeln und Rahm", "gefüllte"),
        ("Reis, Gemischte, frische Pilze und Rahm", "gemischte"),
        ("Reis, Gewürzte, feine Bratwurst und Senf", "gewürzte"),
        ("Reis, Gefüllte, Tomaten und Rahm", "gefüllte"),
    ],
)
def test_a_word_for_another_food_never_goes_silently(line: str, word: str) -> None:
    assert word in parse_ingredient(line).name


@pytest.mark.parametrize(
    ("line", "food"),
    [
        ("gesalzene, feine fische", "fische"),
        ("kleine, feste gurken, eingelegt in essig", "gurken"),
        ("Gefüllte, frische Nudeln", "nudeln"),
        ("Gefüllte, frische Pasta, Rahm", "pasta und rahm"),
    ],
)
def test_the_food_stays_next_to_such_a_word(line: str, food: str) -> None:
    assert food in parse_ingredient(line).name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("1 Flasche Helles", "helles bier"),
        ("1 Flasche Helles, Zwiebeln", "helles bier und zwiebel"),
        ("1 flasche helles, zwiebeln", "helles bier und zwiebel"),
        ("Zwiebeln, 1 Flasche Dunkles", "zwiebel und dunkles bier"),
        ("Zwiebeln und 5 dl Helles", "zwiebeln und helles bier"),
        ("3 dl Helles oder Bouillon", "helles bier oder bouillon"),
        ("Helles zum Ablöschen", "helles bier"),
        ("Münchner Helles", "münchner helles bier"),
        ("Brot, 1 Flasche Helles, Butter", "brot und helles bier und butter"),
        ("1 Flasche helles Bier", "helles bier"),
        ("Helles oder Dunkles", "helles bier oder dunkles bier"),
        ("Helles, Gehacktes, Zwiebeln", "helles bier und gehacktes und zwiebel"),
        ("Reis (oder 1 Dose Helles (400 g))", "reis oder helles bier"),
        ("1 Glas Helles, cremiges Mandelmus", "helles bier und cremiges mandelmus"),
        ("1 glas helles, mandelmus", "helles bier und mandelmus"),
        ("1 Flasche helles, Zwiebeln", "helles bier und zwiebel"),
        # Another food or an amount stands between it and the flour or bread.
        ("Mehl, Butter, Helles", "mehl und butter und helles bier"),
        ("Für das Brot: Butter, Helles", "butter und helles bier"),
        ("Brot (vom Vortag), 1 Flasche Dunkles", "brot und dunkles bier"),
        ("Brot, 1 Helles", "brot und helles bier"),
        ("Brot, 1 Flasche kühles Helles", "brot und kühles helles bier"),
        ("Mehl, 1 Flasche Helles", "mehl und helles bier"),
        ("Mehl, 5dl Helles", "mehl und helles bier"),
        ("Mehl, 1 Dose (500 ml) Helles", "mehl und helles bier"),
        ("Mehl, ca. 100 g Butter, Helles", "mehl und butter und helles bier"),
        ("Zwiebeln, 500 g Helles", "zwiebel und helles bier"),
        ("1 Flasche Helles, alkoholfrei", "alkoholfreies helles bier"),
        ("1 flasche helles, alkoholfrei", "flasche alkoholfreies helles bier"),
        ("1 Flasche Helles, gekühlt, alkoholfrei", "alkoholfreies helles bier"),
        ("1 Flasche Helles, ohne Alkohol", "alkoholfreies helles bier"),
        ("Zwiebeln, 5 dl Dunkles, glutenfrei", "zwiebel und glutenfreies dunkles bier"),
        ("1 Flasche Helles, alkoholfrei, Zwiebeln", "alkoholfreies helles bier und zwiebel"),
        # The note is of another food, or leaves the choice.
        ("1 Flasche Helles, Zwiebeln, alkoholfrei", "helles bier und zwiebel"),
        ("1 Flasche Helles, alkoholfrei oder normal", "helles bier"),
        ("1 Flasche Helles, nicht alkoholfrei", "helles bier"),
    ],
)
def test_a_beer_named_by_its_colour_is_a_beer(line: str, name: str) -> None:
    parsed = parse_ingredient(line)
    assert parsed.name == name
    assert parsed.raw == line


@pytest.mark.parametrize(
    "line",
    [
        "Mehl, helles",
        "Mehl, Helles",
        "mehl type 550, helles, salz",
        "Helles, feines Mehl",
        "Helles oder dunkles Mehl",
        "helles, dunkles Brot",
        "Sesammus (helles)",
        "1 Glas helles, cremiges Sesammus",
        "2 EL helles Sesammus",
        "Helles und Dunkles Mehl",
        "Dunkles oder Helles Brot",
        "Helles / Dunkles Mehl",
        "Helles + dunkles Mehl",
        "Helles sowie dunkles Mehl",
        "Helles oder Vollkornmehl",
        "helles, nicht zu grobes mehl",
        "1 Glas helles (ungesalzenes) Mandelmus",
        "Helles (glutenfreies) Mehl",
        "gemüse, helles",
        "kakaopulver, dunkles, zucker",
        "ciabatta, dunkles",
        "Brot, 200 g, Helles",
        "Mehl (Type 550), Helles",
        "Brot (vom Vortag), Dunkles",
        "Mehl (200 g), Helles, Salz",
        "Mehl, Type 550, Helles",
        "Mehl, Type 550 Helles",
        "Mehl, vom Bäcker, Helles",
        "Mehl, vom Bäcker Helles",
        "Mehl, 500 g Helles",
        "Mehl, 500g Helles",
        "Mehl, 1 kg Helles",
        "Mehl, 3 EL Helles",
        "mehl, 500 g helles",
        "Mandelmus, 100 g Helles",
        "Brot, 200 g Dunkles",
        "Brot, ca. 200 g Dunkles, Butter",
        "Brot, 2 Scheiben Dunkles",
        "Brot, 2 dünne Scheiben Dunkles",
        "Brot, einige Scheiben Dunkles",
        "Brot, 500 Gramm Dunkles",
        "Toast, 4 Scheiben Dunkles",
        "Baguette, 1 Stück Helles",
        "Mehl, z. B. Dinkel, Helles",
        "Mehl, Sorte Dinkel, Helles",
        "Mehl, am besten Dinkel, Helles",
        "Mehl, Dinkel, Helles",
        "Kakao, Dunkles",
        "Pumpernickel, Dunkles",
        "Mehl, ca. 200 g, Helles",
        "Mehl, aus Dinkel, Dunkles",
        "Brot (Bio), vom Bäcker, gewürfelt, Dunkles",
        "Mehl mit Körnern Helles",
        "Kakaopulver, Dunkles",
        "Helles- oder Dunkles Mehl",
        "Helles- und Dunkles Mehl",
        "Helles - dunkles Mehl",
        "Helles \u2013 oder dunkles Mehl",
        "1 Glas helles, Mandelmus",
        "1 Glas helles, cremiges Mandelmus",
    ],
)
def test_a_colour_of_another_food_is_no_beer(line: str) -> None:
    assert "bier" not in parse_ingredient(line).name


def test_the_steps_may_name_the_beer_by_its_colour() -> None:
    beer = parse_ingredient("1 Flasche Helles")
    steps = "braten anbraten. helles angiessen. mit helles begiessen."
    signals = build_ingredient_signals(beer, 1, 3, 1500.0, "Schweinebraten", steps)
    assert signals.step_mention_ratio == pytest.approx(2 / 3)
