"""Label photos of unknown products (scanner-label-photo).

Reading the photo (one fake Claude request), rating the checked text like an Open Food Facts
list, the stored source and the refresh rule. No network, no API, no scorer.
"""

from __future__ import annotations

import io
import json
import sqlite3
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest
from PIL import Image

from daolicious_ingest import product_import
from daolicious_ingest.extract_draft import DraftError, main
from daolicious_ingest.label_extract import extract_label, to_label
from daolicious_ingest.llm_fixture import streamed
from daolicious_ingest.products import LACTOSE_FREE_MARK, STATE_NO_INGREDIENTS, STATE_OK

EAN13 = "4006381333931"

ANSWER = {
    "label": True,
    "name": "Tomaten  Sauce\nlaktosefrei",
    "brand": "Demo",
    "quantity": "500 g",
    "serving_size": "Portion\n125 g",
    "ingredients_text": "Tomaten 80 %,\nSalz, Rahm, Laktase",
    "trace_traits": ["Celery", "Unicorn", "Celery"],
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
    Image.new("RGB", (300, 600), "white").save(out, format="JPEG")
    (tmp_path / "input" / "01.jpg").write_bytes(out.getvalue())
    (tmp_path / "kind.txt").write_text("label", encoding="utf-8")
    return tmp_path


def _fake_score(recipe: dict[str, Any]) -> dict[str, Any]:
    assert {line["role"] for line in recipe["ingredients"]} == {"defining"}
    return {"flags": [], "unknown_ingredients": [], "flags_version": 7}


# --- reading the photo -------------------------------------------------------


def test_photo_is_read_with_one_request_into_label_json(tmp_path: Path) -> None:
    folder = _folder(tmp_path)
    client = FakeClient(ANSWER)

    label = extract_label(folder, client=client)

    assert label == {
        "name": "Tomaten Sauce laktosefrei",
        "brand": "Demo",
        "quantity": "500 g",
        "serving": "Portion 125 g",
        "ingredients": "Tomaten 80 %, Salz, Rahm, Laktase",
        "traces": ["Celery"],
    }
    assert json.loads((folder / "label.json").read_text(encoding="utf-8")) == label
    assert len(client.requests) == 1
    request = client.requests[0]
    assert "never guess" in request["system"]
    assert request["messages"][0]["content"][0]["type"] == "image"
    enum = request["output_config"]["format"]["schema"]["properties"]["trace_traits"]["items"]
    assert "Milk" in enum["enum"]


def test_photo_needs_the_key(tmp_path: Path) -> None:
    folder = _folder(tmp_path)

    with pytest.raises(DraftError) as err:
        extract_label(folder, client=None)

    assert err.value.code == "llm_off"
    assert not (folder / "label.json").exists()


def test_a_photo_without_packaging_is_an_error() -> None:
    with pytest.raises(DraftError) as err:
        to_label({**ANSWER, "label": False})

    assert err.value.code == "not_label"


def test_cli_dispatches_label_folders(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    folder = _folder(tmp_path)
    fixture = tmp_path / "answer.json"
    fixture.write_text(json.dumps(ANSWER), encoding="utf-8")
    monkeypatch.setenv("DAOLICIOUS_LLM_FIXTURE", str(fixture))

    assert main(["--dir", str(folder)]) == 0
    assert (folder / "label.json").is_file()
    assert not (folder / "draft.json").exists()


# --- rating the checked text --------------------------------------------------


def _label_file(tmp_path: Path, **fields: object) -> str:
    path = tmp_path / "label.json"
    label = {"name": "Tomatensauce", "brand": "", "quantity": "", "traces": []} | fields
    path.write_text(json.dumps(label, ensure_ascii=False), encoding="utf-8")
    return str(path)


def _stored(db: str, household: str = "home") -> tuple[Any, ...] | None:
    conn = sqlite3.connect(db)
    try:
        return conn.execute(
            "SELECT name, state, traces_json, lactose_free FROM product_labels"
            " WHERE household_id = ? AND barcode = ?",
            (household, EAN13),
        ).fetchone()
    finally:
        conn.close()


def _off_row(db: str) -> tuple[Any, ...] | None:
    conn = sqlite3.connect(db)
    try:
        return conn.execute(
            "SELECT name, state FROM products WHERE barcode = ?", (EAN13,)
        ).fetchone()
    finally:
        conn.close()


def _import_off(db: str, product: dict[str, Any]) -> None:
    body = json.dumps({"status": 1, "product": product}).encode()
    product_import.import_product(EAN13, db, get=lambda _: (200, body), score=_fake_score)


def test_checked_label_is_rated_like_an_open_food_facts_list(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    path = _label_file(
        tmp_path, name="Rahmsauce laktosefrei", ingredients="Rahm, Salz", traces=["Celery", "x"]
    )

    row = product_import.import_label(EAN13, path, db, score=_fake_score, now=lambda: "2026-12-09")

    assert row["state"] == STATE_OK
    assert row["lines"][0]["raw"] == "Rahm" + LACTOSE_FREE_MARK
    assert _stored(db) == ("Rahmsauce laktosefrei", STATE_OK, '["Celery"]', 1)
    assert _off_row(db) is None


def test_the_serving_read_from_the_label_bounds_each_line(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    seen: list[dict[str, Any]] = []

    def score(recipe: dict[str, Any]) -> dict[str, Any]:
        seen.append(recipe)
        return _fake_score(recipe)

    with_serving = _label_file(tmp_path, ingredients="Tomaten 80 %, Salz", serving="Portion 30 g")
    product_import.import_label(EAN13, with_serving, db, score=score)
    without = _label_file(tmp_path, ingredients="Tomaten 80 %, Salz")
    product_import.import_label(EAN13, without, db, score=score)

    # 80 % of 30 g; salt after the last printed share is bounded by it too.
    assert [line["amount"] for line in seen[0]["ingredients"]] == [24.0, 24.0]
    assert [line["amount"] for line in seen[1]["ingredients"]] == [None, None]


def test_a_label_belongs_to_its_household_only(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    product_import.import_label(
        EAN13,
        _label_file(tmp_path, ingredients="Tomaten"),
        db,
        household="A" * 26,
        score=_fake_score,
    )
    product_import.import_label(
        EAN13, _label_file(tmp_path, name="Andere", ingredients="Rahm"), db, score=_fake_score
    )

    assert _stored(db, "A" * 26)[0] == "Tomatensauce"
    assert _stored(db)[0] == "Andere"
    assert _stored(db, "B" * 26) is None


def test_a_label_without_list_writes_nothing(tmp_path: Path) -> None:
    db = tmp_path / "recipes.db"

    with pytest.raises(ValueError, match="no ingredient list"):
        product_import.import_label(EAN13, _label_file(tmp_path, ingredients=" "), str(db))

    assert not db.exists()


def test_a_label_never_stands_next_to_a_german_list(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    _import_off(db, {"lang": "de", "product_name_de": "Sauce", "ingredients_text_de": "Tomaten"})

    with pytest.raises(ValueError, match="German list"):
        product_import.import_label(
            EAN13, _label_file(tmp_path, ingredients="Rahm"), db, score=_fake_score
        )

    assert _stored(db) is None
    assert _off_row(db) == ("Sauce", STATE_OK)


@pytest.mark.parametrize(
    "product",
    [
        {"lang": "fr", "ingredients_text": "Tomates, sel", "product_name": "Sauce"},
        {"product_name": "Sauce"},
        {"lang": "de", "product_name_de": "Sauce", "ingredients_text_de": "Tomaten"},
    ],
    ids=["other-language", "no-ingredients", "german-list"],
)
def test_a_refresh_never_touches_a_label_row(tmp_path: Path, product: dict[str, Any]) -> None:
    db = str(tmp_path / "recipes.db")
    product_import.import_label(
        EAN13, _label_file(tmp_path, ingredients="Tomaten, Salz"), db, score=_fake_score
    )

    _import_off(db, product)

    assert _stored(db)[:2] == ("Tomatensauce", STATE_OK)
    assert _off_row(db)[0] == "Sauce"


def test_a_refresh_still_replaces_an_open_food_facts_row(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")
    _import_off(db, {"lang": "de", "ingredients_text_de": "Salz"})

    _import_off(db, {"product_name": "Salz"})

    assert _off_row(db)[1] == STATE_NO_INGREDIENTS


def test_cli_passes_the_household(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    seen: list[dict[str, Any]] = []

    def fake(code: str, path: str, db: str, **kwargs: Any) -> dict[str, Any]:
        seen.append(kwargs)
        return {"barcode": code, "state": STATE_OK, "coverage": 1.0}

    monkeypatch.setattr(product_import, "import_label", fake)
    args = [EAN13, "--label", "label.json", "--db", str(tmp_path / "x.db")]

    assert product_import.main([*args, "--household", "C" * 26]) == 0
    assert product_import.main(args) == 0
    assert seen == [{"household": "C" * 26}, {"household": "home"}]
