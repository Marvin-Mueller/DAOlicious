"""Head words and compound parts name a line in the title and the steps.

Golden roles from the second accuracy audit (docs/knowledge-base/accuracy-audits.md): a
recipe says "die Bouillon" for ``gemüsebouillon``, "Crevettensuppe" for ``riesencrevetten``,
"Lachsbrötchen" for ``geräucherter lachs`` and "Plätzli" for ``schweinsplätzli``. The recipe
texts below are written for this test.
"""

from __future__ import annotations

from typing import Any

import pytest

from daolicious_ingest.name_mentions import head_parts, head_word, mention_words, names_line
from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.structural_role import ingredient_matches_title


def _roles(title: str, lines: list[str], steps: list[str]) -> dict[str, str]:
    built: dict[str, Any] = build_recipe_dict(
        "https://example.org/test",
        "test",
        {"title": title, "ingredients": lines, "instructions": steps, "servings": 4},
    )
    return {line["canonical_name"]: line["role"] for line in built["ingredients"]}


class TestMentionWords:
    def test_name_last_word_and_umlaut_plural(self) -> None:
        assert mention_words("apfel") == ["apfel", "äpfel"]
        assert "lachs" in mention_words("geräucherter lachs")

    def test_compound_parts_only_on_request(self) -> None:
        assert "bouillon" not in mention_words("gemüsebouillon")
        assert "bouillon" in mention_words("gemüsebouillon", compound_parts=True)

    def test_empty_name_has_no_words(self) -> None:
        assert mention_words("") == []
        assert head_parts("  ", []) == []


class TestHeadParts:
    def test_trailing_compound_parts_of_five_letters_or_more(self) -> None:
        parts = head_parts("schweinsplätzli", [])
        assert "plätzli" in parts
        assert "schweinsplätzli" not in parts  # callers already match the full name
        assert all(len(p) >= 5 for p in parts)

    def test_short_parts_never_count(self) -> None:
        assert "saft" not in head_parts("zitronensaft", [])
        assert "wein" not in head_parts("rotwein", [])

    @pytest.mark.parametrize(
        ("name", "other", "part"),
        [
            ("frühlingszwiebel", "zwiebel", "zwiebel"),
            ("erdnussbutter", "butter", "butter"),
            ("gemüsebouillon", "hühnerbouillon", "bouillon"),
            ("kirschtomate", "tomaten", "tomate"),
        ],
    )
    def test_a_part_that_names_another_line_is_dropped(
        self, name: str, other: str, part: str
    ) -> None:
        assert part in head_parts(name, [])
        assert part not in head_parts(name, [name, other])

    @pytest.mark.parametrize(
        ("name", "part"),
        [
            ("speckwürfel", "würfel"),
            ("brotscheiben", "scheiben"),
            ("zitronenschale", "schale"),
            ("zitronenschale", "schäle"),
            ("backpulver", "pulver"),
            ("paprikastreifen", "streifen"),
            ("haferflocken", "flocken"),
        ],
    )
    def test_form_and_cut_words_never_count(self, name: str, part: str) -> None:
        assert part not in head_parts(name, [])

    def test_umlaut_form_of_another_line_is_dropped_too(self) -> None:
        parts = head_parts("bratapfel", ["bratapfel", "apfel"])
        assert "apfel" not in parts
        assert "äpfel" not in parts

    def test_trailing_qualifier_is_no_head_word(self) -> None:
        assert head_word("gemüse allgemein") == "gemüse"
        assert head_word("petersilie gehackt") == "petersilie"
        parts = head_parts("gemüse allgemein", [])
        assert "allgemein" not in parts
        assert "gemein" not in parts
        assert "gemüse" in parts

    def test_blank_other_names_are_ignored(self) -> None:
        assert "plätzli" in head_parts("schweinsplätzli", [" ", ""])


class TestTitle:
    @pytest.mark.parametrize(
        ("name", "title"),
        [
            ("riesencrevetten", "Crevettensuppe mit Kokos"),
            ("geräucherter lachs", "Lachsbrötchen"),
            ("schweinsplätzli", "Plätzli an Traubensauce"),
            ("staudensellerie", "Gemüsesuppe mit Sellerie"),
        ],
    )
    def test_head_word_or_part_at_the_start_of_a_title_word(self, name: str, title: str) -> None:
        assert ingredient_matches_title(name, title)

    def test_part_inside_a_title_word_does_not_count(self) -> None:
        assert not ingredient_matches_title("gemüsebouillon", "Rindsbouillon-Topf")
        assert not ingredient_matches_title("schweinsplätzli", "Kalbsplätzli")

    def test_part_shared_with_another_line_does_not_count(self) -> None:
        assert not ingredient_matches_title("erdnussbutter", "Butterzopf", ["mehl", "butter"])


class TestGoldenRoles:
    def test_stock_named_bouillon_in_the_steps_is_not_garnish(self) -> None:
        roles = _roles(
            "Kartoffelsuppe",
            ["800 g Kartoffeln", "1 Zwiebel", "1,5 l Gemüsebouillon", "1 dl Rahm", "Petersilie"],
            [
                "Kartoffeln schälen und würfeln. Zwiebel hacken und andünsten.",
                "Die Kartoffeln kurz mitdünsten und mit der Bouillon ablöschen.",
                "20 Minuten köcheln, dann pürieren. Die Bouillon nach Bedarf ergänzen.",
                "Mit Rahm verfeinern und mit Petersilie bestreuen.",
            ],
        )
        assert roles["gemüsebouillon"] != "garnish"

    def test_prawns_in_a_prawn_soup_define_it(self) -> None:
        roles = _roles(
            "Crevettensuppe",
            ["1 Zwiebel", "1 l Fischfond", "2 dl Kokosmilch", "300 g Riesencrevetten"],
            [
                "Zwiebel andünsten, mit Fond und Kokosmilch aufgiessen.",
                "Die Crevetten in der Suppe gar ziehen lassen.",
            ],
        )
        assert roles["riesencrevetten"] == "defining"

    def test_smoked_salmon_defines_salmon_rolls(self) -> None:
        roles = _roles(
            "Lachsbrötchen",
            ["4 Brötchen", "100 g Frischkäse", "150 g geräucherter Lachs", "Dill"],
            ["Brötchen aufschneiden, mit Frischkäse bestreichen.", "Mit Lachs und Dill belegen."],
        )
        assert roles["geräucherter lachs"] == "defining"

    def test_escalopes_define_the_plaetzli(self) -> None:
        roles = _roles(
            "Plätzli an Traubensauce",
            ["4 Schweinsplätzli", "200 g Trauben", "1 dl Weisswein", "1 dl Rahm"],
            [
                "Plätzli kurz anbraten und warm stellen.",
                "Trauben im Bratsatz andünsten, mit Wein ablöschen, Rahm dazugeben.",
            ],
        )
        assert roles["schweinsplätzli"] == "defining"

    def test_cutting_words_in_the_steps_do_not_make_bacon_defining(self) -> None:
        roles = _roles(
            "Kartoffelgratin",
            ["1 kg Kartoffeln", "2 dl Rahm", "50 g Speckwürfel", "1 Zwiebel", "1 Zitronenschale"],
            [
                "Kartoffeln schälen und in Scheiben schneiden. Zwiebel in Würfel schneiden.",
                "Speck in Würfel schneiden. Alles in eine Form schichten.",
                "Rahm darübergiessen und 40 Minuten backen.",
            ],
        )
        assert roles["speckwürfel"] != "defining"
        assert roles["zitronenschale"] != "defining"


def _named(name: str, text: str) -> bool:
    return any(p.search(text.lower()) for p in names_line(name))


@pytest.mark.parametrize(
    ("name", "text"),
    [
        ("ei", "Eier verquirlen"),
        ("ei", "das Ei unterziehen"),
        ("öl", "im Öl andünsten"),
        ("rahm", "Rahm beigeben"),
        ("reis", "den Reis waschen"),
        ("reis", "des Reises"),
        ("rahm", "des Rahms"),
        ("ei", "mit den Eiern mischen"),
        ("tomate", "Tomatensauce köcheln lassen"),
        ("zwiebel", "Zwiebeln hacken"),
        ("apfel", "Äpfel schälen"),
        ("olivenöl", "im Olivenöl andünsten"),
    ],
)
def test_the_full_name_counts_on_word_boundaries(name: str, text: str) -> None:
    assert _named(name, text)


@pytest.mark.parametrize(
    ("name", "text"),
    [
        ("ei", "beiseite stellen"),
        ("ei", "in einer Pfanne"),
        ("ei", "zwei Minuten"),
        ("ei", "den Teig kneten"),
        ("ei", "eine Stunde backen"),
        ("ei", "ein paar Minuten ziehen lassen"),
        ("ei", "auf ein Backblech legen"),
        ("ei", "mit Eis servieren"),
        ("reis", "vor der Reise vorbereiten"),
        ("rahm", "den Rahmen der Form einfetten"),
        ("rind", "die Rinde abschneiden"),
        ("öl", "Ölbad vorbereiten"),
        ("reis", "zum Preis von"),
        ("rahm", "Sauerrahm beigeben"),
        ("zucker", "mit Vanillezucker bestreuen"),
    ],
)
def test_the_full_name_does_not_count_inside_other_words(name: str, text: str) -> None:
    assert not _named(name, text)


def test_a_small_egg_line_is_not_load_bearing_through_unrelated_words() -> None:
    roles = _roles(
        "Spinatsalat",
        ["500 g Blattspinat", "1 Zwiebel", "3 Eier", "2 EL Rapsöl", "Salz"],
        [
            "Eier hart kochen und vierteln.",
            "Zwiebel fein hacken, beiseite stellen.",
            "Blattspinat in einer Schüssel anrichten.",
            "Rapsöl und Salz verrühren, beigeben.",
            "Zwiebel und Eier darauf verteilen.",
        ],
    )
    assert roles["ei"] == "supporting"


def test_eggs_cooked_in_the_base_are_the_dish() -> None:
    roles = _roles(
        "Shakshuka",
        ["800 g Tomaten", "4 Eier", "1 Zwiebel", "2 EL Olivenöl"],
        [
            "Zwiebel im Olivenöl anbraten.",
            "Tomaten dazugeben und zu einer dicken Sauce einkochen.",
            "Mulden formen, Eier hineinschlagen und zugedeckt stocken lassen.",
        ],
    )
    assert roles["ei"] == "defining"
    assert roles["tomate"] == "defining"
