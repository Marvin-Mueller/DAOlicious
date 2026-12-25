"""A stand-in for the Claude client that gives one fixed answer (end-to-end tests)."""

from __future__ import annotations

import json
from types import SimpleNamespace
from typing import Any


class FixtureClient:
    """Answers every request with one fixed draft, shaped like the Messages API."""

    def __init__(self, answer: dict[str, Any]) -> None:
        self._answer = answer
        self.beta = SimpleNamespace(messages=SimpleNamespace(create=self._create))

    def with_options(self, **_: Any) -> FixtureClient:  # noqa: ANN401 -- timeouts mean nothing here
        """The same client, as the real one offers it for a single request."""
        return self

    def _create(self, **_: Any) -> Any:  # noqa: ANN401 -- duck-typed response
        block = SimpleNamespace(type="text", text=json.dumps(self._answer, ensure_ascii=False))
        return SimpleNamespace(stop_reason="end_turn", content=[block])
