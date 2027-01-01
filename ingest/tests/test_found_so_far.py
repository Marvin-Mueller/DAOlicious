"""Tests for what is shown while a reader is still reading (no network, no API)."""

from __future__ import annotations

import json
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest

from daolicious_ingest import extract_draft, found_so_far, label_extract, receipt_extract
from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.found_so_far import FILE, FoundSoFar
from daolicious_ingest.llm_answer import ask_claude


@pytest.fixture(autouse=True)
def _no_pause(monkeypatch: pytest.MonkeyPatch) -> None:
    monkeypatch.setattr(found_so_far, "_PAUSE_S", 0)


def _found(folder: Path) -> dict[str, Any] | None:
    path = folder / FILE
    return json.loads(path.read_text(encoding="utf-8")) if path.is_file() else None


def test_a_recipe_appears_line_by_line(tmp_path: Path) -> None:
    show = FoundSoFar(tmp_path, extract_draft._named)
    show('{"is_recipe": true, "title": "Linsen')
    assert _found(tmp_path) is None
    show('{"is_recipe": true, "title": "Linsensuppe", "ingredients": ["200 g Linsen", "1 Zwie')
    assert _found(tmp_path) == {"v": 1, "title": "Linsensuppe", "items": ["200 g Linsen"]}


def test_nothing_is_shown_of_what_is_no_recipe(tmp_path: Path) -> None:
    show = FoundSoFar(tmp_path, extract_draft._named)
    show('{"is_recipe": false, "title": "Rechnung", "ingredients": ["x"]')
    assert _found(tmp_path) is None


def test_a_receipt_and_a_label_leave_out_the_unfinished_part(tmp_path: Path) -> None:
    show = FoundSoFar(tmp_path, receipt_extract._named, cut_texts=True)
    show('{"receipt": true, "text": "Milch 1.65\\nBrot 2.')
    assert (_found(tmp_path) or {})["items"] == ["Milch 1.65"]
    show = FoundSoFar(tmp_path, label_extract._named, cut_texts=True)
    show('{"label": true, "name": "Hafer", "brand": "", "ingredients_text": "Hafer, Salz, Zuck')
    assert _found(tmp_path) == {"v": 1, "title": "Hafer", "items": ["Hafer", "Salz"]}


def _client(stop_reason: str, *texts: str) -> Any:
    blocks = [SimpleNamespace(type="text", text=t) for t in texts]
    message = SimpleNamespace(stop_reason=stop_reason, content=blocks)

    class Stream:
        text_stream = iter(texts)

        def __enter__(self) -> Any:
            return self

        def __exit__(self, *_: object) -> None: ...

        def get_final_message(self) -> Any:
            return message

    messages = SimpleNamespace(stream=lambda **_: Stream())
    return SimpleNamespace(beta=SimpleNamespace(messages=messages))


def _ask(client: Any, seen: list[str]) -> dict[str, Any]:
    return ask_claude(client, "m", [], system="", schema={}, so_far=seen.append)


def test_an_answer_another_model_finishes_is_read_whole() -> None:
    seen: list[str] = []
    assert _ask(_client("end_turn", '{"a": ', "1}"), seen) == {"a": 1}
    assert seen == ['{"a": ', '{"a": 1}']


def test_an_answer_cut_off_is_no_result_although_it_was_shown() -> None:
    with pytest.raises(DraftError, match="stop_reason=max_tokens"):
        _ask(_client("max_tokens", '{"a": 1}'), [])


def test_a_preview_that_fails_does_not_cost_the_reading(tmp_path: Path) -> None:
    calls = []

    def names(answer: dict[str, Any]) -> tuple[str, list[Any]]:
        calls.append(answer)
        raise RuntimeError("broken")

    show = FoundSoFar(tmp_path, names)
    show('{"title": "a", ')
    show('{"title": "a", "b": 1, ')
    assert len(calls) == 1
    FoundSoFar(tmp_path / "gone", extract_draft._named)('{"is_recipe": true, "title": "a", ')
    assert _found(tmp_path) is None
