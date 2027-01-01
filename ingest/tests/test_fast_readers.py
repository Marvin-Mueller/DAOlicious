"""Which readers ask for the fast speed, and when."""

from __future__ import annotations

import contextlib
import json
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest
from PIL import Image

from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.extract_draft import read_inputs
from daolicious_ingest.label_extract import extract_label
from daolicious_ingest.llm_answer import ask_claude
from daolicious_ingest.llm_fixture import streamed
from daolicious_ingest.menu_photo import read_menu
from daolicious_ingest.receipt_extract import extract_receipt
from daolicious_ingest.shopping_list_extract import extract_list


class Client:
    """Keeps the requests; its answer is empty, so the readers find nothing."""

    def __init__(self) -> None:
        self.requests: list[dict[str, Any]] = []
        self.beta = SimpleNamespace(
            messages=SimpleNamespace(create=self._create, stream=streamed(self._create))
        )

    def _create(self, **request: Any) -> Any:
        self.requests.append(request)
        block = SimpleNamespace(type="text", text=json.dumps({}))
        return SimpleNamespace(stop_reason="end_turn", content=[block])


@pytest.mark.parametrize(
    ("read", "speed"),
    [
        (read_inputs, "fast"),
        (extract_label, "fast"),
        (read_menu, "fast"),
        (extract_list, None),
        (extract_receipt, None),
    ],
)
def test_what_may_hide_an_ingredient_is_read_by_the_same_model_but_fast(
    tmp_path: Path, read: Any, speed: str | None
) -> None:
    (tmp_path / "input").mkdir()
    Image.new("RGB", (30, 60), "white").save(tmp_path / "input" / "01.jpg")
    client = Client()

    with contextlib.suppress(DraftError):  # some take an empty answer for "nothing there"
        read(tmp_path, client=client)

    assert [request.get("speed") for request in client.requests] == [speed]


def test_a_model_without_the_fast_speed_is_asked_normally() -> None:
    client = Client()

    ask_claude(client, "claude-haiku-5-5", [], system="", schema={}, fast=True)

    assert "speed" not in client.requests[0]
