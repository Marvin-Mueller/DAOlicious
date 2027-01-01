"""Tests for reading a JSON answer that is still being written."""

from __future__ import annotations

import json
from typing import Any

import pytest

from daolicious_ingest.partial_json import read_so_far

ANSWER = {
    "title": 'Käse "alt", {neu}',
    "amount": 1.5,
    "lines": [{"text": "a\\b\n", "more": []}, {"text": "🧀 é"}, None],
    "done": True,
}


@pytest.mark.parametrize("ascii_only", [True, False])
@pytest.mark.parametrize("cut_texts", [True, False])
def test_every_beginning_is_a_part_of_the_answer(ascii_only: bool, cut_texts: bool) -> None:
    whole = json.dumps(ANSWER, ensure_ascii=ascii_only)
    for end in range(1, len(whole)):
        part = read_so_far(whole[:end], cut_texts=cut_texts)
        json.dumps(part, ensure_ascii=False).encode()  # no half character
        assert _is_part(part, ANSWER, cut_texts=cut_texts), whole[:end]
    assert read_so_far(whole) == ANSWER


def _is_part(part: Any, whole: Any, *, cut_texts: bool) -> bool:
    if isinstance(part, dict):
        return all(_is_part(v, whole[k], cut_texts=cut_texts) for k, v in part.items())
    if isinstance(part, list):
        pairs = zip(part, whole, strict=False)
        return len(part) <= len(whole) and all(
            _is_part(p, w, cut_texts=cut_texts) for p, w in pairs
        )
    if cut_texts and isinstance(part, str):
        return isinstance(whole, str) and whole.startswith(part)
    return bool(part == whole)


def test_a_text_that_has_only_begun_counts_only_when_asked_for() -> None:
    assert read_so_far('{"a": "x", "b": "yz') == {"a": "x"}
    assert read_so_far('{"a": "x", "b": "yz', cut_texts=True) == {"a": "x", "b": "yz"}
    assert read_so_far('{"a": "x", "b', cut_texts=True) == {"a": "x"}
    assert read_so_far('["a", "b', cut_texts=True) == ["a", "b"]


@pytest.mark.parametrize("text", ["", "no", '"a', "]"])
def test_nothing_to_read_is_an_error(text: str) -> None:
    with pytest.raises(ValueError, match="Expecting value"):
        read_so_far(text)
