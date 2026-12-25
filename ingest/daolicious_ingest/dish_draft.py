"""Drafting a missed dish: ask, rate the answer, and have clashing lines corrected once.

The words sent to the model are in ``bring_back``; this module holds the order of the steps.
"""

from __future__ import annotations

import time
from collections.abc import Callable
from pathlib import Path
from typing import Any

from daolicious_ingest import bring_back, generate_draft
from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.logs import get_logger
from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.score_bridge import ScoreBridgeError, score_recipe

_log = get_logger(__name__)

#: The web app stops the job after 200 s (``ExtractTimeoutSeconds``) and the draft would be lost.
#: So a draft is corrected only when the first answer came this fast, and the correction has to
#: answer by the deadline; the rest is for rating it.
_REVISE_WITHIN_S = 60.0
_ANSWER_BY_S = 160.0
_CORRECTION_S = 90.0


def read_request(path: Path) -> dict[str, Any]:
    """The checked request; a broken one is a failure the web app explains."""
    try:
        return bring_back.read_request(path)
    except generate_draft.GenerateError as exc:
        raise DraftError("no_version", str(exc)) from exc


def with_changes(schema: dict[str, Any]) -> dict[str, Any]:
    """The draft's answer schema plus the list of what differs from the usual dish."""
    return {
        **schema,
        "properties": {
            **schema["properties"],
            "changes": {"type": "array", "items": {"type": "string"}},
        },
        "required": [*schema["required"], "changes"],
    }


def draft_dish(
    request: dict[str, Any],
    ask: Callable[[str, float | None], dict[str, Any]],
    to_draft: Callable[[dict[str, Any]], dict[str, Any]],
) -> dict[str, Any]:
    """One request, and a second one when the rating finds clashing lines.

    *ask* takes the prompt and the seconds the answer may take (None: the client's own limit).
    """

    def version(prompt: str, timeout_s: float | None = None) -> dict[str, Any]:
        answer = ask(prompt, timeout_s)
        servings = answer.get("servings") or request["servings"]
        try:
            draft = to_draft({**answer, "servings": servings})
        except DraftError as exc:
            raise DraftError("no_version") from exc
        return {**draft, "changes": bring_back.change_lines(answer)}

    def corrected(prompt: str) -> dict[str, Any]:
        left = _ANSWER_BY_S - (time.monotonic() - started)
        if left <= 0:
            raise DraftError("llm_failed", "no time left for a correction")
        return version(prompt, min(_CORRECTION_S, left))

    started = time.monotonic()
    draft = version(bring_back.build_prompt(request))
    if request["avoid"] and time.monotonic() - started < _REVISE_WITHIN_S:
        try:
            draft = bring_back.improve(request, draft, rate_draft, corrected)
        except (DraftError, ScoreBridgeError, OSError, ValueError) as exc:
            # The first draft stands: the person checks it, and saving rates it anyway.
            _log.warning("Draft not corrected: %s", exc)
    return draft


def rate_draft(draft: dict[str, Any]) -> dict[str, Any]:
    """The stored flags the draft would get (heuristic roles, nothing is written)."""
    raw = {
        "title": draft["title"],
        "source_url": "manual",
        "ingredients": draft["ingredients"],
        "instructions": draft["instructions"],
        "servings": draft["servings"],
    }
    return score_recipe(build_recipe_dict("manual", "draft", raw, None, None))
