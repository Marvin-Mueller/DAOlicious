"""Tests for llm_client.py: the shared cache, request and configuration of the LLM helpers.

No live API calls: the Anthropic client is replaced by a small fake.
"""

from types import SimpleNamespace

import anthropic
import httpx2

from daolicious_ingest.llm_client import (
    BudgetedClaude,
    ClaudeOptions,
    SqliteAnswerCache,
    setup_from_env,
)

OPTIONS = ClaudeOptions(
    switch="DAO_TEST",
    prefix="DAO_TEST_LLM",
    cache_file_name="test-cache.sqlite",
    default_model="model-a",
    default_budget_s=30.0,
    timeout_s=5.0,
    max_retries=0,
    without_package="nothing",
)


class TextCache(SqliteAnswerCache):
    def __init__(self, path: str) -> None:
        super().__init__(path, "text_cache", "answer")

    def get(self, key: str) -> str | None:
        return self._get_text(key, lambda text: text)

    def put(self, key: str, value: str) -> None:
        self._put_text(key, value)


def _client(text="{}", stop_reason="end_turn", error=None):
    calls = []

    def create(**kwargs):
        calls.append(kwargs)
        if error is not None:
            raise error
        return SimpleNamespace(
            stop_reason=stop_reason, content=[SimpleNamespace(type="text", text=text)]
        )

    return SimpleNamespace(beta=SimpleNamespace(messages=SimpleNamespace(create=create))), calls


def _ask(client) -> str | None:
    helper = BudgetedClaude(client, None, "model-a", 10.0)
    return helper._ask_json(what="Test", system="sys", prompt="hi", schema={}, max_tokens=10)


# ─── Cache ───────────────────────────────────────────────────────────────────


def test_cache_round_trip_and_miss(tmp_path):
    cache = TextCache(str(tmp_path / "sub" / "c.sqlite"))
    assert cache.get("k") is None
    cache.put("k", "v1")
    cache.put("k", "v2")
    assert cache.get("k") == "v2"


def test_unreadable_cache_is_ignored(tmp_path):
    path = tmp_path / "c.sqlite"
    path.write_text("not a database")
    cache = TextCache(str(path))
    assert cache.get("k") is None
    cache.put("k", "v")  # logged, no exception


def test_parse_error_counts_as_miss(tmp_path):
    cache = SqliteAnswerCache(str(tmp_path / "c.sqlite"), "t", "answer")
    cache._put_text("k", "x")

    def broken(_text: str) -> str:
        raise ValueError("bad")

    assert cache._get_text("k", broken) is None


# ─── Request ─────────────────────────────────────────────────────────────────


def test_ask_json_returns_text_and_sends_one_structured_request():
    client, calls = _client(text='{"a": 1}')
    assert _ask(client) == '{"a": 1}'
    assert len(calls) == 1
    assert calls[0]["model"] == "model-a"
    assert calls[0]["output_config"]["format"]["type"] == "json_schema"


def test_ask_json_none_on_api_error_or_cut_answer():
    request = httpx2.Request("POST", "https://api.anthropic.com/v1/messages")
    failing, _ = _client(error=anthropic.APIConnectionError(request=request))
    assert _ask(failing) is None
    cut, _ = _client(stop_reason="max_tokens")
    assert _ask(cut) is None


def test_budget_spent():
    assert BudgetedClaude(None, None, "m", 0.0).budget_spent
    assert not BudgetedClaude(None, None, "m", 1.0).budget_spent


# ─── Configuration ───────────────────────────────────────────────────────────


def test_setup_none_without_key_or_when_switched_off():
    assert setup_from_env({}, None, OPTIONS) is None
    assert setup_from_env({"ANTHROPIC_API_KEY": "k", "DAO_TEST": "off"}, None, OPTIONS) is None


def test_setup_client_is_the_real_one_at_the_first_request():
    setup = setup_from_env({"ANTHROPIC_API_KEY": "k"}, None, OPTIONS)
    assert setup is not None
    assert isinstance(
        setup.client.beta.messages, type(anthropic.Anthropic(api_key="k").beta.messages)
    )
    assert setup.client.beta.messages._client.api_key == "k"
    assert setup.client.beta.messages._client.max_retries == OPTIONS.max_retries


def test_setup_none_without_the_package(monkeypatch):
    monkeypatch.setattr("importlib.util.find_spec", lambda _name: None)
    assert setup_from_env({"ANTHROPIC_API_KEY": "k"}, None, OPTIONS) is None


def test_setup_defaults_next_to_the_db():
    setup = setup_from_env({"ANTHROPIC_API_KEY": "k"}, "/data/recipes.db", OPTIONS)
    assert setup is not None
    assert setup.cache_path == "/data/test-cache.sqlite"
    assert setup.model == "model-a"
    assert setup.time_budget_s == 30.0


def test_setup_reads_prefixed_overrides_and_ignores_a_bad_budget():
    env = {
        "ANTHROPIC_API_KEY": "k",
        "DAO_TEST_LLM_CACHE": "/tmp/c.sqlite",
        "DAO_TEST_LLM_MODEL": "model-b",
        "DAO_TEST_LLM_BUDGET_S": "nope",
    }
    setup = setup_from_env(env, None, OPTIONS)
    assert setup is not None
    assert (setup.cache_path, setup.model, setup.time_budget_s) == (
        "/tmp/c.sqlite",
        "model-b",
        30.0,
    )
