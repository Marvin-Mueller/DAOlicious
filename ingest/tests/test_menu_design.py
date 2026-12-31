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
    "title": "Omas 80. Geburtstag",
}
BOOK = {**ANSWER, "dedication": "Von uns für dich", "gift": True, "picks": True}


class FakeClient:
    """Records the request and answers like the Messages API."""

    def __init__(self, *answers: dict[str, Any]) -> None:
        self.requests: list[dict[str, Any]] = []
        self._answers = answers
        self.beta = SimpleNamespace(messages=SimpleNamespace(create=self._create))

    def _create(self, **kwargs: Any) -> Any:
        self.requests.append(kwargs)
        answer = self._answers[len(self.requests) - 1]
        block = SimpleNamespace(type="text", text=json.dumps(answer))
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


def _book(tmp_path: Path, *titles: str) -> Path:
    folder = _draft(tmp_path, "Für Oma, unsere Sommerrezepte, Beerenkuchen vorne")
    recipes = [
        {"id": f"r{n}", "title": title, "photo": title != "Fondue"}
        for n, title in enumerate(titles, start=1)
    ]
    (folder / "recipes.json").write_text(
        json.dumps({"v": 1, "recipes": recipes}, ensure_ascii=False), encoding="utf-8"
    )
    return folder


def _sent(request: dict[str, Any]) -> str:
    text: str = request["messages"][0]["content"][0]["text"]
    return text


def test_book_gets_its_words_and_the_recipes_asked_for(tmp_path: Path) -> None:
    client = FakeClient(BOOK, {"recipes": [2, 2, 9, 0], "cover": 3})
    design = design_menu(_book(tmp_path, "Fondue", "Gazpacho", "Beerenkuchen"), client=client)
    assert design == {
        "v": 1,
        **ANSWER,
        "ornament": "none",
        "dedication": "Von uns für dich",
        "gift": True,
        "recipes": ["r2", "r3"],
        "cover": "r3",
    }


def test_titles_are_sent_only_to_pick_and_never_with_the_words(tmp_path: Path) -> None:
    client = FakeClient(BOOK, {"recipes": [1], "cover": 0})
    design_menu(_book(tmp_path, "Lasagne für Mia"), client=client)
    words, picks = client.requests
    assert "Mia" not in _sent(words)
    assert "1. Lasagne für Mia" in _sent(picks)
    assert set(picks["output_config"]["format"]["schema"]["properties"]) == {"recipes", "cover"}


def test_a_book_without_a_wish_for_recipes_keeps_them_to_itself(tmp_path: Path) -> None:
    client = FakeClient({**BOOK, "picks": False, "dedication": " ", "title": ""})
    design = design_menu(_book(tmp_path, "Lasagne für Mia"), client=client)
    assert len(client.requests) == 1
    assert (design["recipes"], design["cover"]) == ([], None)
    assert (design["title"], design["dedication"]) == (None, None)


def test_a_cover_without_a_photo_keeps_the_drawing(tmp_path: Path) -> None:
    client = FakeClient(BOOK, {"recipes": [], "cover": 1})
    design = design_menu(_book(tmp_path, "Fondue"), client=client)
    assert (design["cover"], design["ornament"]) == (None, "lavender")


def test_a_change_knows_how_it_looks_and_what_is_in_the_book(tmp_path: Path) -> None:
    folder = _book(tmp_path, "Gazpacho", "Beerenkuchen")
    now = {"v": 1, "palette": "rose", "ornament": "arcs", "lettering": "modern", "title": "Unser"}
    (folder / "now.json").write_text(json.dumps(now), encoding="utf-8")
    recipes = json.loads((folder / "recipes.json").read_text(encoding="utf-8"))
    recipes["recipes"][0]["in"] = True
    (folder / "recipes.json").write_text(json.dumps(recipes), encoding="utf-8")
    client = FakeClient(BOOK, {"recipes": [1], "cover": 0})
    design_menu(folder, client=client)
    assert "palette: rose\nornament: arcs\nlettering: modern\ntitle: Unser" in _sent(
        client.requests[0]
    )
    assert "1. Gazpacho *\n2. Beerenkuchen" in _sent(client.requests[1])


@pytest.mark.parametrize(
    ("inside", "cover", "expected"),
    [([1, 2], 3, ["r1", "r2", "r3"]), ([1, 3], 3, []), ([1, 2], 0, []), ([], 3, [])],
)
def test_a_dish_named_only_for_the_cover_joins_the_book(
    tmp_path: Path, inside: list[int], cover: int, expected: list[str]
) -> None:
    folder = _book(tmp_path, "Gazpacho", "Beerenkuchen", "Lasagne")
    recipes = json.loads((folder / "recipes.json").read_text(encoding="utf-8"))
    for number in inside:
        recipes["recipes"][number - 1]["in"] = True
    (folder / "recipes.json").write_text(json.dumps(recipes), encoding="utf-8")
    client = FakeClient(BOOK, {"recipes": [], "cover": cover})
    design = design_menu(folder, client=client)
    assert design["recipes"] == expected
    assert design["cover"] == (f"r{cover}" if cover else None)
