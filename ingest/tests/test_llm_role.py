"""Tests for llm_role.py and its wiring into build_recipe_dict.

No live API calls: the Anthropic client is replaced by a recording fake.
"""

import json
from types import SimpleNamespace

import anthropic
import httpx2

from daolicious_ingest.llm_role import (
    ClaudeRoleClassifier,
    RecipeContext,
    RoleCache,
    build_prompt,
    default_role_classifier,
    parse_roles,
)
from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.structural_role import (
    DEFINING_THRESHOLD,
    IngredientSignals,
    is_borderline,
)

RECIPE = RecipeContext(
    title="Ofengemüse",
    ingredient_lines=["500 g Kartoffeln", "200 g Paprika", "1 Prise Salz"],
    instructions=["Alles schneiden.", "Im Ofen backen."],
)


class FakeClient:
    """Mimics client.beta.messages.create and records every call."""

    def __init__(self, text="", stop_reason="end_turn", error=None):
        self.calls = []
        self._text = text
        self._stop_reason = stop_reason
        self._error = error
        self.beta = SimpleNamespace(messages=SimpleNamespace(create=self._create))

    def _create(self, **kwargs):
        self.calls.append(kwargs)
        if self._error is not None:
            raise self._error
        return SimpleNamespace(
            stop_reason=self._stop_reason,
            content=[SimpleNamespace(type="text", text=self._text)],
        )


def _answer(**roles):
    return json.dumps({"roles": [{"ingredient": k, "role": v} for k, v in roles.items()]})


# ─── is_borderline ───────────────────────────────────────────────────────────


def _sig(rel_amount, step_ratio, in_title=False, pos=0, total=5):
    return IngredientSignals(
        position_index=pos,
        total_ingredients=total,
        relative_amount=rel_amount,
        in_title=in_title,
        step_mention_ratio=step_ratio,
    )


class TestIsBorderline:
    def test_score_near_defining_threshold_is_borderline(self):
        # 2.5 * (0.3/0.5) + 2.0 * 1.0 = 3.5 -> exactly on the threshold
        assert is_borderline(_sig(0.3, 0.5))

    def test_clear_garnish_is_not_borderline(self):
        assert not is_borderline(_sig(0.005, 0.0, pos=4))

    def test_clear_defining_by_title_is_never_borderline(self):
        assert not is_borderline(_sig(0.3, 0.5, in_title=True))

    def test_garnish_supporting_boundary_is_not_borderline(self):
        # Score ~0.4 (garnish/supporting boundary) never changes the verdict.
        assert not is_borderline(_sig(0.0, 0.1))

    def test_threshold_constant_unchanged(self):
        assert DEFINING_THRESHOLD == 3.5


# ─── Prompt / parsing ────────────────────────────────────────────────────────


def test_prompt_contains_recipe_and_asked_names():
    prompt = build_prompt(RECIPE, ["paprika"])
    assert "Ofengemüse" in prompt
    assert "200 g Paprika" in prompt
    assert "Im Ofen backen." in prompt
    assert prompt.rstrip().endswith("- paprika")


def test_parse_roles_ignores_unknown_names_and_invalid_roles():
    text = json.dumps(
        {
            "roles": [
                {"ingredient": "paprika", "role": "defining"},
                {"ingredient": "salz", "role": "garnish"},  # not asked
                {"ingredient": "kartoffeln", "role": "essential"},  # invalid role
            ]
        }
    )
    assert parse_roles(text, ["paprika", "kartoffeln"]) == {"paprika": "defining"}


# ─── ClaudeRoleClassifier ────────────────────────────────────────────────────


class TestClaudeRoleClassifier:
    def test_asks_once_and_serves_repeat_from_cache(self, tmp_path):
        client = FakeClient(text=_answer(paprika="defining"))
        cache = RoleCache(str(tmp_path / "cache.sqlite"))
        clf = ClaudeRoleClassifier(client, cache, model="m")

        assert clf.classify(RECIPE, ["paprika"]) == {"paprika": "defining"}
        assert clf.classify(RECIPE, ["paprika"]) == {"paprika": "defining"}
        assert len(client.calls) == 1

    def test_cache_survives_new_instance(self, tmp_path):
        path = str(tmp_path / "cache.sqlite")
        ClaudeRoleClassifier(FakeClient(text=_answer(paprika="garnish")), RoleCache(path)).classify(
            RECIPE, ["paprika"]
        )
        second = FakeClient(text=_answer(paprika="defining"))
        result = ClaudeRoleClassifier(second, RoleCache(path)).classify(RECIPE, ["paprika"])
        assert result == {"paprika": "garnish"}
        assert second.calls == []

    def test_no_names_means_no_call(self, tmp_path):
        client = FakeClient(text=_answer())
        clf = ClaudeRoleClassifier(client, RoleCache(str(tmp_path / "c.sqlite")))
        assert clf.classify(RECIPE, []) == {}
        assert client.calls == []

    def test_request_uses_structured_output_and_low_effort(self, tmp_path):
        client = FakeClient(text=_answer(paprika="supporting"))
        ClaudeRoleClassifier(client, RoleCache(str(tmp_path / "c.sqlite")), model="m").classify(
            RECIPE, ["paprika"]
        )
        call = client.calls[0]
        assert call["model"] == "m"
        assert call["output_config"]["effort"] == "low"
        assert call["output_config"]["format"]["type"] == "json_schema"

    def test_api_error_falls_back_and_is_not_cached(self, tmp_path):
        request = httpx2.Request("POST", "https://api.anthropic.com/v1/messages")
        error = anthropic.APIConnectionError(request=request)
        path = str(tmp_path / "c.sqlite")
        assert (
            ClaudeRoleClassifier(FakeClient(error=error), RoleCache(path)).classify(
                RECIPE, ["paprika"]
            )
            == {}
        )
        # A later successful call is made (nothing cached from the failure).
        ok = FakeClient(text=_answer(paprika="defining"))
        assert ClaudeRoleClassifier(ok, RoleCache(path)).classify(RECIPE, ["paprika"]) == {
            "paprika": "defining"
        }
        assert len(ok.calls) == 1

    def test_refusal_falls_back(self, tmp_path):
        client = FakeClient(stop_reason="refusal")
        clf = ClaudeRoleClassifier(client, RoleCache(str(tmp_path / "c.sqlite")))
        assert clf.classify(RECIPE, ["paprika"]) == {}

    def test_garbage_answer_falls_back(self, tmp_path):
        client = FakeClient(text="not json")
        clf = ClaudeRoleClassifier(client, RoleCache(str(tmp_path / "c.sqlite")))
        assert clf.classify(RECIPE, ["paprika"]) == {}


# ─── default_role_classifier ─────────────────────────────────────────────────


class TestDefaultRoleClassifier:
    def test_without_key_returns_none(self):
        assert default_role_classifier("data/recipes.db", env={}) is None

    def test_switch_off_wins_over_key(self):
        env = {"ANTHROPIC_API_KEY": "sk-test", "DAOLICIOUS_LLM_ROLES": "off"}
        assert default_role_classifier("data/recipes.db", env=env) is None

    def test_with_key_returns_classifier(self, tmp_path):
        env = {"ANTHROPIC_API_KEY": "sk-test"}
        clf = default_role_classifier(str(tmp_path / "recipes.db"), env=env)
        assert isinstance(clf, ClaudeRoleClassifier)


# ─── Wiring into build_recipe_dict ──────────────────────────────────────────


class RecordingClassifier:
    def __init__(self, roles):
        self.roles = roles
        self.asked = []

    def classify(self, recipe, names):
        self.asked.append(list(names))
        return {n: r for n, r in self.roles.items() if n in names}


def _raw(title, ingredients, instructions):
    return {"title": title, "ingredients": ingredients, "instructions": instructions}


def test_build_recipe_dict_only_asks_about_borderline_and_applies_answer():
    # "hackfleisch": 300 of 1610 g (rel 0.19) and in every step -> score 3.5, borderline.
    # "tomaten": most of the grams but in no step -> clearly supporting, never asked.
    # "salz": tiny, last -> clearly garnish, never asked.
    raw = _raw(
        "Bolognese",
        ["300 g Hackfleisch", "1300 g Tomaten", "10 g Salz"],
        ["Hackfleisch anbraten.", "Hackfleisch köcheln."],
    )
    clf = RecordingClassifier({"hackfleisch": "defining"})
    result = build_recipe_dict("u", "id", raw, clf)

    names = [i["canonical_name"] for i in result["ingredients"]]
    assert "hackfleisch" in names, names
    assert clf.asked == [["hackfleisch"]]
    roles = {i["canonical_name"]: i["role"] for i in result["ingredients"]}
    assert roles["hackfleisch"] == "defining"


def test_build_recipe_dict_skips_classifier_when_nothing_is_borderline():
    raw = _raw("Tomatensuppe", ["1 kg Tomaten", "1 Prise Salz"], ["Kochen."])
    clf = RecordingClassifier({})
    build_recipe_dict("u", "id", raw, clf)
    assert clf.asked == []


# ─── Review follow-ups ───────────────────────────────────────────────────────


def test_parse_roles_matches_names_case_insensitively():
    text = json.dumps({"roles": [{"ingredient": "Hackfleisch", "role": "defining"}]})
    assert parse_roles(text, ["hackfleisch"]) == {"hackfleisch": "defining"}


def test_partial_answer_is_used_but_not_cached(tmp_path):
    path = str(tmp_path / "c.sqlite")
    first = FakeClient(text=_answer(paprika="defining"))
    result = ClaudeRoleClassifier(first, RoleCache(path)).classify(
        RECIPE, ["paprika", "kartoffeln"]
    )
    assert result == {"paprika": "defining"}
    second = FakeClient(text=_answer(paprika="defining", kartoffeln="supporting"))
    ClaudeRoleClassifier(second, RoleCache(path)).classify(RECIPE, ["paprika", "kartoffeln"])
    assert len(second.calls) == 1


def test_broken_cache_file_falls_back_to_asking(tmp_path):
    path = tmp_path / "c.sqlite"
    path.write_text("this is not a sqlite database")
    client = FakeClient(text=_answer(paprika="defining"))
    clf = ClaudeRoleClassifier(client, RoleCache(str(path)))
    assert clf.classify(RECIPE, ["paprika"]) == {"paprika": "defining"}


def test_time_budget_stops_further_calls(tmp_path):
    ticks = iter([0.0, 10.0, 10.0, 10.0])
    client = FakeClient(text=_answer(paprika="defining"))
    clf = ClaudeRoleClassifier(
        client, RoleCache(str(tmp_path / "c.sqlite")), time_budget_s=5.0, clock=lambda: next(ticks)
    )
    assert clf.classify(RECIPE, ["paprika"]) == {"paprika": "defining"}
    other = RecipeContext(title="Anderes", ingredient_lines=["1 Paprika"], instructions=[])
    assert clf.classify(other, ["paprika"]) == {}
    assert len(client.calls) == 1


def test_llm_role_only_changes_the_borderline_line():
    # First "hackfleisch" line is borderline (score 3.5); the second is tiny and last.
    raw = _raw(
        "Bolognese",
        ["300 g Hackfleisch", "690 g Wasser", "1 g Hackfleisch"],
        ["Hackfleisch anbraten.", "Hackfleisch köcheln."],
    )
    clf = RecordingClassifier({"hackfleisch": "defining"})
    result = build_recipe_dict("u", "id", raw, clf)
    roles = [i["role"] for i in result["ingredients"]]
    assert roles[0] == "defining"
    assert roles[2] != "defining"
