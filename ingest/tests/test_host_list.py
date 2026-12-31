"""Rating the ingredient list a host pasted (docs/features/host-guide.md)."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

import pytest

from daolicious_ingest import host_list, llm_client
from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.host_list import MAX_LINES, lines_of, main, rate_list, title_of
from daolicious_ingest.llm_fixture import FixtureClient
from daolicious_ingest.score_bridge import ScoreBridgeError
from daolicious_ingest.scrape_web import RecipeNotFoundError


def _score(recipe: dict[str, Any]) -> dict[str, Any]:
    return {**recipe, "flags": [{"display_name": "Sahne"}], "flags_version": 7}


def _folder(tmp_path: Path, text: str) -> Path:
    (tmp_path / "text.txt").write_text(text, encoding="utf-8")
    return tmp_path


@pytest.mark.parametrize(
    ("text", "lines"),
    [
        ("- 200 ml Rahm\n\n• Reis\n", ["200 ml Rahm", "Reis"]),
        ("Reis, 2,5 dl Rahm; Salz", ["Reis", "2,5 dl Rahm", "Salz"]),
        ("Für die Sauce:\nRahm", ["Für die Sauce:", "Rahm"]),
        ("Butter, weich\nMehl", ["Butter, weich", "Mehl"]),
        ("  \n", []),
    ],
)
def test_lines_of(text: str, lines: list[str]) -> None:
    assert lines_of(text) == lines


@pytest.mark.parametrize(
    ("text", "title"),
    [
        ("Lasagne\n\n500 g Hackfleisch\n2 dl Rahm\nSalz", "Lasagne"),
        ("Erdnüsse\n500 g Hackfleisch\n2 dl Rahm", ""),
        ("Erdnüsse\n\n500 g Hackfleisch\n\n2 dl Rahm\n\nSalz", ""),
        ("Erdnüsse\n\nReis\nSalz", ""),
        ("200 g Erdnüsse\n\n500 g Hackfleisch\n2 dl Rahm", ""),
        ("Erdnüsse", ""),
    ],
)
def test_title_of_takes_only_a_name(text: str, title: str) -> None:
    assert title_of(text) == title


def test_rate_list_writes_what_the_app_reads(tmp_path: Path) -> None:
    folder = _folder(tmp_path, "Curry\n\n2 dl Rahm\n100 g Reis")

    rate_list(folder, score=_score)

    rated = json.loads((folder / "rated.json").read_text(encoding="utf-8"))
    assert rated["title"] == "Curry"
    assert [line["raw"] for line in rated["ingredients"]] == ["Curry", "2 dl Rahm", "100 g Reis"]
    assert rated["headings"] == [0]
    assert rated["flags"] == [{"display_name": "Sahne"}]
    assert rated["flags_version"] == 7


@pytest.mark.parametrize(
    ("text", "raws", "headings"),
    [
        (
            "Erdnüsse\n\n200 g Mehl\n100 g Zucker\n2 Eier",
            ["Erdnüsse", "200 g Mehl", "100 g Zucker", "2 Eier"],
            [0],
        ),
        ("Erdnüsse:\n200 g Mehl\nZucker", ["Erdnüsse", "200 g Mehl", "Zucker"], [0]),
        ("200 g Mehl\nFür die Sauce:\nRahm", ["200 g Mehl", "Für die Sauce", "Rahm"], [1]),
        ("200 g Erdnüsse:\nRahm", ["200 g Erdnüsse", "Rahm"], []),
        ("Erdnüsse:", ["Erdnüsse"], []),
    ],
)
def test_rate_list_rates_names_and_headings_too(
    tmp_path: Path, text: str, raws: list[str], headings: list[int]
) -> None:
    rated = rate_list(_folder(tmp_path, text), score=_score)

    assert [line["raw"] for line in rated["ingredients"]] == raws
    assert rated["headings"] == headings


def test_rate_list_refuses_instead_of_cutting(tmp_path: Path) -> None:
    folder = _folder(tmp_path, "\n".join(f"{i} g Reis" for i in range(MAX_LINES + 1)))

    with pytest.raises(DraftError) as error:
        rate_list(folder, score=_score)

    assert error.value.code == "too_long"
    assert not (folder / "rated.json").exists()


def test_main_names_the_problem_but_never_the_text(
    tmp_path: Path, capsys: pytest.CaptureFixture[str], monkeypatch: pytest.MonkeyPatch
) -> None:
    def broken(_recipe: dict[str, Any]) -> dict[str, Any]:
        raise ScoreBridgeError("no cli")

    monkeypatch.setattr(host_list, "rate_list", lambda folder: rate_list(folder, score=broken))

    assert main(["--dir", str(_folder(tmp_path, "Geheimzutat"))]) == 1
    out = capsys.readouterr()
    assert "Error-Code: rating_failed" in out.out
    assert "Geheimzutat" not in out.out + out.err
    assert main(["--dir", str(_folder(tmp_path, " "))]) == 1


def _page(language: str | None = None) -> dict[str, Any]:
    return {
        "title": "Rahmreis",
        "ingredients": ["2 dl Rahm", "Für den Reis:", "100 g Reis"],
        "instructions": ["Alles kochen."],
        "language": language,
    }


def test_rate_list_reads_a_link_and_keeps_the_recipe(tmp_path: Path) -> None:
    (tmp_path / "url.txt").write_text("https://example.org/rahmreis", encoding="utf-8")

    rated = rate_list(tmp_path, score=_score, scrape=lambda _: _page(), translate=lambda p: p)

    assert (rated["title"], rated["headings"], rated["uncertain"]) == ("Rahmreis", [1], [])
    recipe = json.loads((tmp_path / "recipe.json").read_text(encoding="utf-8"))
    assert (recipe["source_url"], recipe["instructions"]) == (
        "https://example.org/rahmreis",
        ["Alles kochen."],
    )
    text = (tmp_path / "text.txt").read_text(encoding="utf-8")
    assert text == "Rahmreis\n\n2 dl Rahm\nFür den Reis:\n100 g Reis"
    assert not (tmp_path / "draft.json").exists()


@pytest.mark.parametrize(("translated", "uncertain"), [(True, 0), (False, 3)])
def test_a_foreign_page_nobody_translated_is_not_checked(
    tmp_path: Path, translated: bool, uncertain: int
) -> None:
    (tmp_path / "url.txt").write_text("https://example.org/rice", encoding="utf-8")

    def translate(page: dict[str, Any]) -> dict[str, Any]:
        return {**page, "translated_from": "en"} if translated else page

    rated = rate_list(tmp_path, score=_score, scrape=lambda _: _page("en-US"), translate=translate)

    assert len(rated["uncertain"]) == uncertain


def test_a_translated_page_leaves_nothing_outside_its_folder(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    folder = tmp_path / "draft"
    folder.mkdir()
    (folder / "url.txt").write_text("https://example.org/rice", encoding="utf-8")
    german = {
        "title": "Rahmreis",
        "ingredients": [{"text": line, "item": ""} for line in _page()["ingredients"]],
        "instructions": ["Alles kochen."],
    }
    monkeypatch.chdir(tmp_path)
    monkeypatch.setenv("ANTHROPIC_API_KEY", "test")
    monkeypatch.setenv("DAOLICIOUS_TRANSLATE", "on")
    monkeypatch.setenv("DAOLICIOUS_TRANSLATE_CACHE", str(tmp_path / "shared.sqlite"))
    monkeypatch.setattr(llm_client, "ClaudeClient", lambda **_: FixtureClient(german))

    rated = rate_list(folder, score=_score, scrape=lambda _: _page("en"))

    assert (rated["title"], rated["uncertain"]) == ("Rahmreis", [])
    assert (folder / "translation.sqlite").exists()
    assert [path.name for path in tmp_path.iterdir()] == ["draft"]


@pytest.mark.parametrize("whole", [True, False])
def test_only_what_is_marked_as_a_whole_recipe_is_read_by_the_model(
    tmp_path: Path, whole: bool
) -> None:
    folder = _folder(tmp_path, "2 dl Rahm\n100 g Reis")
    if whole:
        (folder / "whole").touch()
    answer = {
        "is_recipe": True,
        "title": "Rahmreis",
        "ingredients": ["2 dl Rahm", "100 g Re.s"],
        "instructions": [],
        "uncertain": ["100 g Re.s"],
    }

    rated = rate_list(folder, score=_score, client=FixtureClient(answer))

    assert (rated["title"], rated["uncertain"]) == (
        ("Rahmreis", ["100 g Re.s"]) if whole else ("", [])
    )
    assert (folder / "recipe.json").exists() == whole


def test_a_step_that_was_hard_to_read_is_no_ingredient(tmp_path: Path) -> None:
    (_folder(tmp_path, "x") / "whole").touch()
    answer = {
        "is_recipe": True,
        "title": "Rahmreis",
        "ingredients": ["2 dl Rahm", "100 g Re.s"],
        "instructions": ["Den Reis k.chen."],
        "uncertain": ["100 g Re.s", "Den Reis k.chen.", "etwas Gelbes"],
    }

    rated = rate_list(tmp_path, score=_score, client=FixtureClient(answer))

    assert rated["uncertain"] == ["100 g Re.s", "etwas Gelbes"]


@pytest.mark.parametrize(
    ("line", "step", "food", "kept"),
    [
        ("Erdnussöl", "In Erdnussöl anbraten.", "2 EL Öl", True),
        ("rahm", "rahm zugeben", "2 dl Rahm", True),
        ("den reis k.chen", "Wasser salzen. Den Reis k.chen. Servieren.", "100 g Reis", False),
        ("Wasser salzen. Den Reis k.chen.", "Wasser salzen. Den Reis k.chen.", "100 g Reis", False),
    ],
)
def test_only_a_whole_sentence_of_the_steps_is_left_out(
    tmp_path: Path, line: str, step: str, food: str, kept: bool
) -> None:
    (_folder(tmp_path, "x") / "whole").touch()
    answer = {
        "is_recipe": True,
        "title": "Reis",
        "ingredients": [food, "Salz"],
        "instructions": [step],
        "uncertain": [line],
    }

    rated = rate_list(tmp_path, score=_score, client=FixtureClient(answer))

    assert rated["uncertain"] == ([line] if kept else [])


def test_main_names_why_a_page_cannot_be_read(
    tmp_path: Path, capsys: pytest.CaptureFixture[str], monkeypatch: pytest.MonkeyPatch
) -> None:
    (tmp_path / "url.txt").write_text("https://example.org/nothing", encoding="utf-8")

    def nothing(_url: str) -> dict[str, Any]:
        raise RecipeNotFoundError("no recipe")

    monkeypatch.setattr(host_list, "rate_list", lambda folder: rate_list(folder, scrape=nothing))

    assert main(["--dir", str(tmp_path)]) == 1
    assert "Error-Code: no_recipe" in capsys.readouterr().out
