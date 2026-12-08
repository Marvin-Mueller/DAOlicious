"""Tests for reading a menu photo into a menu draft (wish 14c; no network, no API)."""

from __future__ import annotations

import io
import json
import re
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest
from PIL import Image

from daolicious_ingest.extract_draft import DraftError
from daolicious_ingest.menu_photo import DISH_TYPES, main, read_menu, to_menu

REPO = Path(__file__).resolve().parents[2]

ANSWER = {
    "language": "it",
    "dishes": [
        {
            "name": "Risotto  ai funghi",
            "type": "risotto",
            "lines": ["funghi porcini", " ", "prezzemolo"],
        },
        {"name": "Tiramisù", "type": "dessert", "lines": []},
        {"name": "risotto ai funghi", "type": "risotto", "lines": []},
        {"name": "Insalata mista", "type": "unknown", "lines": ["rucola"]},
        {"name": "", "type": None, "lines": ["x"]},
    ],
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


def _folder(tmp_path: Path) -> Path:
    (tmp_path / "input").mkdir()
    out = io.BytesIO()
    Image.new("RGB", (40, 60), "white").save(out, format="JPEG")
    (tmp_path / "input" / "menu.jpg").write_bytes(out.getvalue())
    return tmp_path


def test_to_menu_cleans_names_drops_duplicates_and_unknown_types() -> None:
    menu = to_menu(ANSWER)

    assert menu == {
        "v": 1,
        "language": "it",
        "dishes": [
            {
                "name": "Risotto ai funghi",
                "type": "risotto",
                "lines": ["funghi porcini", "prezzemolo"],
            },
            {"name": "Tiramisù", "type": "dessert", "lines": []},
            {"name": "Insalata mista", "type": None, "lines": ["rucola"]},
        ],
    }


def test_to_menu_unknown_language_falls_back_and_no_dishes_is_not_a_menu() -> None:
    assert (
        to_menu({"language": "nl", "dishes": [{"name": "Stamppot", "type": None, "lines": []}]})[
            "language"
        ]
        == "de"
    )
    with pytest.raises(DraftError) as err:
        to_menu({"language": "de", "dishes": []})
    assert err.value.code == "not_menu"


def test_read_menu_sends_the_photo_with_the_menu_prompt_and_writes_menu_json(
    tmp_path: Path,
) -> None:
    client = FakeClient(ANSWER)

    menu = read_menu(_folder(tmp_path), client=client, model="m")

    request = client.requests[0]
    assert [b["type"] for b in request["messages"][0]["content"]] == ["image", "text"]
    assert "Never judge" in request["system"]
    assert request["output_config"]["format"]["schema"]["required"] == ["language", "dishes"]
    assert json.loads((tmp_path / "menu.json").read_text(encoding="utf-8")) == menu


def test_without_a_key_or_photo_nothing_is_asked(tmp_path: Path) -> None:
    with pytest.raises(DraftError) as off:
        read_menu(_folder(tmp_path), client=None)
    assert off.value.code == "llm_off"
    with pytest.raises(DraftError) as empty:
        read_menu(tmp_path / "missing", client=FakeClient(ANSWER))
    assert empty.value.code == "not_menu"


def test_cli_reports_the_error_code(
    tmp_path: Path, capsys: pytest.CaptureFixture[str], monkeypatch: pytest.MonkeyPatch
) -> None:
    monkeypatch.delenv("ANTHROPIC_API_KEY", raising=False)

    assert main(["--dir", str(_folder(tmp_path))]) == 1
    assert "Error-Code: llm_off" in capsys.readouterr().out


def test_dish_types_match_the_hidden_ingredients_table() -> None:
    raw = (REPO / "src/DAOlicious.Knowledge/data/hidden-ingredients.json").read_text(
        encoding="utf-8"
    )
    table = json.loads(re.sub(r"^\s*//.*$", "", raw, flags=re.MULTILINE))

    assert tuple(t["type"] for t in table["types"]) == DISH_TYPES
