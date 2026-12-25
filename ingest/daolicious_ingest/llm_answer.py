"""llm_answer.py -- One question to Claude about a draft, its answer as JSON.

With *so_far* the answer is streamed: the callback gets the text written until now, so the
person sees what was read while the rest is still coming (``found_so_far``, ADR 0095). Only the
finished answer counts as a result, streamed or not.
"""

from __future__ import annotations

import json
from collections.abc import Callable
from typing import Any

from daolicious_ingest.draft_error import DraftError


def ask_claude(  # noqa: PLR0913 -- keyword-only request options
    client: Any,  # noqa: ANN401 -- anthropic client, duck-typed for tests
    model: str,
    content: list[dict[str, Any]],
    *,
    system: str,
    schema: dict[str, Any],
    max_tokens: int = 8000,
    so_far: Callable[[str], None] | None = None,
) -> dict[str, Any]:
    """One request; returns the parsed fields or raises ``DraftError``."""
    import anthropic  # noqa: PLC0415 -- only needed with a key

    request: dict[str, Any] = {
        "model": model,
        "max_tokens": max_tokens,
        "system": system,
        "messages": [{"role": "user", "content": content}],
        "output_config": {
            "effort": "low",
            "format": {"type": "json_schema", "schema": schema},
        },
        "betas": ["server-side-fallback-2026-07-01"],
        "fallbacks": "default",
    }
    try:
        if so_far is None:
            response = client.beta.messages.create(**request)
        else:
            with client.beta.messages.stream(**request) as stream:
                text = ""
                for piece in stream.text_stream:
                    text += piece
                    so_far(text)
                response = stream.get_final_message()
    except anthropic.APIError as exc:
        raise DraftError("llm_failed", f"{type(exc).__name__}: {exc}") from exc

    if response.stop_reason != "end_turn":
        raise DraftError("llm_failed", f"stop_reason={response.stop_reason}")
    return _parse(response.content)


def _parse(blocks: list[Any]) -> dict[str, Any]:
    """The answer's JSON. A model that took over in mid-answer goes on in a second text block."""
    texts = [b.text for b in blocks if b.type == "text"]
    for text in dict.fromkeys(["".join(texts), *texts[-1:]]):
        try:
            data: dict[str, Any] = json.loads(text)
        except json.JSONDecodeError:
            continue
        return data
    raise DraftError("llm_failed", "answer is not JSON")
