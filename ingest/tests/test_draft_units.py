"""Converting a draft's measures again for the convention the person picked (draft_units)."""

from __future__ import annotations

import json
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest

from daolicious_ingest import draft_units
from daolicious_ingest.extract_draft import DraftError, extract, to_draft

READ = {
    "is_recipe": True,
    "title": "Ei-Nudeln",
    "ingredients": ["75 g Champignons", "2 Eier"],
    "instructions": ["Pilze anbraten."],
    "prep_time_minutes": None,
    "cook_time_minutes": None,
    "total_time_minutes": None,
    "servings": None,
    "uncertain": ["75 g Champignons: Quelle nennt 1 Cup (UK angenommen)", "Sesam unklar"],
    "source_language": "en",
    "unit_origin": "uk",
    "source_ingredients": ["1 cup mushrooms", "2 eggs"],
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


def _draft(tmp_path: Path) -> Path:
    draft = to_draft(READ, "photo", None)
    (tmp_path / "draft.json").write_text(json.dumps(draft), encoding="utf-8")
    return tmp_path


def test_reading_keeps_the_convention_and_the_source_lines() -> None:
    draft = to_draft(READ, "photo", None)
    assert draft["unit_origin"] == "uk"
    assert draft["source_ingredients"] == ["1 cup mushrooms", "2 eggs"]


def test_nothing_converted_keeps_no_convention() -> None:
    for origin, lines in (("none", ["1 cup mushrooms"]), ("uk", []), ("mars", ["x"])):
        draft = to_draft(
            {**READ, "unit_origin": origin, "source_ingredients": lines}, "photo", None
        )
        assert draft["unit_origin"] is None
        assert draft["source_ingredients"] == []


def test_units_request_converts_the_draft_again(tmp_path: Path) -> None:
    folder = _draft(tmp_path)
    (folder / draft_units.REQUEST_FILE).write_text("in\n")
    answer = {
        "ingredients": ["70 g Champignons", "2 Eier"],
        "instructions": ["Pilze anbraten."],
        "uncertain": ["Sesam unklar"],
    }
    client = FakeClient(answer)
    extract(folder, client=client, model="m")

    stored = json.loads((folder / "draft.json").read_text(encoding="utf-8"))
    assert stored["ingredients"] == ["70 g Champignons", "2 Eier"]
    assert stored["uncertain"] == ["Sesam unklar"]
    assert stored["unit_origin"] == "us"
    assert stored["title"] == "Ei-Nudeln"
    assert not (folder / draft_units.REQUEST_FILE).exists()
    prompt = client.requests[0]["messages"][0]["content"][0]["text"]
    assert "United States or India: cup 240 ml" in prompt
    assert "1 cup mushrooms" in prompt


def test_unknown_convention_is_no_request(tmp_path: Path) -> None:
    (tmp_path / draft_units.REQUEST_FILE).write_text("mars")
    assert draft_units.requested(tmp_path) is None


def test_draft_without_source_lines_cannot_be_converted_again(tmp_path: Path) -> None:
    folder = _draft(tmp_path)
    stored = json.loads((folder / "draft.json").read_text(encoding="utf-8"))
    (folder / "draft.json").write_text(json.dumps({**stored, "source_ingredients": []}))
    with pytest.raises(DraftError, match="no source lines"):
        draft_units.reconvert(folder, "us", client=FakeClient({}), model="m")
    with pytest.raises(DraftError):
        draft_units.reconvert(_draft(tmp_path), "us", client=None, model="m")
