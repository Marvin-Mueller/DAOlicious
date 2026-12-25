"""Tests for taking stock from photos of a fridge or cupboard (no network, no API)."""

from __future__ import annotations

import io
import json
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest
from PIL import Image

from daolicious_ingest.extract_draft import DraftError, main
from daolicious_ingest.stocktake import DEFAULT_MODEL, MAX_PER_REQUEST, add_foods, take_stock


class FakeClient:
    """Records the requests and gives one answer after the other."""

    def __init__(self, *answers: list[dict[str, Any]]) -> None:
        self.requests: list[dict[str, Any]] = []
        self._answers = list(answers)
        self.beta = SimpleNamespace(messages=SimpleNamespace(create=self._create))

    def _create(self, **kwargs: Any) -> Any:
        self.requests.append(kwargs)
        block = SimpleNamespace(type="text", text=json.dumps({"foods": self._answers.pop(0)}))
        return SimpleNamespace(stop_reason="end_turn", content=[block])


def _food(name: str, amount: str = "", *, sure: bool = True) -> dict[str, Any]:
    return {"de": name, "text": name, "amount": amount, "sure": sure}


def _photo(folder: Path, name: str) -> None:
    out = io.BytesIO()
    Image.new("RGB", (40, 30), "white").save(out, format="JPEG")
    (folder / "input" / name).write_bytes(out.getvalue())


@pytest.fixture
def folder(tmp_path: Path) -> Path:
    scan = tmp_path / "d1"
    (scan / "input").mkdir(parents=True)
    (scan / "kind.txt").write_text("stock", encoding="utf-8")
    (scan / "language.txt").write_text("en", encoding="utf-8")
    _photo(scan, "01.jpg")
    return scan


def test_a_walk_adds_only_what_is_new_and_deletes_read_photos(folder: Path) -> None:
    client = FakeClient([_food("Milch", "1 l")], [_food("Reis", "500 g")])
    take_stock(folder, client=client)
    _photo(folder, "02.jpg")
    (folder / "products.txt").write_text("Haferdrink Demo\n", encoding="utf-8")
    take_stock(folder, client=client)

    stock = json.loads((folder / "stock.json").read_text(encoding="utf-8"))
    assert [f["de"] for f in stock["foods"]] == ["Milch", "Reis"]
    assert stock["read"] == ["01.jpg", "02.jpg"]
    assert [p.name for p in (folder / "input").iterdir()] == ["01.jpg"]
    second = client.requests[1]
    assert second["model"] == DEFAULT_MODEL
    blocks = second["messages"][0]["content"]
    assert [b["type"] for b in blocks] == ["image", "text"]
    assert "Milch, Haferdrink Demo" in blocks[-1]["text"]
    assert "English" in blocks[-1]["text"]


def test_many_photos_are_read_in_groups_and_half_written_ones_wait(folder: Path) -> None:
    for i in range(2, MAX_PER_REQUEST + 2):
        _photo(folder, f"{i:02}.jpg")
    (folder / "input" / "99.jpg.part").write_bytes(b"half")
    client = FakeClient([], [])
    stock = take_stock(folder, client=client)
    assert len(client.requests) == 2
    assert len(stock["read"]) == MAX_PER_REQUEST + 1
    assert (folder / "input" / "99.jpg.part").exists()


def test_the_same_food_counts_once_and_a_sure_sighting_wins() -> None:
    known = add_foods([], {"foods": [_food("Feta", sure=False), _food(" ")]})
    foods = add_foods(known, {"foods": [_food("feta", "200 g"), _food("Feta", sure=False)]})
    assert foods == [_food("feta", "200 g")]


@pytest.mark.parametrize(
    ("said", "kept"),
    [("500 g", "500 g"), ("1,5 l", "1,5 l"), ("4", "4"), ("halb voll", ""), ("2 x 400 ml", "")],
)
def test_only_readable_amounts_are_kept(said: str, kept: str) -> None:
    assert add_foods([], {"foods": [_food("Reis", said)]})[0]["amount"] == kept


def test_without_key_it_fails(folder: Path) -> None:
    with pytest.raises(DraftError, match="llm_off"):
        take_stock(folder)


def test_the_command_line_takes_stock(folder: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    client = FakeClient([_food("Milch")])
    monkeypatch.setattr("daolicious_ingest.extract_draft.default_client", lambda: client)
    assert main(["--dir", str(folder)]) == 0
    assert (folder / "stock.json").is_file()
