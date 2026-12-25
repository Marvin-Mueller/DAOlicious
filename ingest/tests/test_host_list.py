"""Rating the ingredient list a host pasted (docs/features/host-guide.md)."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

import pytest

from daolicious_ingest import host_list
from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.host_list import MAX_LINES, lines_of, main, rate_list, title_of
from daolicious_ingest.score_bridge import ScoreBridgeError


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

    assert error.value.code == "too_large"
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
