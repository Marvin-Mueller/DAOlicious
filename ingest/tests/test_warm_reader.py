"""Tests for the reader process that waits for photos (no network, no API)."""

from __future__ import annotations

import json
from pathlib import Path

import pytest

from daolicious_ingest import warm_reader


def _line(folder: Path, reader: str = "draft") -> str:
    return json.dumps({"reader": reader, "dir": str(folder)}) + "\n"


def test_reads_one_folder_after_the_other(
    monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str], tmp_path: Path
) -> None:
    seen: list[tuple[str, list[str]]] = []
    monkeypatch.setitem(
        warm_reader._READERS, "draft", lambda args: seen.append(("draft", args)) or 0
    )
    monkeypatch.setitem(warm_reader._READERS, "menu", lambda args: seen.append(("menu", args)) or 1)

    warm_reader.serve([_line(tmp_path), _line(tmp_path, "menu")])

    folder = ["--dir", str(tmp_path)]
    assert seen == [("draft", folder), ("menu", folder)]
    assert capsys.readouterr().out.splitlines() == ["Exit: 0", "Exit: 1"]


def test_goes_on_after_a_crash_and_an_unknown_reader(
    monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str], tmp_path: Path
) -> None:
    def crash(_: list[str]) -> int:
        raise RuntimeError("broken photo")

    monkeypatch.setitem(warm_reader._READERS, "draft", crash)
    monkeypatch.setitem(warm_reader._READERS, "menu", lambda _: 0)

    warm_reader.serve(
        [_line(tmp_path), _line(tmp_path, "other"), "no json\n", _line(tmp_path, "menu")]
    )

    assert capsys.readouterr().out.splitlines() == ["Exit: 1", "Exit: 1", "Exit: 1", "Exit: 0"]


def test_loads_what_a_photo_needs() -> None:
    warm_reader.load()
