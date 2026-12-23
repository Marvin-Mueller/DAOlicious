"""The "may contain" statement of a label: which traits it names and what stays in the list."""

import pytest

from daolicious_ingest.label_traces import split_traces, trace_traits
from daolicious_ingest.products import split_label


@pytest.mark.parametrize(
    ("text", "lines", "named"),
    [
        (
            "Maismehl, Salz. Kann Spuren von Sesam, Buchweizen und Soja enthalten",
            ["Maismehl", "Salz"],
            {"Sesame", "Buckwheat", "Soy"},
        ),
        ("Reis, Salz (kann _Weizen_ enthalten), Zucker", ["Reis", "Salz", "Zucker"], {"Wheat"}),
        (
            "Mais. Allergiehinweis: Kann enthalten: Nüsse, Dinkel, Ei. Kühl lagern.",
            ["Mais", "Kühl lagern"],
            {"TreeNuts", "Wheat", "Egg"},
        ),
        (
            "Reis. Dieses Produkt kann Spuren von Schalenfrüchten (z. B. Mandeln) und "
            "Tintenfisch enthalten, Zucker",
            ["Reis", "Zucker"],
            {"TreeNuts", "Molluscs"},
        ),
        ("Reis. Spuren von Buchweizen möglich.", ["Reis"], {"Buckwheat"}),
        ("Reis. Enthält möglicherweise Erdnüsse.", ["Reis"], {"Peanut"}),
        ("Reis. Kann Spuren von Weizen, Milch", ["Reis"], {"Wheat", "Milk"}),
        ("Reis. KANN SPUREN VON PINIENKERNEN ENTHALTEN", ["Reis"], {"PineNuts"}),
        (
            "Kann Spuren von Erbsen, Kichererbsen, Linsen, Bohnen und Bockshornklee enthalten",
            [],
            {"Pea", "Chickpea", "Lentil", "Bean", "Fenugreek"},
        ),
        ("Reis. Kann Spuren von Kichererbsen enthalten", ["Reis"], {"Chickpea"}),
        ("Reis. Kann Spuren von Kicher-Erbsen enthalten", ["Reis"], {"Chickpea"}),
        ("Reis. Kann Spuren von Kicher Erbsen enthalten", ["Reis"], {"Chickpea"}),
        (
            "Reis. Kann Spuren von Kicher-Erbsen und Erbsen enthalten",
            ["Reis"],
            {"Chickpea", "Pea"},
        ),
        ("Reis. Kann Spuren von Mungbohnen enthalten", ["Reis"], {"Bean"}),
        ("Reis. Kann Spuren von Mungobohnen enthalten", ["Reis"], {"Bean"}),
        ("Reis. Kann Spuren von grünen Bohnen enthalten", ["Reis"], {"Bean"}),
        ("Reis. Kann Spuren von Sojabohnen enthalten", ["Reis"], {"Soy"}),
        ("Reis. Kann Spuren von Soja-Bohnen enthalten", ["Reis"], {"Soy"}),
        ("Reis. Kann Spuren von Hülsenfrüchten enthalten", ["Reis"], {"Legumes"}),
        ("Reis. Kann Spuren von Buschbohnen enthalten", ["Reis"], {"Bean"}),
        ("Reis. Kann Spuren von Berglinsen enthalten", ["Reis"], {"Lentil"}),
        ("Reis. Können Spuren von Nüssen enthalten", ["Reis"], {"TreeNuts"}),
        ("Reis. Kann Spuren enthalten von: Milch, Soja.", ["Reis"], {"Milk", "Soy"}),
        ("Reis. Spuren von Senf können nicht ausgeschlossen werden.", ["Reis"], {"Mustard"}),
        (
            "Reis. Kann Spuren von Ei, Milch u. Nüssen enthalten",
            ["Reis"],
            {"Egg", "Milk", "TreeNuts"},
        ),
        ("Reis. Kann Spuren von Hasel- und Erdnüssen enthalten", ["Reis"], {"TreeNuts", "Peanut"}),
        ("Reis. Enthält evtl. Spuren von Nüssen", ["Reis"], {"TreeNuts"}),
        ("Reis. Kann Spuren von Eiprodukten enthalten", ["Reis"], {"Egg"}),
        ("Reis. Kann Spuren von Vollei, Eipulver enthalten", ["Reis"], {"Egg"}),
        ("Reis. Kann Spuren von Schalentieren enthalten", ["Reis"], {"Crustaceans", "Molluscs"}),
        (
            "Reis. Kann Spuren von Weizen und anderen glutenhaltigen Getreidesorten enthalten",
            ["Reis"],
            {"Wheat", "Gluten", "Open"},
        ),
    ],
)
def test_statement_is_read_and_cut_out(text, lines, named):
    rest, traits = split_traces(text)
    assert [line.raw for line in split_label(rest)] == lines
    assert traits == named


@pytest.mark.parametrize(
    ("text", "lines", "named"),
    [
        (
            "Reis, Kartoffeln, Pflanzenöl, kann Spuren von Nüssen beinhalten, Weizenmehl",
            ["Reis", "Kartoffeln", "Pflanzenöl", "Weizenmehl"],
            {"TreeNuts"},
        ),
        (
            "Reismehl, Spuren von Nüssen möglich, Weizenmehl, Zucker",
            ["Reismehl", "Weizenmehl", "Zucker"],
            {"TreeNuts"},
        ),
        (
            "Reismehl, Süßungsmittel, kann bei übermäßigem Verzehr abführend wirken, "
            "Weizenmehl, Milchpulver, kann Spuren von Soja enthalten.",
            [
                "Reismehl",
                "Süßungsmittel",
                "kann bei übermäßigem Verzehr abführend wirken",
                "Weizenmehl",
                "Milchpulver",
            ],
            {"Soy"},
        ),
        # No verb and an ingredient in the list: only what stands right behind "Spuren von".
        (
            "Reis, kann Spuren von Nüssen, Milch, Zucker",
            ["Reis", "Milch", "Zucker"],
            {"TreeNuts"},
        ),
        ("Reis, Spuren von Nüssen, Weizenmehl", ["Reis", "Weizenmehl"], {"TreeNuts"}),
        # Pulses are main ingredients too, so without a verb they stay contained.
        (
            "Reis, Spuren von Sellerie, Linsen, Erbsen, Bohnen",
            ["Reis", "Linsen", "Erbsen", "Bohnen"],
            {"Celery"},
        ),
        # "Hülsenfrüchte" is an allergen word, not a main ingredient: the list goes on behind it.
        (
            "Reis. Enthält Spuren von Hülsenfrüchten, Milch, Nüssen.",
            ["Reis"],
            {"Legumes", "Milk", "TreeNuts"},
        ),
        (
            "Reis, Spuren von Milch, Hülsenfrüchten, Soja",
            ["Reis"],
            {"Milk", "Legumes", "Soy"},
        ),
        ("Reis, kann Spuren von Nüssen (enthält Milch)", ["Reis", "enthält Milch"], {"TreeNuts"}),
        (
            "Reis, kann Spuren von Nüssen, Weizenmehl, Spuren von Soja möglich",
            ["Reis", "Weizenmehl"],
            {"TreeNuts", "Soy"},
        ),
    ],
)
def test_what_follows_a_statement_stays_contained(text, lines, named):
    rest, traits = split_traces(text)
    assert [line.raw for line in split_label(rest)] == lines
    assert traits == named


@pytest.mark.parametrize(
    ("word", "traits"),
    [
        ("Kicher- erbsen", {"Chickpea"}),
        ("Kicher-\nerbsen", {"Chickpea"}),
        ("Kicher  Erbsen", {"Chickpea"}),
        ("Kicher\u2013Erbsen", {"Chickpea"}),
        ("Kicher\u00aderbsen", {"Chickpea"}),
        ("Ki- chererbsen", {"Chickpea"}),
        ("Kichererb- sen", {"Chickpea"}),
        ("Kicherbsen", {"Chickpea"}),
        ("Chichererbsen", {"Chickpea"}),
        ("Kicher- erbsen und Erbsen", {"Chickpea", "Pea"}),
        ("Erbsen, Kicher- erbsen", {"Chickpea", "Pea"}),
        ("Soja- bohnen", {"Soy"}),
        ("Soja-\nbohnen", {"Soy"}),
        ("Soja\u2013Bohnen", {"Soy"}),
        ("Soja- bohnen und Bohnen", {"Soy", "Bean"}),
        ("Soja - Bohnen", {"Soy", "Bean"}),
        ("Kidney- bohnen", {"Bean"}),
        ("Senf und Kaffee- bohnen", {"Mustard"}),
        ("Senf und Bohnen- kraut", {"Mustard"}),
    ],
)
def test_a_pulse_written_in_two_parts_is_one_word(word, traits):
    _, named = split_traces(f"Reis. Kann Spuren von {word} enthalten")
    assert named == traits


def test_soybeans_in_two_parts_are_a_plain_allergen_name():
    rest, named = split_traces("Reis, Spuren von Milch, Soja- bohnen, Nüssen")
    assert [line.raw for line in split_label(rest)] == ["Reis"]
    assert named == {"Milk", "Soy", "TreeNuts"}


def test_an_unknown_part_of_a_statement_stays_a_line():
    rest, traits = split_traces("Reis. Kann Spuren von Milch, Kürbiskernen und Soja enthalten")
    assert [line.raw for line in split_label(rest)] == ["Reis", "Kürbiskernen"]
    assert traits == {"Milk", "Soy"}


@pytest.mark.parametrize(
    "text",
    [
        "Reis. Kann Spuren von Lauch enthalten",
        "Reis. Kann Spuren von Bohnenkraut enthalten",
        "Reis. Kann Spuren von Bohnenkaffee enthalten",
        "Reis. Kann Spuren von Kaffee-Bohnen enthalten",
        "Reis, Salz mit Spuren von Jod",
        "Ohne Spuren von Gluten, Milch",
        "Reis, frei von Spuren von Weizen",
        "Reis. Kann keine Spuren von Weizen enthalten",
        "Reis. Kann Weizen, Zucker enthalten",
        "Weizenmehl, Buchweizenmehl, Milch",
        "Enthält Weizen, Milch",
        "Reis, enthält keine Spuren von Gluten",
        "Süßstoff, kann bei übermäßigem Verzehr abführend wirken, Milch",
    ],
)
def test_other_text_stays_in_the_list(text):
    assert split_traces(text) == (text, set())


@pytest.mark.parametrize(
    ("text", "lines", "named"),
    [
        (
            "Reis, Salz. Hergestellt in einem Betrieb, der auch Nüsse und Sesam verarbeitet.",
            ["Reis", "Salz"],
            {"TreeNuts", "Sesame"},
        ),
        (
            "Reis. Wird in einem Betrieb hergestellt, in dem auch Milch, Ei und Weizen "
            "verarbeitet werden. Kühl lagern.",
            ["Reis", "Kühl lagern"],
            {"Milk", "Egg", "Wheat"},
        ),
        (
            "Reis. In unserem Betrieb werden auch Erdnüsse und Soja verarbeitet.",
            ["Reis"],
            {"Peanut", "Soy"},
        ),
        (
            "Reis. Dieses Produkt wurde auf einer Anlage abgefüllt, auf der auch Senf "
            "abgefüllt wird.",
            ["Reis"],
            {"Mustard"},
        ),
        (
            "Reis. In einem Werk, das Sellerie verarbeitet, hergestellt, Salz",
            ["Reis", "Salz"],
            {"Celery"},
        ),
        # What follows the note is contained again.
        (
            "Reis (verpackt in einem Betrieb, der auch Nüsse verarbeitet), Weizenmehl, Milch",
            ["Reis", "Weizenmehl", "Milch"],
            {"TreeNuts"},
        ),
        (
            "Reis. Hergestellt in einem Betrieb, der auch Nüsse verarbeitet, hergestellt aus Milch",
            ["Reis", "hergestellt aus Milch"],
            {"TreeNuts"},
        ),
        (
            "Reis. Hergestellt in einem Betrieb, der auch Nüsse verarbeitet. "
            "Kann Spuren von Soja enthalten.",
            ["Reis"],
            {"TreeNuts", "Soy"},
        ),
        (
            "Reis. Kann Spuren von Soja enthalten, da in einem Betrieb hergestellt, "
            "der auch Nüsse verarbeitet.",
            ["Reis"],
            {"TreeNuts", "Soy"},
        ),
        (
            "Reis. Hergestellt in einem Betrieb, der auch Milch und Kürbiskerne verarbeitet",
            ["Reis", "Kürbiskerne"],
            {"Milk"},
        ),
    ],
)
def test_a_factory_note_names_traces(text, lines, named):
    rest, traits = split_traces(text)
    assert [line.raw for line in split_label(rest)] == lines
    assert traits == named


@pytest.mark.parametrize(
    "text",
    [
        # No verb: where the note ends is unclear.
        "Reis, hergestellt in einem Betrieb, der auch Nüsse, Weizenmehl, Zucker",
        "Reis, hergestellt in einem Betrieb, der auch Nüsse, Mehl, Milch, hergestellt in Bern",
        "Reis. Hergestellt in einem Betrieb, der keine Nüsse verarbeitet",
        "Reis. Hergestellt in einem Betrieb, der nur glutenfreie Produkte verarbeitet",
        "Reis. Hergestellt in einem Betrieb, in dem milchfreie Produkte verarbeitet werden",
        "Reis. Hergestellt in einem Betrieb in Bern, Milch, Weizenmehl",
        "Milch, in der Schweiz verarbeitet, Weizenmehl",
    ],
)
def test_other_words_about_the_factory_stay_in_the_list(text):
    assert split_traces(text) == (text, set())


def test_buckwheat_is_not_wheat_and_gluten_is_not_wheat():
    _, buckwheat = split_traces("Kann Spuren von Buchweizen enthalten")
    _, gluten = split_traces("Kann Spuren von glutenhaltigem Getreide enthalten")
    assert trace_traits([], buckwheat) == ["Buckwheat"]
    assert trace_traits(["en:gluten"], gluten) == ["Gluten"]


@pytest.mark.parametrize(
    ("statement", "traits"),
    [
        ("Kann Spuren von Roggen enthalten", ["Gluten", "Rye"]),
        ("Kann Spuren von Gerste, Hafer und Milch enthalten", ["Barley", "Gluten", "Milk", "Oats"]),
        ("Hergestellt in einem Betrieb, der auch Hafer verarbeitet", ["Gluten", "Oats"]),
        (
            "Kann Spuren von glutenhaltigem Getreide (Roggen, Gerste und Hafer) enthalten",
            ["Barley", "Gluten", "Oats", "Rye"],
        ),
        ("Kann Spuren von Roggen und Weizen enthalten", ["Gluten", "Rye", "Wheat"]),
        # A cross of wheat and rye.
        ("Kann Spuren von Triticale enthalten", ["Gluten", "Rye", "Wheat"]),
        # The statement leaves open which grains it means, so the gluten can be wheat.
        ("Kann Spuren von Roggen und Gluten enthalten", ["Gluten", "Open", "Rye"]),
        (
            "Kann Spuren von Roggen und anderem Getreide enthalten",
            ["Gluten", "Open", "Rye"],
        ),
        (
            "Kann Spuren von Weizen und anderem Getreide enthalten",
            ["Gluten", "Open", "Wheat"],
        ),
        (
            "Kann Spuren von Roggen und anderen Allergenen enthalten",
            ["Gluten", "Open", "Rye"],
        ),
        (
            "Kann Spuren von glutenhaltigem Getreide (z. B. Roggen) enthalten",
            ["Gluten", "Open", "Rye"],
        ),
        (
            "Kann Spuren von glutenhaltigem Getreide (Roggen, Gerste usw.) enthalten",
            ["Gluten", "Open", "Rye"],
        ),
        ("Kann Spuren von glutenhaltigem Getreide wie Hafer enthalten", ["Gluten"]),
        (
            "Kann Spuren von Roggen enthalten. "
            "Hergestellt in einem Betrieb, der auch Gluten verarbeitet",
            ["Gluten", "Open", "Rye"],
        ),
    ],
)
def test_a_named_grain_goes_along_unless_more_can_be_meant(statement, traits):
    rest, named = split_traces(f"Reis. {statement}.")
    assert [line.raw for line in split_label(rest)] == ["Reis"]
    # Open Food Facts files every one of these grains under its gluten tag.
    assert trace_traits(["en:gluten"], named) == traits


def test_a_gluten_tag_alone_names_no_grain():
    assert trace_traits(["en:gluten"]) == ["Gluten"]


def test_wheat_brings_gluten_along():
    assert trace_traits([], {"Wheat"}) == ["Gluten", "Wheat"]
    assert trace_traits(["en:wheat"]) == ["Gluten", "Wheat"]


def test_rye_brings_gluten_along_and_next_to_a_gluten_tag_leaves_the_grain_open():
    assert trace_traits(["en:rye"]) == ["Gluten", "Rye"]
    assert trace_traits(["en:gluten", "de:roggen"]) == ["Gluten", "Open", "Rye"]
    assert trace_traits(["en:gluten", "de:roggen"], {"Gluten", "Rye"}) == ["Gluten", "Rye"]


def test_wheat_next_to_a_gluten_tag_leaves_the_grain_open_unless_it_is_printed():
    assert trace_traits(["en:gluten", "en:wheat"]) == ["Gluten", "Open", "Wheat"]
    assert trace_traits(["en:gluten", "en:wheat"], {"Wheat"}) == ["Gluten", "Wheat"]


def test_filled_dumplings_are_no_rye():
    assert split_traces("Reis. Kann Spuren von Piroggen enthalten.")[1] == set()


def test_unknown_tags_are_dropped():
    assert trace_traits(["en:something", 3, "de:buchweizen"]) == ["Buckwheat"]
    assert trace_traits(None) == []
