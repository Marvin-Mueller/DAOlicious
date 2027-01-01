"""Tests for matching a plate photo against own recipes (no network, no API)."""

from __future__ import annotations

import io
import json
import sys
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest
from PIL import Image

from daolicious_ingest.extract_draft import DraftError, main
from daolicious_ingest.llm_fixture import streamed
from daolicious_ingest.plate_photo import (
    MAX_LINES,
    MAX_PICKS,
    match_plate,
    picks,
    rating_request,
    read_candidates,
    to_guess,
)


class FakeClient:
    """Records the request and answers like the Messages API."""

    def __init__(self, answer: dict[str, Any] | None = None, *, fail: bool = False) -> None:
        self.requests: list[dict[str, Any]] = []
        self._answer = answer or {}
        self._fail = fail
        self.beta = SimpleNamespace(
            messages=SimpleNamespace(create=self._create, stream=streamed(self._create))
        )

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


def test_without_recipes_only_the_dish_is_asked(tmp_path: Path) -> None:
    folder = _draft(tmp_path, recipes=[])
    client = FakeClient({"dish": None})
    assert match_plate(folder, client=client) == []
    request = client.requests[0]
    assert "recipe_ids" not in request["output_config"]["format"]["schema"]["properties"]
    assert "Recipes:" not in request["messages"][0]["content"][-1]["text"]
    assert not (folder / "guess.json").exists()


def _line(de: str, *, seen: bool = True, low: Any = 10, high: Any = 20) -> dict[str, Any]:
    return {"text": de, "de": de, "main": seen, "seen": seen, "grams_low": low, "grams_high": high}


def _echo_cli(tmp_path: Path) -> list[str]:
    """A stand-in for DAOlicious.Ingest.Cli that answers with its input."""
    script = tmp_path / "echo_cli.py"
    script.write_text("import sys; sys.stdout.write(sys.stdin.read())", encoding="utf-8")
    return [sys.executable, str(script)]


CARBONARA = {
    "name": "Spaghetti Carbonara",
    "type": "pasta",
    "lines": [_line("Spaghetti", low=80, high=130), _line("Rahm", seen=False)],
}


def test_the_dish_is_guessed_and_rated(tmp_path: Path) -> None:
    folder = _draft(tmp_path)
    client = FakeClient({"recipe_ids": [], "dish": CARBONARA})
    assert match_plate(folder, client=client, cli_cmd=_echo_cli(tmp_path)) == []
    dish = json.loads((folder / "dish.json").read_text(encoding="utf-8"))["dishes"][0]
    assert dish["name"] == "Spaghetti Carbonara"
    assert [(x["canonical_name"], x["likely"], x["grams"]) for x in dish["lines"]] == [
        ("spaghetti", False, [80.0, 130.0]),
        ("rahm", True, [10.0, 20.0]),
    ]
    assert dish["lines"][1]["main"] is False
    assert _written(folder)["recipes"] == []


def test_names_come_in_the_language_of_the_app(tmp_path: Path) -> None:
    folder = _draft(tmp_path)
    sent = {"v": 1, "language": "en", "recipes": []}
    (folder / "plate-candidates.json").write_text(json.dumps(sent), encoding="utf-8")
    client = FakeClient({"dish": None})
    match_plate(folder, client=client)
    text = client.requests[0]["messages"][0]["content"][-1]["text"]
    assert "Language of the names: English." in text


def test_added_foods_are_rated_without_a_request(tmp_path: Path) -> None:
    folder = _draft(tmp_path)
    cli = _echo_cli(tmp_path)
    match_plate(folder, client=FakeClient({"recipe_ids": [], "dish": CARBONARA}), cli_cmd=cli)
    added = {"v": 1, "lines": ["Erbsen", "Rahm", " "]}
    (folder / "plate-added.json").write_text(json.dumps(added), encoding="utf-8")
    assert match_plate(folder, client=None, cli_cmd=cli) == []
    lines = json.loads((folder / "dish.json").read_text(encoding="utf-8"))["dishes"][0]["lines"]
    assert (lines[1]["likely"], lines[1]["grams"]) == (True, [10.0, 20.0])
    assert [(x["text"], x["typed"]) for x in lines[2:]] == [("Erbsen", True), ("Rahm", True)]


def test_added_foods_say_their_language() -> None:
    guess = {"name": "X", "type": None, "lines": []}
    dish = rating_request(guess, ["Milk"], "en")["dishes"][0]
    assert dish["language"] == "en"
    assert (dish["lines"][0]["text"], dish["lines"][0]["canonical_name"]) == ("Milk", "milk")


def test_a_failed_rating_keeps_the_own_recipes(tmp_path: Path) -> None:
    broken = [sys.executable, "-c", "raise SystemExit(1)"]
    folder = _draft(tmp_path)
    client = FakeClient({"recipe_ids": ["salat"], "dish": CARBONARA})
    assert match_plate(folder, client=client, cli_cmd=broken) == ["salat"]
    assert not (folder / "dish.json").exists()

    (folder / "input" / "plate.jpg").write_bytes(_jpeg())
    client = FakeClient({"recipe_ids": [], "dish": CARBONARA})
    with pytest.raises(DraftError) as err:
        match_plate(folder, client=client, cli_cmd=broken)
    assert err.value.code == "rating_failed"


def test_guess_is_cleaned() -> None:
    lines = [
        _line("Rahm", seen=False),
        _line("rahm"),
        _line("Ei", low=60, high=40),
        _line("Pfeffer", low=0, high=0),
        _line("Reis", low="viel", high=80),
        _line("Suppe", low=-5, high=9000),
        {"text": " "},
        "junk",
    ]
    guess = to_guess({"dish": {"name": " Teller  X ", "type": "unknown", "lines": lines}})
    assert guess is not None
    assert (guess["name"], guess["type"]) == ("Teller X", None)
    assert [(x["de"], x["likely"], x["grams"]) for x in guess["lines"]] == [
        ("rahm", False, [10.0, 20.0]),
        ("Ei", False, [40.0, 60.0]),
        ("Pfeffer", False, None),
        ("Reis", False, None),
        ("Suppe", False, [0.0, 1500.0]),
    ]


@pytest.mark.parametrize("dish", [None, {}, {"name": "X", "lines": []}, {"name": "", "lines": []}])
def test_no_food_is_no_guess(dish: Any) -> None:
    assert to_guess({"dish": dish}) is None


def test_long_guesses_are_capped() -> None:
    lines = [_line(f"Zutat {i}") for i in range(MAX_LINES + 5)]
    guess = to_guess({"dish": {"name": "X", "type": None, "lines": lines}})
    assert guess is not None
    assert len(guess["lines"]) == MAX_LINES


def test_one_line_per_canonical_name() -> None:
    lines = [
        {"text": "Tomaten", "de": "Tomate", "main": False, "likely": True, "grams": [1, 2]},
        {"text": "Tomate", "de": "tomate", "main": True, "likely": False, "grams": None},
    ]
    for order in (lines, lines[::-1]):
        request = rating_request({"name": "X", "type": None, "lines": order}, [])
        (line,) = request["dishes"][0]["lines"]
        assert (line["text"], line["main"], line["likely"]) == ("Tomate", True, False)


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
