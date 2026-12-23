"""Tests for structural_role.py.

Written FIRST (TDD). All tests here were red before the implementation module existed.

Heuristic signals used:
  - position_index: 0-based position in the ingredient list
  - relative_amount: this ingredient's amount as fraction of total measurable amount
  - in_title: does the ingredient name appear in the recipe title?
  - step_mention_ratio: fraction of instruction steps that mention the ingredient
"""

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient
from daolicious_ingest.structural_role import (
    IngredientSignals,
    assign_role,
    build_ingredient_signals,
    ingredient_matches_title,
    is_borderline,
    is_soup_base,
)

# ─── Fixtures ────────────────────────────────────────────────────────────────

SHAKSHUKA_INGREDIENTS = [
    # name             pos  rel_amount  in_title  step_ratio
    ("tomaten", 0, 0.62, True, 0.60),  # → defining
    ("zwiebeln", 1, 0.08, False, 0.40),  # → supporting
    ("knoblauchzehen", 2, 0.04, False, 0.20),  # → supporting
    ("eier", 3, 0.10, False, 0.20),  # → supporting
    ("olivenöl", 4, 0.02, False, 0.20),  # → supporting
    ("kreuzkümmel", 5, 0.01, False, 0.20),  # → supporting/garnish
    ("petersilie", 6, 0.005, False, 0.20),  # → garnish (tiny, last, deco)
]

SHAKSHUKA_TOTAL_INGREDIENTS = len(SHAKSHUKA_INGREDIENTS)


def _signals(
    pos: int,
    rel_amount: float,
    in_title: bool,
    step_ratio: float,
    total: int = SHAKSHUKA_TOTAL_INGREDIENTS,
) -> IngredientSignals:
    return IngredientSignals(
        position_index=pos,
        total_ingredients=total,
        relative_amount=rel_amount,
        in_title=in_title,
        step_mention_ratio=step_ratio,
    )


# ─── Core structural role tests ───────────────────────────────────────────────


class TestDefiningRole:
    """Ingredients that are structurally defining."""

    def test_tomatoes_in_shakshuka_are_defining(self):
        """The classic RED-ingredient case: Tomate in Shakshuka."""
        sig = _signals(pos=0, rel_amount=0.62, in_title=True, step_ratio=0.60)
        assert assign_role(sig) == "defining"

    def test_title_ingredient_with_high_amount_is_defining(self):
        sig = _signals(pos=0, rel_amount=0.50, in_title=True, step_ratio=0.50)
        assert assign_role(sig) == "defining"

    def test_first_ingredient_dominant_amount_is_defining(self):
        sig = _signals(pos=0, rel_amount=0.55, in_title=False, step_ratio=0.60)
        assert assign_role(sig) == "defining"


class TestGarnishRole:
    """Ingredients that are mere decoration / garnish."""

    def test_parsley_decoration_at_end_is_garnish(self):
        """Last ingredient, tiny amount, mentioned in one final step."""
        sig = _signals(pos=6, rel_amount=0.005, in_title=False, step_ratio=0.20)
        assert assign_role(sig) == "garnish"

    def test_very_small_amount_last_position_is_garnish(self):
        sig = _signals(pos=9, rel_amount=0.003, in_title=False, step_ratio=0.10, total=10)
        assert assign_role(sig) == "garnish"

    def test_pinch_of_spice_at_end_is_garnish(self):
        # e.g. "1 Prise Pfeffer" at the end of a 8-ingredient list
        sig = _signals(pos=7, rel_amount=0.005, in_title=False, step_ratio=0.10, total=8)
        assert assign_role(sig) == "garnish"


class TestSupportingRole:
    """Ingredients that support but don't define the dish."""

    def test_onions_are_supporting(self):
        sig = _signals(pos=1, rel_amount=0.08, in_title=False, step_ratio=0.40)
        assert assign_role(sig) == "supporting"

    def test_garlic_is_supporting(self):
        sig = _signals(pos=2, rel_amount=0.04, in_title=False, step_ratio=0.20)
        assert assign_role(sig) == "supporting"

    def test_oil_small_amount_not_last_is_supporting(self):
        sig = _signals(pos=4, rel_amount=0.02, in_title=False, step_ratio=0.20)
        assert assign_role(sig) == "supporting"

    def test_eggs_are_supporting(self):
        sig = _signals(pos=3, rel_amount=0.10, in_title=False, step_ratio=0.20)
        assert assign_role(sig) == "supporting"


class TestReturnValues:
    """assign_role always returns one of the three literals."""

    @pytest.mark.parametrize("role", ["defining", "supporting", "garnish"])
    def test_valid_return_values(self, role):
        # Just assert the set of possible return values
        allowed = {"defining", "supporting", "garnish"}
        assert role in allowed

    def test_returns_string(self):
        sig = _signals(pos=0, rel_amount=0.5, in_title=True, step_ratio=0.5)
        result = assign_role(sig)
        assert isinstance(result, str)
        assert result in {"defining", "supporting", "garnish"}


class TestIngredientSignalsDataclass:
    """IngredientSignals holds all required fields."""

    def test_fields_exist(self):
        sig = IngredientSignals(
            position_index=0,
            total_ingredients=5,
            relative_amount=0.3,
            in_title=True,
            step_mention_ratio=0.4,
        )
        assert sig.position_index == 0
        assert sig.total_ingredients == 5
        assert sig.relative_amount == pytest.approx(0.3)
        assert sig.in_title is True
        assert sig.step_mention_ratio == pytest.approx(0.4)


class TestEdgeCases:
    """Boundary and degenerate inputs."""

    def test_single_ingredient_recipe_is_defining(self):
        """If there is only one ingredient, it must be defining."""
        sig = IngredientSignals(
            position_index=0,
            total_ingredients=1,
            relative_amount=1.0,
            in_title=True,
            step_mention_ratio=1.0,
        )
        assert assign_role(sig) == "defining"

    def test_zero_amount_ingredient_not_defining(self):
        """An ingredient with no measurable amount cannot score high on amount signal."""
        sig = _signals(pos=5, rel_amount=0.0, in_title=False, step_ratio=0.10)
        assert assign_role(sig) in {"supporting", "garnish"}

    def test_step_ratio_zero_with_low_amount_is_garnish_or_supporting(self):
        sig = _signals(pos=6, rel_amount=0.01, in_title=False, step_ratio=0.0)
        assert assign_role(sig) in {"garnish", "supporting"}


# ─── Title-match stem / substring tests ──────────────────────────────────────


class TestIngredientMatchesTitle:
    """Unit tests for ingredient_matches_title — the stem-aware matching function."""

    # --- Exact / simple substring matches ------------------------------------

    def test_exact_match(self):
        assert ingredient_matches_title("tomate", "Shakshuka mit Tomaten")

    def test_case_insensitive(self):
        assert ingredient_matches_title("Tomate", "Shakshuka mit tomaten")

    def test_kept_meat_matches_by_the_meat_only(self):
        assert ingredient_matches_title("mariniertes rindfleisch", "Rindsragout")
        assert ingredient_matches_title("gehacktes mariniertes lammfleisch", "Lamm-Curry")
        assert not ingredient_matches_title("mariniertes rindfleisch", "Marinierter Tofu")

    @pytest.mark.parametrize(
        "title",
        [
            "Burger mit eingelegtem Rettich",
            "Tacos mit eingelegten Radieschen",
            "Weingulasch mit Nudeln",
            "Schwein-Gemüse-Pfanne",
            "Rotes Linsencurry",
        ],
    )
    @pytest.mark.parametrize(
        "name",
        ["eingelegte rote zwiebeln", "in essig eingelegte zwiebeln", "zwiebeln sauer eingelegt"],
    )
    def test_pickled_vegetable_does_not_match_by_the_pickling(self, name: str, title: str):
        assert not ingredient_matches_title(name, title)

    @pytest.mark.parametrize(
        ("name", "title"),
        [
            ("eingelegte rote zwiebeln", "Tacos mit eingelegten Zwiebeln"),
            ("eingelegte perlzwiebeln", "Zwiebelkuchen"),
            ("eingelegte rote bete", "Rote-Bete-Salat"),
            ("eingelegter weißer rettich", "Bibimbap mit Rettich"),
            ("eingelegte paprikaschoten", "Paprika-Hähnchen"),
            ("eingelegtes gemüse", "Gemüsebowl"),
        ],
    )
    def test_pickled_vegetable_matches_by_itself(self, name: str, title: str):
        assert ingredient_matches_title(name, title)

    def test_vegetable_behind_a_pickled_one_is_not_the_fresh_one_of_the_dish(self):
        lines = ["1 kg Paprika", "50 g eingelegte Zwiebeln und Paprika", "200 g Reis"]
        fresh, pickled, _ = parsed = [parse_ingredient(line) for line in lines]
        names = [p.name for p in parsed]
        in_title = [
            build_ingredient_signals(p, i, 3, 1250, "Paprika-Hähnchen", "", names).in_title
            for i, p in enumerate((fresh, pickled))
        ]
        assert in_title == [True, False]

    @pytest.mark.parametrize(
        ("name", "title", "matches"),
        [
            ("eingelegte zwiebeln und paprika", "Burger mit eingelegtem Rettich", False),
            ("eingelegte zwiebeln und paprika", "Paprika-Hähnchen", True),
            ("eingelegte zwiebeln und käse", "Käsekuchen", True),
        ],
    )
    def test_joined_line_matches_by_its_foods(self, name: str, title: str, matches: bool):
        assert ingredient_matches_title(name, title, [name]) is matches

    def test_title_names_the_fresh_vegetable_next_to_the_pickled_one(self):
        lines = ["eingelegte zwiebeln", "zwiebel"]
        assert not ingredient_matches_title("eingelegte zwiebeln", "Zwiebelkuchen", lines)
        assert ingredient_matches_title(
            "eingelegte zwiebeln", "Tacos mit eingelegten Zwiebeln", lines
        )

    @pytest.mark.parametrize(
        ("pickled", "fresh", "title"),
        [
            ("eingelegte zwiebeln", "gemüsezwiebeln", "Zwiebelkuchen"),
            ("eingelegter kürbis", "hokkaidokürbis", "Kürbissuppe"),
            ("eingelegte perlzwiebeln", "gemüsezwiebel", "Zwiebelkuchen"),
            ("eingelegte karotten", "karotte", "Karottensuppe"),
            ("eingelegte karotten", "möhre", "Karottensuppe"),
            ("eingelegte möhren", "möhre", "Möhrensuppe"),
            ("eingelegte schalotten", "schalotte", "Schalottentarte"),
            ("eingelegte randen", "rande", "Randensalat"),
            ("eingelegte gurken", "gurke", "Gurkensalat"),
            ("eingelegte gurken", "salatgurke", "Gurkensalat"),
            ("eingelegter kürbis", "kürbiswürfel", "Kürbissuppe"),
            ("eingelegter kürbis", "kürbisfleisch", "Kürbissuppe"),
            ("eingelegter kürbis", "hokkaido", "Kürbissuppe"),
            ("eingelegte paprika", "rote paprikastreifen", "Paprika-Hähnchen"),
            ("eingelegtes weisskraut", "weißkohl", "Weisskrautsalat"),
            ("eingelegte zwiebeln", "zwiebeln in ringen", "Zwiebelkuchen"),
            ("eingelegte zwiebeln", "zwiebeln in feinen scheiben", "Zwiebelkuchen"),
            ("eingelegte zwiebeln", "karotten und zwiebeln", "Zwiebelkuchen"),
            ("eingelegte zwiebeln", "zwiebeln oder schalotten", "Zwiebelkuchen"),
            ("eingelegte gurken", "gurke mit schale", "Gurkensalat"),
            ("eingelegte randen", "randen und äpfel", "Randensuppe"),
            ("eingelegte randen", "rote rüben", "Randensuppe"),
        ],
    )
    def test_a_kind_of_the_vegetable_is_the_fresh_one(self, pickled: str, fresh: str, title: str):
        assert not ingredient_matches_title(pickled, title, [pickled, fresh])

    @pytest.mark.parametrize(
        ("pickled", "other", "title"),
        [
            ("eingelegte paprika", "paprikapulver", "Paprika-Hähnchen"),
            ("eingelegte zwiebeln", "zwiebelpulver", "Zwiebelkuchen"),
            ("eingelegte gurken", "essiggurke", "Gurkensalat"),
            ("eingelegte gurken", "dillgurken", "Gurkensalat"),
            ("eingelegte gurken", "delikatessgurke", "Gurkensalat"),
            ("eingelegte paprika", "rosenpaprika", "Paprika-Hähnchen"),
            ("eingelegte paprika", "edelsüßer paprika", "Paprika-Hähnchen"),
            ("eingelegter kürbis", "kürbiskerne", "Kürbissuppe"),
            ("eingelegte perlzwiebeln", "zwiebel", "Perlzwiebel-Tarte"),
            ("eingelegte paprika", "paprika pulver", "Paprika-Hähnchen"),
            ("eingelegte zwiebeln", "zwiebeln in essig", "Zwiebelkuchen"),
            ("eingelegte zwiebeln", "eingelegte gurken und zwiebeln", "Zwiebelkuchen"),
        ],
    )
    def test_a_spice_or_another_pickle_is_not_the_fresh_one(
        self, pickled: str, other: str, title: str
    ):
        assert ingredient_matches_title(pickled, title, [pickled, other])

    def test_kept_fish_matches_by_the_fish_only(self):
        assert ingredient_matches_title("gesalzene fische", "Fischcurry")
        assert ingredient_matches_title("gesalzener kabeljau", "Ofenkabeljau")
        assert ingredient_matches_title("geräucherte forelle", "Ofenforelle")
        assert not ingredient_matches_title("gesalzener kabeljau", "Gesalzene Mandeln")

    def test_plural_in_title(self):
        # "tomaten" is a substring of the lowercased title
        assert ingredient_matches_title("tomaten", "Shakshuka mit Tomaten")

    # --- German compound / stem matches --------------------------------------

    def test_strawberry_stem_matches_compound_title(self):
        """'erdbeere' stem 'erdbeer' should match 'Erdbeer-Holunderblüten-Marmelade'."""
        assert ingredient_matches_title("erdbeere", "Erdbeer-Holunderblüten-Marmelade")

    def test_strawberries_plural_stem_matches_compound_title(self):
        assert ingredient_matches_title("erdbeeren", "Erdbeer-Holunderblüten-Marmelade")

    def test_elderflower_umbel_stem_matches_title(self):
        """Long German compound: 'holunderblütendolde' stem should hit 'holunderblüten'."""
        assert ingredient_matches_title("holunderblütendolde", "Erdbeer-Holunderblüten-Marmelade")

    def test_elderflower_direct_matches_title(self):
        assert ingredient_matches_title("holunderblüten", "Erdbeer-Holunderblüten-Marmelade")

    # --- Short-word guard (no false positives) --------------------------------

    def test_egg_does_not_match_unrelated_title(self):
        """'ei' (2 chars) must NOT fire stem-match against arbitrary titles."""
        assert not ingredient_matches_title("ei", "Erdbeer-Holunderblüten-Marmelade")

    def test_oil_does_not_match_unrelated_title(self):
        """'öl' (2 chars) must NOT fire on a title that doesn't contain 'öl'."""
        assert not ingredient_matches_title("öl", "Erdbeer-Holunderblüten-Marmelade")

    def test_short_word_no_false_match(self):
        """3-char word 'sal' must not match 'Salzkartoffeln' via tiny prefix."""
        assert not ingredient_matches_title("sal", "Salzkartoffeln")

    # --- Negative: ingredient genuinely absent from title ---------------------

    def test_parsley_not_in_shakshuka_title(self):
        assert not ingredient_matches_title("petersilie", "Shakshuka")

    def test_olive_oil_not_in_strawberry_title(self):
        assert not ingredient_matches_title("olivenöl", "Erdbeer-Holunderblüten-Marmelade")


# ─── Title-Override hard override in assign_role ─────────────────────────────


class TestTitleOverrideIsDefining:
    """When in_title=True the result must always be 'defining' regardless of
    other signals — this is the hard override required by the spec."""

    def test_title_ingredient_with_tiny_amount_is_still_defining(self):
        """Title match overrides weak amount/step signals."""
        sig = _signals(pos=6, rel_amount=0.005, in_title=True, step_ratio=0.05)
        assert assign_role(sig) == "defining"

    def test_title_ingredient_at_last_position_is_defining(self):
        """Position penalty must not demote a title ingredient to supporting/garnish."""
        sig = _signals(pos=6, rel_amount=0.01, in_title=True, step_ratio=0.10)
        assert assign_role(sig) == "defining"

    def test_title_ingredient_zero_step_ratio_is_defining(self):
        sig = _signals(pos=0, rel_amount=0.0, in_title=True, step_ratio=0.0)
        assert assign_role(sig) == "defining"


# ─── Stem-match integration: non-title paths unchanged ───────────────────────


class TestNonTitlePathsUnchanged:
    """Ingredients not in the title must still be classified by the scoring model."""

    def test_tomato_in_shakshuka_still_defining_via_signals(self):
        """Tomate in Shakshuka: in_title=False (title='Shakshuka'), but dominant
        amount + step-ratio still push it to defining via the score."""
        sig = _signals(pos=0, rel_amount=0.62, in_title=False, step_ratio=0.60)
        assert assign_role(sig) == "defining"

    def test_parsley_not_in_title_remains_garnish(self):
        sig = _signals(pos=6, rel_amount=0.005, in_title=False, step_ratio=0.20)
        assert assign_role(sig) == "garnish"

    def test_onions_not_in_title_remain_supporting(self):
        sig = _signals(pos=1, rel_amount=0.08, in_title=False, step_ratio=0.40)
        assert assign_role(sig) == "supporting"


class TestStepSplit:
    """Steps are the non-empty pieces between full stops."""

    def test_final_full_stop_adds_no_step(self):
        """Three steps ending in "." are three steps: a line in all of them reaches 1.0."""
        text = "zwiebel schneiden. zwiebel andünsten. zwiebel servieren."
        sig = build_ingredient_signals(parse_ingredient("1 Zwiebel"), 0, 2, 200.0, "Suppe", text)
        assert sig.step_mention_ratio == pytest.approx(1.0)

    def test_blank_pieces_are_no_steps(self):
        """An ellipsis or a stray space between stops does not dilute the ratio."""
        text = "zwiebel schneiden... dann warten. . zwiebel servieren."
        sig = build_ingredient_signals(parse_ingredient("1 Zwiebel"), 0, 2, 200.0, "Suppe", text)
        assert sig.step_mention_ratio == pytest.approx(2 / 3)


class TestSoupBase:
    """The broth of a soup carries the dish."""

    @pytest.mark.parametrize(
        ("name", "title", "expected"),
        [
            ("hühnerbrühepulver", "Ramen mit Hähnchen und Pak Choi", True),
            ("rinderfond", "Gulaschsuppe", True),
            ("gemüsebouillon", "Minestrone", True),
            ("gemüsebrühe", "Risotto mit Pilzen", False),
            ("sojasauce", "Ramen mit Hähnchen", False),
        ],
    )
    def test_broth_in_a_soup_is_its_base(self, name: str, title: str, expected: bool):
        assert is_soup_base(name, title) is expected

    def test_soup_base_is_defining_even_when_small(self):
        sig = build_ingredient_signals(
            parse_ingredient("2 TL Hühnerbrühepulver"), 0, 10, 900.0, "Ramen", ""
        )
        assert sig.soup_base
        assert assign_role(sig) == "defining"
        assert not is_borderline(sig)
