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
    ],
)
def test_statement_is_read_and_cut_out(text, lines, named):
    rest, traits = split_traces(text)
    assert [line.raw for line in split_label(rest)] == lines
    assert traits == named


@pytest.mark.parametrize(
    "text",
    [
        "Weizenmehl, Buchweizenmehl, Milch",
        "Enthält Weizen, Milch",
        "Reis, enthält keine Spuren von Gluten",
        "Süßstoff, kann bei übermäßigem Verzehr abführend wirken, Milch",
    ],
)
def test_other_text_stays_in_the_list(text):
    assert split_traces(text) == (text, set())


def test_buckwheat_is_not_wheat_and_gluten_is_not_wheat():
    _, buckwheat = split_traces("Kann Spuren von Buchweizen enthalten")
    _, gluten = split_traces("Kann Spuren von glutenhaltigem Getreide enthalten")
    assert trace_traits([], buckwheat) == ["Buckwheat"]
    assert trace_traits(["en:gluten"], gluten) == ["Gluten"]


def test_wheat_brings_gluten_along():
    assert trace_traits([], {"Wheat"}) == ["Gluten", "Wheat"]
    assert trace_traits(["en:wheat"]) == ["Gluten", "Wheat"]


def test_unknown_tags_are_dropped():
    assert trace_traits(["en:something", 3, "de:buchweizen"]) == ["Buckwheat"]
    assert trace_traits(None) == []
