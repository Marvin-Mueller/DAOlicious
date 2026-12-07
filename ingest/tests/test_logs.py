"""Diagnostics go through logging to stderr; stdout stays the protocol the app reads."""

from __future__ import annotations

import pytest

from daolicious_ingest import markets
from daolicious_ingest.logs import get_logger


def test_logger_writes_level_and_message_to_stderr(capsys: pytest.CaptureFixture[str]) -> None:
    get_logger("daolicious_ingest.rerate").warning("re-rating %s failed", "r1")

    captured = capsys.readouterr()
    assert captured.out == ""
    assert "WARNING: re-rating r1 failed" in captured.err


def test_logger_below_package_for_short_names() -> None:
    assert get_logger("custom").name == "daolicious_ingest.custom"
    assert get_logger("daolicious_ingest.markets").name == "daolicious_ingest.markets"


def test_markets_bad_location_on_stderr_only(capsys: pytest.CaptureFixture[str]) -> None:
    code = markets.main(["--lat", "999", "--lon", "0", "--out", "/nonexistent/markets.json"])

    captured = capsys.readouterr()
    assert code == 2
    assert captured.out == ""
    assert "[markets] ERROR: location" in captured.err
