"""Shared pytest setup for the ingest tests."""

import pytest


@pytest.fixture(autouse=True)
def _no_live_llm(monkeypatch):
    """Never call the real Claude API from tests, even if a developer has a key set."""
    monkeypatch.delenv("ANTHROPIC_API_KEY", raising=False)
    monkeypatch.delenv("DAOLICIOUS_LLM_CACHE", raising=False)
