"""Tests for reading a photographed shopping list (no network, no API)."""

from __future__ import annotations

import json
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest

from daolicious_ingest.extract_draft import DraftError, main
from daolicious_ingest.llm_fixture import streamed
from daolicious_ingest.shopping_list_extract import MAX_LINE, MAX_LINES, clean, extract_list


def _client(*lines: str, missed: bool = False) -> Any:
    block = SimpleNamespace(type="text", text=json.dumps({"lines": lines, "missed": missed}))
    answer = SimpleNamespace(stop_reason="end_turn", content=[block])
    messages = SimpleNamespace(stream=streamed(lambda **_: answer))
    return SimpleNamespace(beta=SimpleNamespace(messages=messages))


@pytest.fixture
def folder(tmp_path: Path) -> Path:
    (tmp_path / "input").mkdir()
    (tmp_path / "input" / "01.pdf").write_bytes(b"%PDF-1.4")
    (tmp_path / "kind.txt").write_text("list", encoding="utf-8")
    return tmp_path


def test_the_command_line_reads_a_list_folder(
    folder: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    monkeypatch.setattr(
        "daolicious_ingest.extract_draft.default_client", lambda: _client("2 l Milch", "Eier")
    )
    assert main(["--dir", str(folder)]) == 0
    written = json.loads((folder / "list.json").read_text(encoding="utf-8"))
    assert written == {"v": 1, "lines": ["2 l Milch", "Eier"], "missed": False}


def test_unreadable_entries_are_told(folder: Path) -> None:
    assert extract_list(folder, client=_client("Milch", missed=True))["missed"] is True


def test_items_are_tidied_and_capped() -> None:
    assert clean([" Milch ", "milch", "", None, "x" * 200]) == ["Milch", "x" * MAX_LINE]
    assert len(clean([f"Ding {i}" for i in range(MAX_LINES + 5)])) == MAX_LINES


def test_no_list_no_key_and_no_photo_fail(folder: Path) -> None:
    with pytest.raises(DraftError, match="no shopping list"):
        extract_list(folder, client=_client())
    with pytest.raises(DraftError, match="llm_off"):
        extract_list(folder)
    (folder / "input" / "01.pdf").unlink()
    with pytest.raises(DraftError, match="nothing to read"):
        extract_list(folder, client=_client("Milch"))
