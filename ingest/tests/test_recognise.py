"""Tests for sorting a scanned photo (no network, no API)."""

from __future__ import annotations

import io
import json
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest
from PIL import Image

from daolicious_ingest.extract_draft import DraftError, main
from daolicious_ingest.recognise import DEFAULT_MODEL, KINDS, MAX_FOODS, clean, recognise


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


def _scan(tmp_path: Path, photos: int = 1, language: str = "en") -> Path:
    folder = tmp_path / "d1"
    (folder / "input").mkdir(parents=True)
    (folder / "kind.txt").write_text("scan", encoding="utf-8")
    (folder / "language.txt").write_text(language, encoding="utf-8")
    out = io.BytesIO()
    Image.new("RGB", (40, 30), "white").save(out, format="JPEG")
    for i in range(photos):
        (folder / "input" / f"{i + 1:02}.jpg").write_bytes(out.getvalue())
    return folder


def test_menu_is_written_and_photo_stays(tmp_path: Path) -> None:
    folder = _scan(tmp_path, photos=4)
    client = FakeClient({"kind": "menu", "sure": True, "foods": []})
    recognise(folder, client=client)
    written = json.loads((folder / "scan.json").read_text(encoding="utf-8"))
    assert written == {"v": 1, "kind": "menu", "sure": True, "foods": []}
    assert len(list((folder / "input").iterdir())) == 4
    request = client.requests[0]
    assert request["model"] == DEFAULT_MODEL
    blocks = request["messages"][0]["content"]
    assert [b["type"] for b in blocks] == ["image", "image", "text"]
    assert "English" in blocks[-1]["text"]
    schema = request["output_config"]["format"]["schema"]
    assert schema["properties"]["kind"]["enum"] == list(KINDS)


def test_photo_before_only_answers_whether_the_page_goes_on(tmp_path: Path) -> None:
    folder = _scan(tmp_path)
    (folder / "before").mkdir()
    (folder / "before" / "01.jpg").write_bytes((folder / "input" / "01.jpg").read_bytes())
    client = FakeClient({"kind": "recipe", "sure": True, "foods": [], "continues": True})
    assert recognise(folder, client=client)["continues"] is True
    request = client.requests[0]
    assert [b["type"] for b in request["messages"][0]["content"]] == ["image", "image", "text"]
    assert "continues" in request["output_config"]["format"]["schema"]["required"]


def test_only_recipes_and_menus_go_on() -> None:
    answer = {"kind": "meal", "sure": True, "foods": [], "continues": True}
    assert "continues" not in clean(answer)


def test_foods_are_named_once_and_capped() -> None:
    names = ["Petersilie", "petersilie", " ", "Koriander", "Kerbel", "Liebstöckel"]
    foods = [{"de": n, "text": ""} for n in names]
    found = clean({"kind": "food", "sure": True, "foods": foods})
    assert [f["de"] for f in found["foods"]] == ["Petersilie", "Koriander", "Kerbel"]
    assert len(found["foods"]) == MAX_FOODS
    assert found["foods"][0]["text"] == "Petersilie"


def test_other_kinds_name_no_food() -> None:
    answer = {"kind": "meal", "sure": True, "foods": [{"de": "Reis", "text": "rice"}]}
    assert clean(answer)["foods"] == []


@pytest.mark.parametrize("kind", ["other", "invoice", None])
def test_unknown_is_never_sure(kind: str | None) -> None:
    found = clean({"kind": kind, "sure": True, "foods": []})
    assert (found["kind"], found["sure"]) == ("other", False)


def test_without_key_or_photo_it_fails(tmp_path: Path) -> None:
    folder = _scan(tmp_path)
    with pytest.raises(DraftError, match="llm_off"):
        recognise(folder)
    (folder / "input" / "01.jpg").unlink()
    with pytest.raises(DraftError, match="no photo"):
        recognise(folder, client=FakeClient({}))


def test_the_command_line_sorts_a_scan_folder(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    folder = _scan(tmp_path)
    client = FakeClient({"kind": "recipe", "sure": False, "foods": []})
    monkeypatch.setattr("daolicious_ingest.extract_draft.default_client", lambda: client)
    assert main(["--dir", str(folder)]) == 0
    assert json.loads((folder / "scan.json").read_text(encoding="utf-8"))["sure"] is False
