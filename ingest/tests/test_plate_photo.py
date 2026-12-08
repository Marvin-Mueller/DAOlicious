"""Tests for matching a plate photo against own recipes (wish 38b; no network, no API)."""

from __future__ import annotations

import io
import json
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest
from PIL import Image

from daolicious_ingest.extract_draft import DraftError, main
from daolicious_ingest.plate_photo import MAX_PICKS, match_plate, picks, read_candidates


class FakeClient:
    """Records the request and answers like the Messages API."""

    def __init__(self, answer: dict[str, Any] | None = None, *, fail: bool = False) -> None:
        self.requests: list[dict[str, Any]] = []
        self._answer = answer or {}
        self._fail = fail
        self.beta = SimpleNamespace(messages=SimpleNamespace(create=self._create))

    def _create(self, **kwargs: Any) -> Any:
        self.requests.append(kwargs)
        if self._fail:
            raise RuntimeError("boom")
        block = SimpleNamespace(type="text", text=json.dumps(self._answer))
        return SimpleNamespace(stop_reason="end_turn", content=[block])


def _jpeg() -> bytes:
    out = io.BytesIO()
    Image.new("RGB", (40, 30), (200, 120, 40)).save(out, format="JPEG")
    return out.getvalue()


def _draft(tmp_path: Path, recipes: list[dict[str, Any]] | None = None) -> Path:
    folder = tmp_path / "d1"
    (folder / "input").mkdir(parents=True)
    (folder / "input" / "plate.jpg").write_bytes(_jpeg())
    (folder / "kind.txt").write_text("plate", encoding="utf-8")
    sent = (
        recipes
        if recipes is not None
        else [
            {"id": "risotto", "title": "Kürbisrisotto", "ingredients": ["Reis", "Kürbis"]},
            {"id": "gratin", "title": "Kartoffelgratin", "ingredients": ["Kartoffel", "Rahm"]},
            {"id": "salat", "title": "Linsensalat", "ingredients": ["Linsen"]},
        ]
    )
    (folder / "plate-candidates.json").write_text(
        json.dumps({"v": 1, "recipes": sent}), encoding="utf-8"
    )
    return folder


def _written(folder: Path) -> dict[str, Any]:
    return json.loads((folder / "candidates.json").read_text(encoding="utf-8"))


def test_schema_offers_only_the_sent_ids(tmp_path: Path) -> None:
    folder = _draft(tmp_path)
    client = FakeClient({"recipe_ids": ["gratin"]})
    assert match_plate(folder, client=client) == ["gratin"]
    request = client.requests[0]
    schema = request["output_config"]["format"]["schema"]
    assert schema["properties"]["recipe_ids"]["items"]["enum"] == ["risotto", "gratin", "salat"]
    listing = request["messages"][0]["content"][-1]["text"]
    assert "gratin: Kartoffelgratin (Kartoffel, Rahm)" in listing
    assert _written(folder) == {"v": 1, "recipes": ["gratin"]}


def test_ids_outside_the_list_are_dropped_and_capped() -> None:
    ids = ["a", "b", "c", "d"]
    assert picks({"recipe_ids": ["x", "b", "b", "a", "c", "d"]}, ids) == ["b", "a", "c"]
    assert len(picks({"recipe_ids": ids}, ids)) == MAX_PICKS
    assert picks({}, ids) == []


def test_none_found_writes_an_empty_list(tmp_path: Path) -> None:
    folder = _draft(tmp_path)
    assert match_plate(folder, client=FakeClient({"recipe_ids": []})) == []
    assert _written(folder) == {"v": 1, "recipes": []}


def test_photo_is_deleted_on_success(tmp_path: Path) -> None:
    folder = _draft(tmp_path)
    match_plate(folder, client=FakeClient({"recipe_ids": ["salat"]}))
    assert list((folder / "input").glob("*")) == []


def test_photo_is_deleted_on_failure(tmp_path: Path) -> None:
    folder = _draft(tmp_path)
    with pytest.raises(RuntimeError):
        match_plate(folder, client=FakeClient(fail=True))
    assert list((folder / "input").glob("*")) == []
    assert not (folder / "candidates.json").exists()


def test_without_key_the_job_is_refused(tmp_path: Path) -> None:
    folder = _draft(tmp_path)
    with pytest.raises(DraftError) as err:
        match_plate(folder, client=None)
    assert err.value.code == "llm_off"
    assert list((folder / "input").glob("*")) == []


def test_no_recipes_means_no_request(tmp_path: Path) -> None:
    folder = _draft(tmp_path, recipes=[])
    client = FakeClient({"recipe_ids": ["x"]})
    assert match_plate(folder, client=client) == []
    assert client.requests == []


def test_candidates_are_cleaned(tmp_path: Path) -> None:
    folder = _draft(
        tmp_path,
        recipes=[
            {"id": "a", "title": "A", "ingredients": [str(i) for i in range(12)]},
            {"id": "a", "title": "again"},
            {"id": "", "title": "no id"},
            "junk",
        ],
    )
    recipes = read_candidates(folder)
    assert [r["id"] for r in recipes] == ["a"]
    assert len(recipes[0]["ingredients"]) == 8


def test_cli_dispatches_on_kind(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    folder = _draft(tmp_path)
    fixture = tmp_path / "answer.json"
    fixture.write_text(json.dumps({"recipe_ids": ["risotto", "salat"]}), encoding="utf-8")
    monkeypatch.setenv("DAOLICIOUS_LLM_FIXTURE", str(fixture))
    monkeypatch.setattr("sys.argv", ["extract_draft", "--dir", str(folder)])
    assert main() == 0
    assert "Draft: ok" in capsys.readouterr().out
    assert _written(folder)["recipes"] == ["risotto", "salat"]
