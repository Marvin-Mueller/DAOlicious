"""Tests for reading an allergy card or open sentences about a person (no network, no API)."""

from __future__ import annotations

import io
import json
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest
from PIL import Image

from daolicious_ingest import extract_draft
from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.person_words import MAX_ENTRIES, read_person, to_answer

CHOICES = [{"id": "trait:Milk", "name": "Milch"}, {"id": "histamine", "name": "Histamin"}]
IDS = [c["id"] for c in CHOICES]


class FakeClient:
    """Records the request and answers like the Messages API."""

    def __init__(self, answer: dict[str, Any], *, fail: bool = False) -> None:
        self.requests: list[dict[str, Any]] = []
        self._answer = answer
        self._fail = fail
        self.beta = SimpleNamespace(messages=SimpleNamespace(create=self._create))

    def _create(self, **kwargs: Any) -> Any:
        self.requests.append(kwargs)
        if self._fail:
            raise RuntimeError("boom")
        block = SimpleNamespace(type="text", text=json.dumps(self._answer))
        return SimpleNamespace(stop_reason="end_turn", content=[block])


def _item(choice: str, quote: str, **more: Any) -> dict[str, Any]:
    return {"choice": choice, "food": "", "traces": False, "sure": True, "quote": quote, **more}


def _folder(tmp_path: Path, *sentences: str, photo: bool = False) -> Path:
    folder = tmp_path / "d1"
    folder.mkdir(exist_ok=True)
    (folder / "kind.txt").write_text("person", encoding="utf-8")
    (folder / "person-request.json").write_text(
        json.dumps({"v": 1, "sentences": sentences, "choices": CHOICES}), encoding="utf-8"
    )
    if photo:
        (folder / "input").mkdir()
        out = io.BytesIO()
        Image.new("RGB", (40, 30), (240, 240, 240)).save(out, format="JPEG")
        (folder / "input" / "01.jpg").write_bytes(out.getvalue())
    return folder


def test_photo_is_read_and_deleted(tmp_path: Path) -> None:
    folder = _folder(tmp_path, photo=True)
    client = FakeClient(
        {"lines": ["Milch +++"], "items": [_item("trait:Milk", "Milch")], "left": []}
    )
    read_person(folder, client=client)
    written = json.loads((folder / "person.json").read_text(encoding="utf-8"))
    assert (written["asked"], written["lines"]) == (False, ["Milch +++"])
    assert [i["choice"] for i in written["items"]] == ["trait:Milk"]
    assert list((folder / "input").glob("*")) == []


def test_photo_is_deleted_after_a_failure(tmp_path: Path) -> None:
    folder = _folder(tmp_path, photo=True)
    with pytest.raises(RuntimeError):
        read_person(folder, client=FakeClient({}, fail=True))
    assert list((folder / "input").glob("*")) == []


def test_only_the_open_sentences_are_sent(tmp_path: Path) -> None:
    folder = _folder(tmp_path, "reagiert auf Blubber")
    client = FakeClient({"lines": [], "items": [], "left": ["Blubber"]})
    read_person(folder, client=client)
    [message] = client.requests[0]["messages"]
    assert [block["type"] for block in message["content"]] == ["text"]
    assert message["content"][0]["text"].endswith("Sentences:\n- reagiert auf Blubber")


def test_card_entries_need_a_photo(tmp_path: Path) -> None:
    client = FakeClient({"lines": ["Eier"], "items": [], "left": []})
    assert read_person(_folder(tmp_path, "reagiert auf Blubber"), client=client)["lines"] == []


def test_a_second_request_adds_to_the_first(tmp_path: Path) -> None:
    folder = _folder(tmp_path, photo=True)
    first = {"lines": ["Milch"], "items": [_item("trait:Milk", "Milch")], "left": ["Biene"]}
    read_person(folder, client=FakeClient(first))
    second = {"lines": [], "items": [_item("histamine", "Rotwein")], "left": []}
    result = read_person(_folder(tmp_path, "kein Rotwein"), client=FakeClient(second))
    assert [i["choice"] for i in result["items"]] == ["trait:Milk", "histamine"]
    assert (result["asked"], result["lines"], result["left"]) == (True, ["Milch"], ["Biene"])


def test_what_names_no_setting_is_left_not_dropped() -> None:
    raw = {"items": [_item("trait:Moon", "Mond"), _item("avoid_food", "Kiwi")], "left": ["Biene"]}
    answer = to_answer(raw, IDS, asked=True)
    assert answer["items"] == []
    assert answer["left"] == ["Biene", "Mond", "Kiwi"]


def test_a_doubt_stays_a_doubt() -> None:
    raw = {"items": [{"choice": "trait:Milk", "quote": "Milch?"}]}
    [item] = to_answer(raw, IDS, asked=True)["items"]
    assert (item["sure"], item["traces"]) == (False, False)


def test_too_many_entries_fail_instead_of_being_cut() -> None:
    raw = {"left": [str(i) for i in range(MAX_ENTRIES + 1)]}
    with pytest.raises(DraftError) as error:
        to_answer(raw, IDS, asked=True)
    assert error.value.code == "too_large"


def test_without_a_key_the_job_says_so(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    monkeypatch.setattr(extract_draft, "default_client", lambda: None)
    folder = _folder(tmp_path, photo=True)
    assert extract_draft.main(["--dir", str(folder)]) == 1
    assert "Error-Code: llm_off" in capsys.readouterr().out
    assert list((folder / "input").glob("*")) == []
