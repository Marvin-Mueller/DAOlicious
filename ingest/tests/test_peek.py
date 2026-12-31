"""What a link leads to, before it is added (peek.py)."""

from __future__ import annotations

import base64
import io
import json
from typing import Any

import pytest
from PIL import Image

from daolicious_ingest import peek
from daolicious_ingest.scrape_web import RecipeNotFoundError

URL = "https://example.org/suppe"


def _png(width: int, height: int) -> bytes:
    out = io.BytesIO()
    Image.new("RGBA", (width, height), "orange").save(out, format="PNG")
    return out.getvalue()


def _recipe(**extra: Any) -> dict[str, Any]:
    return {"title": "Suppe", "ingredients": ["1 Kürbis", "Salz"], **extra}


def test_peek_names_the_recipe_and_shrinks_its_picture() -> None:
    found = peek.peek(
        URL,
        scrape=lambda _: _recipe(image_url="https://example.org/s.png", total_time_minutes=40),
        fetch_image=lambda _: _png(2000, 1000),
    )

    assert (found["title"], found["ingredients"], found["minutes"]) == ("Suppe", 2, 40)
    head, data = found["image"].split(",")
    assert head == "data:image/jpeg;base64"
    with Image.open(io.BytesIO(base64.b64decode(data))) as image:
        assert image.size == (720, 360)


@pytest.mark.parametrize("answer", [b"no picture", OSError("gone")])
def test_a_missing_picture_leaves_the_rest(answer: bytes | OSError) -> None:
    def fetch(_: str) -> bytes:
        if isinstance(answer, OSError):
            raise answer
        return answer

    found = peek.peek(URL, scrape=lambda _: _recipe(image_url="https://x.org/a"), fetch_image=fetch)

    assert found["image"] is None
    assert found["title"] == "Suppe"


def test_a_huge_picture_is_not_decoded(monkeypatch: pytest.MonkeyPatch) -> None:
    monkeypatch.setattr(peek, "MAX_PIXELS", 99)
    assert peek.small_picture(_png(10, 10)) is None


def test_cli_prints_one_line(
    monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    monkeypatch.setattr(peek, "peek", lambda _: {"title": "Süppchen"})
    assert peek.main([URL]) == 0
    line = capsys.readouterr().out.strip()
    assert json.loads(line.removeprefix("Peek: ")) == {"title": "Süppchen"}


def test_cli_names_the_reason(
    monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    def fail(_: str) -> dict[str, Any]:
        raise RecipeNotFoundError("nothing here")

    monkeypatch.setattr(peek, "peek", fail)
    assert peek.main([URL]) == 1
    assert "Error-Code: no_recipe" in capsys.readouterr().out
