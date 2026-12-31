"""A stand-in for the Claude client that gives one fixed answer (end-to-end tests)."""

from __future__ import annotations

import json
import os
import time
from collections.abc import Callable, Iterator
from contextlib import AbstractContextManager, contextmanager
from types import SimpleNamespace
from typing import Any

# A stand-in answers in steps this long, so the tests can see it arrive piece by piece.
_PIECE = 24


def _pause() -> float:
    """Seconds a stand-in takes for a piece (end-to-end tests only)."""
    return float(os.environ.get("DAOLICIOUS_LLM_FIXTURE_PAUSE", "0") or 0)


def streamed(create: Callable[..., Any]) -> Callable[..., AbstractContextManager[Any]]:
    """``messages.stream`` for a stand-in that only knows ``messages.create``."""
    pause = _pause()

    @contextmanager
    def stream(**request: Any) -> Iterator[Any]:  # noqa: ANN401 -- duck-typed request
        response = create(**request)
        text = "".join(b.text for b in response.content if b.type == "text")

        def pieces() -> Iterator[str]:
            for at in range(0, len(text), _PIECE):
                time.sleep(pause)
                yield text[at : at + _PIECE]

        yield SimpleNamespace(text_stream=pieces(), get_final_message=lambda: response)

    return stream


class FixtureClient:
    """Answers every request with one fixed draft, shaped like the Messages API."""

    def __init__(self, answer: dict[str, Any]) -> None:
        self._answer = answer
        self.beta = SimpleNamespace(
            messages=SimpleNamespace(create=self._create, stream=streamed(self._whole))
        )

    def with_options(self, **_: Any) -> FixtureClient:  # noqa: ANN401 -- timeouts mean nothing here
        """The same client, as the real one offers it for a single request."""
        return self

    def _whole(self, **_: Any) -> Any:  # noqa: ANN401 -- duck-typed response
        block = SimpleNamespace(type="text", text=json.dumps(self._answer, ensure_ascii=False))
        return SimpleNamespace(stop_reason="end_turn", content=[block])

    def _create(self, **_: Any) -> Any:  # noqa: ANN401 -- duck-typed response
        """As slow as the streamed answer: a page that shows the wait must get to show it."""
        response = self._whole()
        time.sleep(_pause() * len(response.content[0].text) / _PIECE)
        return response
