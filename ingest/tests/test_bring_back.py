"""Drafting a missed dish and its next version (docs/features/bring-back.md)."""

from __future__ import annotations

import json
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest

from daolicious_ingest import bring_back, dish_draft
from daolicious_ingest.extract_draft import DraftError, extract
from daolicious_ingest.score_bridge import ScoreBridgeError

LASAGNE: dict[str, Any] = {
    "is_recipe": True,
    "title": "Lasagne",
    "ingredients": ["250 g Lasagneblätter", "200 ml Sahne"],
    "instructions": ["Schichten.", "Backen."],
    "servings": None,
    "uncertain": [],
    "changes": ["Kürbis statt Tomate."],
}
FIXED = {**LASAGNE, "ingredients": ["250 g glutenfreie Lasagneblätter", "200 ml Hafersahne"]}
CREAM = {
    "display_name": "Sahne",
    "histamine_class": "WellTolerated",
    "lactose": "High",
    "contains": ["Milk"],
    "suggested_substitution": {
        "to_display": "Laktosefreie Sahne",
        "remaining": {"lactose": "None", "contains": ["Milk"]},
    },
}


class Answers:
    """Gives one answer after the other and records the prompts."""

    def __init__(self, *answers: dict[str, Any]) -> None:
        self.prompts: list[str] = []
        self.options: list[dict[str, Any]] = []
        self._answers = list(answers)
        self.beta = SimpleNamespace(messages=SimpleNamespace(create=self._create))

    def with_options(self, **options: Any) -> Answers:
        self.options.append(options)
        return self

    def _create(self, **kwargs: Any) -> Any:
        self.prompts.append(kwargs["messages"][0]["content"][0]["text"])
        block = SimpleNamespace(type="text", text=json.dumps(self._answers.pop(0)))
        return SimpleNamespace(stop_reason="end_turn", content=[block])


def _folder(tmp_path: Path, **request: Any) -> Path:
    (tmp_path / "generate.json").write_text(json.dumps(request), encoding="utf-8")
    return tmp_path


def _rating(monkeypatch: pytest.MonkeyPatch, *flags: list[dict[str, Any]]) -> None:
    rounds = iter(flags)
    monkeypatch.setattr(dish_draft, "rate_draft", lambda _: {"flags": next(rounds)})


def test_a_fitting_draft_takes_one_request(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    _rating(monkeypatch, [])
    client = Answers(LASAGNE)
    draft = extract(_folder(tmp_path, dish="Lasagne", avoid=["lactose"], servings=3), client=client)
    assert draft["source_kind"] == "generated"
    assert draft["servings"] == 3
    stored = json.loads((tmp_path / "draft.json").read_text(encoding="utf-8"))
    assert stored["changes"] == ["Kürbis statt Tomate."]
    assert len(client.prompts) == 1
    assert '"Lasagne"' in client.prompts[0]
    assert "lactose-free" in client.prompts[0]


def test_clashing_lines_go_back_once_with_the_known_substitute(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    _rating(monkeypatch, [CREAM], [])
    client = Answers(LASAGNE, FIXED)
    draft = extract(_folder(tmp_path, dish="Lasagne", avoid=["lactose"]), client=client)
    assert draft["ingredients"] == FIXED["ingredients"]
    assert "Sahne does not fit" in client.prompts[1]
    assert "A substitute that fits: Laktosefreie Sahne." in client.prompts[1]


def test_the_correction_ends_before_the_job_does(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    _rating(monkeypatch, [CREAM], [])
    clock = iter([0.0, 59.0, 100.0])  # start, first answer, after rating it
    monkeypatch.setattr(dish_draft, "time", SimpleNamespace(monotonic=lambda: next(clock)))
    client = Answers(LASAGNE, FIXED)
    extract(_folder(tmp_path, dish="Lasagne", avoid=["lactose"]), client=client)
    assert client.options == [{"timeout": 60.0, "max_retries": 0}]


def test_the_first_draft_stands_when_no_time_is_left(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    _rating(monkeypatch, [CREAM])
    clock = iter([0.0, 59.0, 161.0])
    monkeypatch.setattr(dish_draft, "time", SimpleNamespace(monotonic=lambda: next(clock)))
    client = Answers(LASAGNE)
    draft = extract(_folder(tmp_path, dish="Lasagne", avoid=["lactose"]), client=client)
    assert draft["ingredients"] == LASAGNE["ingredients"]


def test_a_correction_that_is_no_better_is_dropped(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    _rating(monkeypatch, [CREAM], [CREAM])
    client = Answers(LASAGNE, FIXED)
    draft = extract(_folder(tmp_path, dish="Lasagne", avoid=["lactose"]), client=client)
    assert draft["ingredients"] == LASAGNE["ingredients"]


def test_the_first_draft_stands_when_the_rating_fails(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    def broken(_: dict[str, Any]) -> dict[str, Any]:
        raise ScoreBridgeError("no CLI")

    monkeypatch.setattr(dish_draft, "rate_draft", broken)
    draft = extract(_folder(tmp_path, dish="Lasagne", avoid=["lactose"]), client=Answers(LASAGNE))
    assert draft["title"] == "Lasagne"


def test_the_next_version_names_what_was_missing(tmp_path: Path) -> None:
    client = Answers(LASAGNE)
    folder = _folder(
        tmp_path,
        dish="Lasagne",
        avoid=[],
        previous={"title": "Lasagne", "ingredients": ["1 Kürbis"], "instructions": ["Backen."]},
        missing=["creaminess", "nonsense"],
        note="zu\ntrocken",
        earlier=[{"missing": ["colour"], "note": None}],
    )
    extract(folder, client=client)
    prompt = client.prompts[0]
    assert "1 Kürbis" in prompt
    assert 'creaminess and richness; in their words: "zu trocken"' in prompt
    assert "nonsense" not in prompt
    assert "Missing in versions before that, oldest first:\nthe typical colour" in prompt


def test_clashes_count_what_is_certain_only() -> None:
    def names(avoid: list[str], **load: Any) -> int:
        return len(bring_back.clashes({"flags": [{"display_name": "x", **load}]}, avoid))

    assert names(["histamine"], histamine_class="Avoid") == 1
    assert names(["histamine"], histamine_class="Uncertain") == 1
    assert names(["histamine"], histamine_class="Uncertain", freshness_dependent=True) == 0
    assert names(["lactose"], lactose="Low") == 0
    assert names(["lactose-strict"], lactose="Low") == 1
    assert names(["trait:Gluten"], contains=["Gluten"]) == 1
    assert names(["trait:Gluten"], may_contain=["Gluten"]) == 0
    assert names(["lactose"], histamine_class="Avoid") == 0


@pytest.mark.parametrize("request_data", [{"dish": "  "}, {"dish": None}])
def test_without_a_dish_there_is_no_version(tmp_path: Path, request_data: dict[str, Any]) -> None:
    with pytest.raises(DraftError) as err:
        extract(_folder(tmp_path, **request_data), client=Answers(LASAGNE))
    assert err.value.code == "no_version"


def test_no_dish_behind_the_name(tmp_path: Path) -> None:
    client = Answers({**LASAGNE, "is_recipe": False})
    with pytest.raises(DraftError) as err:
        extract(_folder(tmp_path, dish="Stuhl", avoid=[]), client=client)
    assert err.value.code == "no_version"
