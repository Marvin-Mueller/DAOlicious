"""Lines that list foods with commas name every food; a note behind the comma stays a note."""

from __future__ import annotations

import itertools
import re
from pathlib import Path

import pytest

from daolicious_ingest import parse_ingredients
from daolicious_ingest.either_or import is_joined, named_foods
from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.structural_role import build_ingredient_signals


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Salz, Pfeffer", "salz und pfeffer"),
        ("Salz,Pfeffer", "salz und pfeffer"),
        ("Salz; Pfeffer", "salz und pfeffer"),
        ("SALZ, PFEFFER", "salz und pfeffer"),
        ("salz, pfeffer", "salz und pfeffer"),
        ("Salz, Pfeffer , nach Bedarf", "salz und pfeffer"),
        ("Salz, schwarzer Pfeffer aus der Mühle", "salz und schwarzer pfeffer"),
        ("Zwiebeln, Tomaten und Gurken", "zwiebel und tomate und gurken"),
        ("zwiebeln, tomaten und gurken", "zwiebel und tomate und gurken"),
        ("Butter, sehr weich, und Zucker", "butter und zucker"),
        ("Salz, Pfeffer, etwas Zucker", "salz und pfeffer und zucker"),
        ("1,5 dl Rahm, Butter", "rahm und butter"),
        ("2 Karotten, 1 Tomate", "karotte und tomate"),
        ("100 g Mehl, 2 EL Butter", "mehl und butter"),
        ("Butter, Mehl für die Form", "butter und mehl"),
        ("Mehl, Zitronen Saft", "mehl und zitronen saft"),
        # Which foods the choice covers is open, so all of them are rated.
        ("Salz, Pfeffer, Thymian oder Rosmarin", "salz und pfeffer und thymian und rosmarin"),
        ("Öl/Butter, Mehl", "öl und butter und mehl"),
        # An unknown food stays visible as a gap.
        ("Butter, Zucker, Hokuspokus", "butter und zucker und hokuspokus"),
        ("rot gefärbte, hart gekochte Eier, Salz", "hart gekochte eier und salz"),
        ("Salz, Pfeffer, Salz", "salz und pfeffer"),
        # Behind meat "Nuss" is the cut, behind anything else a nut.
        ("Schokolade, Nuss", "schokolade und nuss"),
        # What makes a food lactose-free must stay with that food, the others are rated without it.
        ("200 ml Rahm, laktosefrei, Zucker", "laktosefrei rahm und zucker"),
        ("200 ml Rahm (laktosefrei), Zucker", "laktosefrei rahm und zucker"),
        ("Rahm, Laktosefrei, Zucker", "laktosefrei rahm und zucker"),
        ("Zucker, Rahm (laktosefrei)", "zucker und laktosefrei rahm"),
        ("Rahm, Butter, laktosefrei", "rahm und laktosefrei butter"),
        ("Joghurt, vegan, Zucker", "vegan joghurt und zucker"),
        ("laktosefreier Rahm, Zucker", "laktosefreier rahm und zucker"),
        ("Rahm, laktosefreie Milch", "rahm und laktosefreie milch"),
        ("Milch, laktosefreie Milch, Zucker", "laktosefreie milch und zucker"),
        ("Sahne, saure Sahne", "sahne und saure sahne"),
        ("Rahm (laktosefrei) zum Binden, Zucker", "laktosefrei rahm und zucker"),
        ("Milch, laktosefrei und Parmesan", "laktosefrei milch und parmesan"),
        ("Rahm (laktosefrei) oder Butter, Mehl", "laktosefrei rahm und butter und mehl"),
        # A pack or a measure in front of a food takes nothing away from it.
        ("zwiebel, 1 dose thunfisch, salz", "zwiebel und thunfisch und salz"),
        ("1 dose thunfisch, salz", "thunfisch und salz"),
        ("mehl, 1 packung butter, zucker", "mehl und butter und zucker"),
        ("salz, 1 glas milch", "salz und milch"),
        ("butter, 1 zehe knoblauch", "butter und knoblauch"),
        ("mehl, zitronen saft", "mehl und zitronen saft"),
        ("Zwiebel, 1 Dose thunfisch", "zwiebel und thunfisch"),
        # The share says how fat the food is.
        ("Zucker, 35% Rahm, Eier", "zucker und rahm und ei"),
        ("Zucker, 2 dl 35 % Rahm", "zucker und rahm"),
        ("Mehl, 3,5%ige Milch", "mehl und milch"),
        # A part of the egg or a kind of chocolate only behind those.
        ("Mehl, 2 Eigelb", "mehl und eigelb"),
        ("Butter, Vollmilch", "butter und vollmilch"),
        ("Mehl, ein wenig Butter, Eigelb", "mehl und butter und eigelb"),
        ("Butter, für ein Blech, Eigelb, Mehl", "butter und eigelb und mehl"),
        # A bracketed alternative is rated like "Thymian oder Rosmarin" in a list.
        ("Zucchini (oder Tomaten), Zwiebeln", "zucchini und tomate und zwiebel"),
        ("Poulet (oder Thunfisch), Salz", "poulet und thunfisch und salz"),
        ("Peperoni (alternativ Tomate), Zwiebel", "peperoni und tomate und zwiebel"),
        ("Salz, Zucchini (oder Tomaten)", "salz und zucchini und tomate"),
        (
            "Zucchini (oder Tomaten), Poulet (oder Thunfisch), Salz",
            "zucchini und tomate und poulet und thunfisch und salz",
        ),
        (
            "Zucchini (oder Aubergine oder Tomaten), Salz",
            "zucchini und aubergine und tomate und salz",
        ),
        ("Rahm (oder Milch), laktosefrei, Zucker", "laktosefrei rahm und milch und zucker"),
        ("Zucker, oder Tomaten, Mehl", "zucker und tomate und mehl"),
        ("Zucchini (oder mehr), Zwiebeln", "zucchini und zwiebel"),
        ("Erbsen (oder TK), Karotten", "erbse und karotte"),
        # How much of it, or whether at all, takes no food out of the list.
        ("Zucker, ca. 200 g Mehl", "zucker und mehl"),
        ("Zucker, circa 2 EL Butter, Mehl", "zucker und butter und mehl"),
        ("Zucker, evtl. Rahm, Mehl", "zucker und rahm und mehl"),
        ("Zucker, je 1 TL Zimt, Mehl", "zucker und zimt und mehl"),
        ("Zucker, nach Belieben Rahm", "zucker und rahm"),
        ("zwiebel, tomaten geschält, salz", "zwiebel und tomate und salz"),
        ("butter, gehackten knoblauch, salz", "butter und gehackten knoblauch und salz"),
        ("mehl, gewürznelken, salz", "mehl und gewürznelken und salz"),
        ("Zwiebeln, tiefgekühlte Tomaten", "zwiebel und tiefgekühlte tomaten"),
        ("Himbeeren, Glace", "himbeere und glace"),
        # A frozen cut and what the food holds are notes inside a list too.
        ("Lachs, Filet tiefgekühlt, Zitrone", "lachs und zitrone"),
        ("lachs, filet tk, zitrone", "lachs und zitrone"),
        ("Quark, 20 % F.i.Tr., Zucker", "quark und zucker"),
        ("Schokolade, 70 % Cacao, Zucker", "schokolade und zucker"),
        ("Schokolade, mindestens 70 % Kakao, Zucker", "schokolade und zucker"),
        ("Essig, 5 % Säure, Salz", "essig und salz"),
        # A vegan cheese is another food, in whichever order it is said.
        ("Parmesan, laktosefrei, vegan, Salz", "vegan parmesan und salz"),
        ("Parmesan, vegan, laktosefrei, Salz", "vegan parmesan und salz"),
        # An amount behind the food takes nothing away, and only a whole word is an amount word.
        ("Tomaten ca. 500 g, Rahm, Salz", "tomaten ca. 500 g und rahm und salz"),
        ("Zwiebeln, Thunfisch ca. 200 g, Salz", "zwiebel und thunfisch ca. 200 g und salz"),
        ("Tomaten und evtl. Rahm, Salz", "tomate und rahm und salz"),
        ("Tapioca, Zucker, Milch", "tapioca und zucker und milch"),
        ("Jasmin Reis, Salz", "jasmin reis und salz"),
        # What stands first is a food, whatever opens the line.
        ("Für die Sauce: Tomaten, Rahm, Salz", "tomate und rahm und salz"),
        ("Für die Sauce Tomaten, Rahm, Salz", "tomate und rahm und salz"),
        ("Zum Bestreuen: Parmesan, Petersilie, Salz", "parmesan und petersilie und salz"),
        ("Belag: Salami, Mozzarella", "belag: salami und mozzarella"),
        ("Nur Tomaten, Rahm, Salz", "tomate und rahm und salz"),
        ("Bei Bedarf Parmesan, Rahm, Salz", "parmesan und rahm und salz"),
        ("Pro Person 1 Tomate, Rahm, Salz", "tomate und rahm und salz"),
        ("parmesan, Petersilie, Salz", "parmesan und petersilie und salz"),
        ("tomaten, Rahm, Salz", "tomate und rahm und salz"),
        ("Schwein, Zwiebeln, Salz", "schwein und zwiebel und salz"),
        ("Butter und Schwein, Milch", "butter und schwein und milch"),
        ("Tomaten, Rind und Schwein", "tomate und rind und schwein"),
        ("Zwiebeln, Schwein, Salz", "zwiebel und schwein und salz"),
        # "oder" behind the comma reaches to the next "und" and keeps its lactose-free note.
        ("Butter, oder Margarine und Mehl", "butter und margarine und mehl"),
        ("Milch, oder Rahm (laktosefrei), Zucker", "milch und laktosefrei rahm und zucker"),
        ("Peperoni, rot (oder gelb), Zwiebeln", "peperoni und zwiebel"),
        ("Butter (oder geschmolzen), Mehl", "butter und mehl"),
        ("Zucchini (oder tomaten), Zwiebeln", "zucchini und tomate und zwiebel"),
        ("Rindfleisch, mindestens 3 Wochen gereift, Salz", "rindfleisch und salz"),
        ("Butter, ca. 20 Grad, Zucker", "butter und zucker"),
        ("Plätzli, vom Kalb, Nuss, Salz", "plätzli und salz"),
        ("Kichererbsen, Abtropfgewicht 240 g, Salz", "kichererbse und salz"),
        ("Karotten, TK-Erbsen", "karotte und tk-erbsen"),
        # A food in small letters is no adjective, whatever its ending and also when it is unknown.
        ("sauerkraut, zwiebeln, salz", "sauerkraut und zwiebel und salz"),
        ("sauerkraut, Zwiebeln, Salz", "sauerkraut und zwiebel und salz"),
        ("sauerkraut und zwiebeln, salz", "sauerkraut und zwiebel und salz"),
        ("tomatenpüree, zwiebeln, salz", "tomatenpüree und zwiebel und salz"),
        ("champagner, zucker, eier", "champagner und zucker und ei"),
        ("hummer, zwiebeln, salz", "hummer und zwiebel und salz"),
        ("meeresfrüchte, reis, zwiebeln", "meeresfrüchte und reis und zwiebel"),
        ("weizen, zucker, salz", "weizen und zucker und salz"),
        ("gerste, zwiebeln, salz", "gerste und zwiebel und salz"),
        ("vermut, butter, salz", "vermut und butter und salz"),
        ("schnecken, butter, knoblauch", "schnecken und butter und knoblauch"),
        ("geräuchertes, zwiebeln, salz", "geräuchertes und zwiebel und salz"),
        ("zwiebeln, sauerkraut, salz", "zwiebel und sauerkraut und salz"),
        ("zwiebeln, leber, salz", "zwiebel und leber und salz"),
        ("butter, zerlassen, mehl", "butter und mehl"),
        ("zwiebeln, fein gehackt, salz", "zwiebel und salz"),
        ("zitrone, saft davon, zucker", "zitrone und zucker"),
        # An alternative keeps its food behind the word that opens it.
        ("Zucchini (oder ca. 200 g Tomaten), Zwiebeln", "zucchini und tomate und zwiebel"),
        ("Zucchini (oder evtl. Tomaten), Zwiebeln", "zucchini und tomate und zwiebel"),
        ("Zucchini (oder z. B. Tomaten), Zwiebeln", "zucchini und tomate und zwiebel"),
        ("Zucchini (oder sauerkraut), Zwiebeln", "zucchini und sauerkraut und zwiebel"),
        ("Butter (oder ca. 50 g Margarine), Mehl", "butter und margarine und mehl"),
        ("Öl, oder evtl. Rahm, Salz", "öl und rahm und salz"),
        ("Rindfleisch, oder Lamm, Zwiebeln", "rindfleisch und lamm und zwiebel"),
        ("Gehacktes, Rind, Zwiebeln", "gehacktes und zwiebel"),
        # A purpose or a state in front is no food.
        ("Für die Form, Butter, Mehl", "butter und mehl"),
        ("Für die Springform, Butter, Mehl", "butter und mehl"),
        ("Zum Garnieren, Petersilie, Tomaten", "petersilie und tomate"),
        ("Erbsen frisch oder TK, Butter", "erbsen frisch und butter"),
        ("100 g grob gehackte, geröstete Haselnüsse, Zucker", "geröstete haselnüsse und zucker"),
        ("Für die Sauce: ca. 200 g Tomaten, Rahm", "tomate und rahm"),
        ("Für die Sauce: frische, reife Tomaten, Rahm", "reife tomaten und rahm"),
        ("Mehl, Zartbitter, Zucker", "mehl und zartbitter und zucker"),
    ],
)
def test_every_listed_food_is_named(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Zwiebeln, geschält und fein gehackt", "zwiebel"),
        ("zwiebeln, geschält und fein gehackt", "zwiebel"),
        ("butter, gesalzen", "butter"),
        ("limetten, saft", "limetten"),
        ("peperoncino, kerne entfernt", "peperoncino"),
        ("Zitrone, Saft und abgeriebene Schale", "zitrone"),
        ("Zitrone, abgeriebene Schale und 2 EL Saft", "zitrone"),
        ("Peperoncino, Kerne entfernt", "peperoncino"),
        ("3 Eier, Eiweiss und Eigelb getrennt", "ei"),
        ("Eier, Grösse M", "ei"),
        ("Eier, ", "ei"),
        ("Lachs, Filet", "lachs"),
        ("Erbsen, TK", "erbse"),
        ("Hackfleisch, vom Rind", "hackfleisch"),
        ("Hackfleisch, Rind und Schwein", "hackfleisch"),
        ("Kartoffeln, Sorte Hörnchen", "kartoffel"),
        ("Birnen, z. B. Forelle", "birne"),
        ("Joghurt, ohne Zucker", "joghurt"),
        ("Kuchen ohne Ei, mit Butter oder Margarine", "kuchen ohne ei"),
        ("Butter, Zimmertemperatur", "butter"),
        ("Butter oder Margarine, weich", "butter oder margarine"),
        ("Milch, laktosefreie Milch", "milch"),
        ("Rahm (laktosefrei)", "rahm"),
        ("Weissbrot, Rinde entfernt", "weissbrot"),
        ("Thunfisch, Dose im eigenen Saft", "thunfisch"),
        ("Paprika, Schote rot", "paprika"),
        ("Butter, Flocken", "butter"),
        ("Butter und Mehl, Form", "butter und mehl"),
        ("Pfeffer, Mühle", "pfeffer"),
        ("Kalbsschnitzel, Nuss", "kalbsschnitzel"),
        ("Schokolade, 70 % Kakao", "schokolade"),
        ("Schokolade, 70% Kakao", "schokolade"),
        ("Rahm, 35 % Fett", "rahm"),
        ("Rahm, 35%", "rahm"),
        ("Schokolade, Vollmilch", "schokolade"),
        ("thunfisch, dose, saft abgegossen", "thunfisch"),
        ("tomaten, dose gehackt", "tomate"),
        # What makes a food lactose-free makes no list of a choice.
        ("200 ml Milch (laktosefrei) oder Haferdrink", "milch oder haferdrink"),
        ("100 g Butter (laktosefrei) oder Margarine", "butter oder margarine"),
        ("Milch, laktosefrei oder Haferdrink", "milch"),
        # Nor does a bracketed alternative.
        ("Petersilie (oder Koriander), gehackt", "petersilie oder koriander"),
        ("Rahm (oder Milch), geschlagen", "rahm oder milch"),
        ("Butter, oder Margarine", "butter oder margarine"),
        ("Butter, weich, alternativ Margarine", "butter oder margarine"),
        ("Butter, oder mehr", "butter"),
        ("Tomaten, tiefgekühlt", "tomate"),
        ("Eier, ca. 10 Minuten gekocht", "ei"),
        ("Freilandeier, Eiweiss", "freilandeier"),
        ("Couverture, Vollmilch", "couverture"),
        ("butter, flüssig", "butter"),
        ("Butter, geschmolzen, oder weich", "butter"),
        ("Zitrone, Saft, oder Schale", "zitrone"),
        ("Zwiebeln, gewürfelt, oder in Ringe geschnitten", "zwiebel"),
        ("Butter, oder Margarine (vegan)", "butter oder margarine"),
        ("Erbsen, TK-Ware", "erbse"),
        ("Erbsen, Tiefkühlware", "erbse"),
        ("spinat, tiefgekühlter", "spinat"),
        ("Hackfleisch, oder Schwein", "hackfleisch oder schwein"),
        ("Entrecôte, Rind", "entrecôte"),
        ("Schokolade, Zartbitter", "schokolade"),
        ("Stilton (Käse; z. B. Blauer), zerbröckelt siehe «Gewusst warum»)", "stilton"),
    ],
)
def test_a_note_behind_the_comma_names_no_food(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


_GOLDEN = Path(__file__).parents[2] / "tests/DAOlicious.Knowledge.Tests/Golden/traits-golden.txt"
# Where a food may stand in a line with commas. "z. B." is left out: it opens a note.
_WORDINGS = """
    {f}, Rahm, Salz|{f} ca. 200 g, Butter|{f} max. 50 g, Butter|{f} (oder mehr), Butter
    {f}, oder mehr, Butter|{f}, oder weich, Butter|{f}, gehackt, Butter|{f}, TK-Ware, Butter
    {f}, mindestens 3 Wochen gereift, Butter|sehr reife {f}, Butter
    sehr reife, frische {f}, Butter|{f} aus der Dose, Butter|1 Dose {f}, Butter
    100 g {f}, 2 EL Butter|{f} und evtl. Butter, Salz|Für die Sauce: {f}, Butter
    Für die Sauce {f}, Butter|Zum Bestreuen: {f}, Butter|Belag: {f}, Butter|Nur {f}, Butter
    Bei Bedarf {f}, Butter|Pro Person 1 {f}, Butter|mit {f}, Butter|Optional: {f}, Mehl
    {f} (oder Milch), Butter|Butter (oder {f}), Milch|Butter oder {f}, Milch|Butter/{f}, Milch
    Butter und {f}, Milch|Butter und evtl. {f}, Milch|Zucker, {f}, oder Butter und Mehl
    Zucker, Butter, oder {f} und Mehl|Mehl, oder Butter und {f}|Zucker, {f} ca. 200 g, Mehl
    Zucker, ca. 200 g {f}, Mehl|Zucker, evtl. {f} und Mehl|Zucker, Butter und optional {f}
    Zucker, 35% {f}, Mehl|Zucker, {f} zum Bestreuen, Mehl|Zucker, {f}; Butter|Tapioca, {f}, Mehl
    {f}: gehackt, Mehl|{f} (laktosefrei), Butter|{f}, laktosefrei, Butter
    laktosefrei, {f}, Butter|{f}, vegan, Butter|{f}, zwiebeln, Butter|Zwiebeln, {f}, Butter
    Butter (oder ca. 200 g {f}), Milch|Butter, oder evtl. {f}, Milch|Butter (oder mit {f}), Milch
    Butter (oder z. B. {f}), Milch|Butter (oder auch etwas {f}), Milch
    Für die Sauce: ca. 200 g {f}, Butter|Für die Form, {f}, Butter
"""
# The second row has no department, and in small letters some of it looks like an adjective.
_FOODS = """
    Tomate Rahm Parmesan Thunfisch Rotwein Ei Schwein
    Sauerkraut Tomatenpüree Champagner Hummer Weizen Gerste Vermut Zervelat
"""


def test_no_wording_loses_a_food() -> None:
    wordings = [w.strip() for line in _WORDINGS.strip().splitlines() for w in line.split("|")]
    foods = _FOODS.split()
    lines = [w.format(f=f) for w, f in itertools.product(wordings, foods)]
    lost = [
        line
        for line, (_, food) in zip(lines, itertools.product(wordings, foods), strict=True)
        for text in (line, line.lower())
        if food.lower() not in re.findall(r"\w+", parse_ingredient(text).name)
    ]
    assert not lost


def test_a_list_keeps_every_food_the_line_had_without_it(monkeypatch: pytest.MonkeyPatch) -> None:
    golden = _GOLDEN.read_text(encoding="utf-8").splitlines()
    written = [g.split("=>")[0].strip() for g in golden if "," in g and not g.startswith("#")]
    lines = [*written, *(line.lower() for line in written)]
    listed = {line: parse_ingredient(line).name for line in lines}
    monkeypatch.setattr(parse_ingredients, "listed_foods", lambda *_: None)
    lost = [
        line
        for line, name in listed.items()
        if not all(
            # A list writes the pickled gherkin out and leaves the amounts away.
            food.replace("essiggurke", "eingelegte gurken").lstrip("0123456789 ")
            in name.replace("essiggurke", "eingelegte gurken")
            for food in named_foods(parse_ingredient(line).name)
        )
    ]
    assert lines and not lost


@pytest.mark.parametrize(
    ("name", "foods"),
    [
        ("tomate oder peperoni", ["tomate", "peperoni"]),
        ("zwiebel und tomate & gurken", ["zwiebel", "tomate", "gurken"]),
        ("salz- und pfeffermischung", ["salz- und pfeffermischung"]),
        ("", []),
    ],
)
def test_named_foods(name: str, foods: list[str]) -> None:
    assert named_foods(name) == foods


def test_a_listed_food_counts_for_the_role_of_its_line() -> None:
    line = parse_ingredient("Zwiebeln, Tomaten und Gurken")
    signals = build_ingredient_signals(
        line, 0, 2, 100.0, "Tomatensalat", "tomaten schneiden. salat mischen.", [line.name, "öl"]
    )
    assert signals.in_title
    assert signals.step_mention_ratio == pytest.approx(0.5)


@pytest.mark.parametrize(
    ("name", "joined"),
    [
        ("tomate und zwiebel", True),
        ("tomate oder zwiebel", False),
        ("salz- und pfeffermischung", False),
        ("tomate", False),
        ("", False),
    ],
)
def test_is_joined(name: str, joined: bool) -> None:
    assert is_joined(name) is joined


def test_a_food_of_a_joined_line_keeps_its_word_from_other_lines() -> None:
    line = parse_ingredient("Frühlingszwiebeln")
    signals = build_ingredient_signals(
        line, 0, 2, 100.0, "Salat", "zwiebel schneiden.", [line.name, "zwiebel und salz"]
    )
    assert signals.step_mention_ratio == 0.0


@pytest.mark.parametrize("words", ["Gurken und ", "kleine und ", "1 Zwiebel & ", "1 "])
def test_many_foods_in_front_of_the_pickling_stay_fast(words: str) -> None:
    assert parse_ingredient(f"{words * 200}Zwiebeln, eingelegt in Essig").name


def test_many_notes_stay_fast() -> None:
    # Reading them must not double with every note: this line would never end.
    assert parse_ingredient("2 Gurken, gehackt" + ", gut gekühlt" * 40).name == "gurken"


@pytest.mark.parametrize("word", ["kurz ", "Milch oder ", "Milch kalt ", "Milch warm ", "gut "])
def test_a_repeated_word_behind_the_water_stays_fast(word: str) -> None:
    line = f"2 Zwiebeln, eingelegt in Wasser {word * 200}xyz"
    assert parse_ingredient(line).name.startswith("eingelegte zwiebeln")
