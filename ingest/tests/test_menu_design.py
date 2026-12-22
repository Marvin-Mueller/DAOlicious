"""Tests for picking a print design from a description (no network, no API)."""

from __future__ import annotations

import json
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest

from daolicious_ingest.extract_draft import DraftError, main
from daolicious_ingest.menu_design import (
    DEFAULT_MODEL,
    MAX_NAME,
    MAX_TEXT,
    ORNAMENTS,
    PALETTES,
    clean,
    design_menu,
)

ANSWER = {
    "name": "Lavendel",
    "palette": "lavender",
    "ornament": "lavender",
    "lettering": "italic",
}


class FakeClient:
    """Records the request and answers like the Messages API."""

    def __init__(self, answer: dict[str, Any]) -> None:
        self.requests: list[dict[str, Any]] = []
        self._answer = answer
        self.beta = SimpleNamespace(messages=SimpleNamespace(create=self._create))

    def _create(self, **kwargs: Any) -> Any:
        self.requests.append(kwargs)
        block = SimpleNamespace(type="text", text=json.dumps(self._answer))
        return SimpleNamespace(stop_reason="end_turn", content=[block])


def _draft(tmp_path: Path, text: str = "Omas 80., Lavendel, schlicht") -> Path:
    folder = tmp_path / "d1"
    folder.mkdir()
    (folder / "kind.txt").write_text("design", encoding="utf-8")
    (folder / "text.txt").write_text(text, encoding="utf-8")
    return folder


def test_design_is_written(tmp_path: Path) -> None:
    folder = _draft(tmp_path)
    client = FakeClient(ANSWER)
    design_menu(folder, client=client)
    assert json.loads((folder / "design.json").read_text(encoding="utf-8")) == {"v": 1, **ANSWER}
    request = client.requests[0]
    assert request["model"] == DEFAULT_MODEL
    properties = request["output_config"]["format"]["schema"]["properties"]
    assert properties["palette"]["enum"] == list(PALETTES)
    assert properties["ornament"]["enum"] == list(ORNAMENTS)


def test_long_descriptions_are_cut(tmp_path: Path) -> None:
    client = FakeClient(ANSWER)
    design_menu(_draft(tmp_path, "x" * (MAX_TEXT + 50)), client=client)
    assert client.requests[0]["messages"][0]["content"][0]["text"].count("x") == MAX_TEXT


@pytest.mark.parametrize("key", ["palette", "ornament", "lettering", "name"])
def test_answers_outside_the_sets_fail(key: str) -> None:
    with pytest.raises(DraftError) as err:
        clean({**ANSWER, key: "neon" if key != "name" else "  "})
    assert err.value.code == "llm_failed"


def test_names_are_short() -> None:
    assert len(clean({**ANSWER, "name": "a " * 40})["name"]) <= MAX_NAME


def test_without_key_or_words_nothing_is_asked(tmp_path: Path) -> None:
    folder = _draft(tmp_path)
    with pytest.raises(DraftError) as off:
        design_menu(folder, client=None)
    assert off.value.code == "llm_off"
    (folder / "text.txt").write_text(" ", encoding="utf-8")
    client = FakeClient(ANSWER)
    with pytest.raises(DraftError):
        design_menu(folder, client=client)
    assert client.requests == []


def test_cli_dispatches_on_kind(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    folder = _draft(tmp_path)
    fixture = tmp_path / "answer.json"
    fixture.write_text(json.dumps(ANSWER), encoding="utf-8")
    monkeypatch.setenv("DAOLICIOUS_LLM_FIXTURE", str(fixture))
    monkeypatch.setattr("sys.argv", ["extract_draft", "--dir", str(folder)])
    assert main() == 0
    assert (folder / "design.json").is_file()
