"""Tests for reading a menu photo into a menu draft (no network, no API)."""

from __future__ import annotations

import io
import json
import re
import sys
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest
from PIL import Image

from daolicious_ingest import menu_photo
from daolicious_ingest.extract_draft import DraftError
from daolicious_ingest.llm_fixture import streamed
from daolicious_ingest.menu_photo import (
    DISH_TYPES,
    main,
    rate_menu,
    rating_request,
    read_menu,
    to_menu,
)

REPO = Path(__file__).resolve().parents[2]

ANSWER = {
    "language": "it",
    "dishes": [
        {
            "name": "Risotto  ai funghi",
            "type": "risotto",
            "lines": [
                {"text": "funghi  porcini", "de": "Steinpilze", "main": True},
                {"text": " ", "de": "", "main": False},
                {"text": "prezzemolo", "de": "", "main": "yes"},
            ],
        },
        {"name": "Tiramisù", "type": "dessert", "lines": []},
        {"name": "risotto ai funghi", "type": "risotto", "lines": []},
        {
            "name": "Insalata mista",
            "type": "unknown",
            "lines": [{"text": "rucola", "de": "Rucola", "main": False}, "x"],
        },
        {"name": "", "type": None, "lines": []},
    ],
}


class FakeClient:
    """Records the request and answers like the Messages API."""

    def __init__(self, answer: dict[str, Any]) -> None:
        self.requests: list[dict[str, Any]] = []
        self._answer = answer
        self.beta = SimpleNamespace(
            messages=SimpleNamespace(create=self._create, stream=streamed(self._create))
        )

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
                "lines": [
                    {"text": "funghi porcini", "de": "Steinpilze", "main": True},
                    {"text": "prezzemolo", "de": "prezzemolo", "main": False},
                ],
            },
            {"name": "Tiramisù", "type": "dessert", "lines": []},
            {
                "name": "Insalata mista",
                "type": None,
                "lines": [{"text": "rucola", "de": "Rucola", "main": False}],
            },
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
    assert request["max_tokens"] > 8000  # a long menu must not run out of tokens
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


def test_rating_request_parses_the_german_names_to_canonical_ones() -> None:
    request = rating_request(to_menu(ANSWER))

    assert request["v"] == 1
    assert request["dishes"][0] == {
        "name": "Risotto ai funghi",
        "type": "risotto",
        "lines": [
            {
                "text": "funghi porcini",
                "de": "Steinpilze",
                "canonical_name": "steinpilz",
                "main": True,
            },
            {
                "text": "prezzemolo",
                "de": "prezzemolo",
                "canonical_name": "prezzemolo",
                "main": False,
            },
        ],
    }


def test_rate_menu_calls_rate_dishes_and_writes_dishes_json(tmp_path: Path) -> None:
    (tmp_path / "menu.json").write_text(json.dumps(to_menu(ANSWER)), encoding="utf-8")
    # A stand-in CLI that echoes its arguments and the dish names it was given.
    echo = (
        "import json, sys; m = json.load(sys.stdin); "
        "names = [d['name'] for d in m['dishes']]; "
        "print(json.dumps({'v': 1, 'args': sys.argv[1:], 'names': names}))"
    )

    rated = rate_menu(tmp_path, cli_cmd=[sys.executable, "-c", echo])

    assert "rate-dishes" in rated["args"]
    assert rated["names"] == ["Risotto ai funghi", "Tiramisù", "Insalata mista"]
    assert json.loads((tmp_path / "dishes.json").read_text(encoding="utf-8")) == rated


def test_rate_menu_without_a_reviewed_menu_or_with_a_failing_cli(tmp_path: Path) -> None:
    with pytest.raises(DraftError) as missing:
        rate_menu(tmp_path, cli_cmd=[sys.executable, "-c", "pass"])
    assert missing.value.code == "not_menu"
    (tmp_path / "menu.json").write_text(json.dumps(to_menu(ANSWER)), encoding="utf-8")
    with pytest.raises(DraftError) as failed:
        rate_menu(tmp_path, cli_cmd=[sys.executable, "-c", "import sys; sys.exit(3)"])
    assert failed.value.code == "rating_failed"
    with pytest.raises(DraftError) as no_cli:
        rate_menu(tmp_path, cli_cmd=[str(tmp_path / "no-such-cli")])
    assert no_cli.value.code == "rating_failed"
    (tmp_path / "menu.json").write_text("{broken", encoding="utf-8")
    with pytest.raises(DraftError) as broken:
        rate_menu(tmp_path, cli_cmd=[sys.executable, "-c", "pass"])
    assert broken.value.code == "rating_failed"


def test_rate_mode_reports_a_file_error_as_rating_failed(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    def full_volume(_dir: Path) -> None:
        raise OSError("No space left on device")

    monkeypatch.setattr(menu_photo, "rate_menu", full_volume)
    assert main(["--dir", str(tmp_path), "--rate"]) == 1
    assert "Error-Code: rating_failed" in capsys.readouterr().out
