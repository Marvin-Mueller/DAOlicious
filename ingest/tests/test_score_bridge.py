"""Tests for score_bridge.py.

Tests use a mocked subprocess -- no real dotnet required.
An optional end-to-end test checks the built CLI (skipped when not available).
"""

from __future__ import annotations

import json
from pathlib import Path
from unittest.mock import MagicMock, patch

import pytest

from daolicious_ingest.score_bridge import (
    ScoreBridgeError,
    cli_binary_dir,
    nutrition_table_path,
    score_recipe,
)

# ---------------------------------------------------------------------------
# Fixtures
# ---------------------------------------------------------------------------

SAMPLE_INPUT = {
    "id": "chefkoch-12345",
    "title": "Shakshuka",
    "source_url": "https://www.chefkoch.de/shakshuka",
    "ingredients": [
        {
            "raw": "4 Tomaten",
            "canonical_name": "tomate",
            "amount": 4.0,
            "unit": "Stück",
            "role": "defining",
        }
    ],
}

SAMPLE_OUTPUT = {
    "id": "chefkoch-12345",
    "title": "Shakshuka",
    "source_url": "https://www.chefkoch.de/shakshuka",
    "verdict": 2,
    "verdict_name": "Red",
    "has_unfixable_core": True,
    "ingredients": [
        {
            "raw": "4 Tomaten",
            "canonical_name": "tomate",
            "amount": 4.0,
            "unit": "Stück",
            "role": "defining",
        }
    ],
    "flags": [
        {
            "display_name": "Tomate",
            "role": "defining",
            "histamine_class": "Avoid",
            "mechanisms": ["HighHistamineContent", "HistamineLiberator"],
            "freshness_dependent": False,
            "lactose": "None",
            "suggested_substitution": None,
        }
    ],
}


# ---------------------------------------------------------------------------
# Mocked subprocess tests
# ---------------------------------------------------------------------------


class TestScoreBridgeMocked:
    def test_calls_subprocess_with_json_input(self):
        """score_recipe sends the input dict as JSON to the CLI's stdin."""
        mock_result = MagicMock()
        mock_result.returncode = 0
        mock_result.stdout = json.dumps(SAMPLE_OUTPUT)
        mock_result.stderr = ""

        with patch("subprocess.run", return_value=mock_result) as mock_run:
            score_recipe(SAMPLE_INPUT, cli_cmd=["dotnet", "run", "--project", "fake"])

        # Subprocess was called exactly once
        mock_run.assert_called_once()
        call_kwargs = mock_run.call_args

        # input argument contains the input dict as JSON
        input_arg = call_kwargs.kwargs.get("input") or (
            call_kwargs.args[1] if len(call_kwargs.args) > 1 else None
        )
        if input_arg is None:
            # Fallback: input is in kwargs
            input_arg = call_kwargs.kwargs["input"]
        parsed_input = json.loads(input_arg)
        assert parsed_input["id"] == "chefkoch-12345"
        assert parsed_input["title"] == "Shakshuka"

    def test_sighi_cache_from_environment(self, monkeypatch):
        """Without an explicit path, DAOLICIOUS_SIGHI_CACHE is passed to the CLI."""
        mock_result = MagicMock(returncode=0, stdout=json.dumps(SAMPLE_OUTPUT), stderr="")
        monkeypatch.setenv("DAOLICIOUS_SIGHI_CACHE", "/tmp/demo.json")
        monkeypatch.delenv("DAOLICIOUS_NUTRITION_TABLE", raising=False)
        with patch("subprocess.run", return_value=mock_result) as mock_run:
            score_recipe(SAMPLE_INPUT, cli_cmd=["fake"])
        assert mock_run.call_args.args[0] == ["fake", "--sighi-cache", "/tmp/demo.json"]

    def test_no_sighi_argument_without_environment(self, monkeypatch):
        """Production leaves the variable unset: the CLI uses its default path."""
        mock_result = MagicMock(returncode=0, stdout=json.dumps(SAMPLE_OUTPUT), stderr="")
        monkeypatch.delenv("DAOLICIOUS_SIGHI_CACHE", raising=False)
        monkeypatch.delenv("DAOLICIOUS_NUTRITION_TABLE", raising=False)
        with patch("subprocess.run", return_value=mock_result) as mock_run:
            score_recipe(SAMPLE_INPUT, cli_cmd=["fake"])
        assert mock_run.call_args.args[0] == ["fake"]

    def test_nutrition_table_from_environment(self, monkeypatch):
        """DAOLICIOUS_NUTRITION_TABLE (demo, E2E) is passed on as --nutrition-table (ADR 0031)."""
        mock_result = MagicMock(returncode=0, stdout=json.dumps(SAMPLE_OUTPUT), stderr="")
        monkeypatch.delenv("DAOLICIOUS_SIGHI_CACHE", raising=False)
        monkeypatch.setenv("DAOLICIOUS_NUTRITION_TABLE", "/tmp/foods.json")
        with patch("subprocess.run", return_value=mock_result) as mock_run:
            score_recipe(SAMPLE_INPUT, cli_cmd=["fake"])
        assert mock_run.call_args.args[0] == ["fake", "--nutrition-table", "/tmp/foods.json"]

    def test_returns_parsed_output_dict(self):
        """score_recipe returns the parsed output dict."""
        mock_result = MagicMock()
        mock_result.returncode = 0
        mock_result.stdout = json.dumps(SAMPLE_OUTPUT)
        mock_result.stderr = ""

        with patch("subprocess.run", return_value=mock_result):
            result = score_recipe(SAMPLE_INPUT, cli_cmd=["fake"])

        assert result["id"] == "chefkoch-12345"
        assert result["verdict"] == 2
        assert result["verdict_name"] == "Red"
        assert result["has_unfixable_core"] is True
        assert len(result["flags"]) == 1
        assert result["flags"][0]["histamine_class"] == "Avoid"

    def test_nonzero_exit_raises_score_bridge_error(self):
        """Non-zero CLI exit raises ScoreBridgeError with stderr in the message."""
        mock_result = MagicMock()
        mock_result.returncode = 1
        mock_result.stdout = ""
        mock_result.stderr = "Error: invalid ingredient"

        with (
            patch("subprocess.run", return_value=mock_result),
            pytest.raises(ScoreBridgeError) as exc_info,
        ):
            score_recipe(SAMPLE_INPUT, cli_cmd=["fake"])

        assert "invalid ingredient" in str(exc_info.value) or "1" in str(exc_info.value)

    def test_invalid_json_output_raises(self):
        """Invalid JSON output from the CLI raises an exception."""
        mock_result = MagicMock()
        mock_result.returncode = 0
        mock_result.stdout = "this is not json"
        mock_result.stderr = ""

        with patch("subprocess.run", return_value=mock_result), pytest.raises(json.JSONDecodeError):
            score_recipe(SAMPLE_INPUT, cli_cmd=["fake"])

    def test_empty_flags_for_green_recipe(self):
        """A Green recipe has empty flags."""
        green_output = {
            "id": "id-green",
            "title": "Green",
            "source_url": "http://x",
            "verdict": 0,
            "verdict_name": "Green",
            "has_unfixable_core": False,
            "ingredients": [],
            "flags": [],
        }
        mock_result = MagicMock()
        mock_result.returncode = 0
        mock_result.stdout = json.dumps(green_output)
        mock_result.stderr = ""

        with patch("subprocess.run", return_value=mock_result):
            result = score_recipe(
                {"id": "id-green", "title": "Green", "source_url": "http://x", "ingredients": []},
            )

        assert result["verdict"] == 0
        assert result["flags"] == []


# ---------------------------------------------------------------------------
# Optional end-to-end test (skipped when CLI is not available)
# ---------------------------------------------------------------------------

_CLI_BASE = cli_binary_dir(Path(__file__).resolve().parents[2], {}) / "DAOlicious.Ingest.Cli"


def _cli_available() -> bool:
    """Check whether the built Ingest.Cli binary is present."""
    return _CLI_BASE.is_file() or Path(str(_CLI_BASE) + ".exe").is_file()


@pytest.mark.skipif(not _cli_available(), reason="Built CLI not available")
def test_e2e_score_recipe_with_real_cli(tmp_path):
    """End-to-end: real built CLI with a Tomate recipe -> Red verdict."""
    cli_path = str(_CLI_BASE) if _CLI_BASE.is_file() else str(_CLI_BASE) + ".exe"
    sighi_cache = str(Path(__file__).parent / ".." / ".." / "data" / "sighi-demo.json")

    result = score_recipe(
        SAMPLE_INPUT,
        cli_cmd=[cli_path, "--sighi-cache", sighi_cache],
    )

    assert result["verdict"] == 2
    assert result["has_unfixable_core"] is True


class TestNutritionTablePath:
    """One decision for the food table (ADR 0031): env, else the repo cache, else none."""

    def test_environment_wins(self, tmp_path):
        (tmp_path / "data").mkdir()
        (tmp_path / "data" / "nutrition-cache.json").write_text("{}")
        env = {"DAOLICIOUS_NUTRITION_TABLE": "/x/demo.json"}
        assert nutrition_table_path(tmp_path, env) == "/x/demo.json"

    def test_repo_cache_when_present(self, tmp_path):
        (tmp_path / "data").mkdir()
        cache = tmp_path / "data" / "nutrition-cache.json"
        cache.write_text("{}")
        assert nutrition_table_path(tmp_path, {}) == str(cache)

    def test_none_without_cache_never_the_demo(self, tmp_path):
        (tmp_path / "data").mkdir()
        (tmp_path / "data" / "nutrition-demo.json").write_text("{}")
        assert nutrition_table_path(tmp_path, {}) is None
