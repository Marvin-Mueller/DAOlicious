"""The trait golden set runs through the real parser.

The C# golden test (TraitMatcherTests) needs the canonical name the parser produces for each
golden line. It reads them from traits-golden.canonical.tsv next to the golden file. This test
keeps that table in sync with ``parse_ingredient``; regenerate it with

    DAO_UPDATE_GOLDEN=1 pytest tests/test_golden_canonical.py
"""

from __future__ import annotations

import os
from pathlib import Path

from daolicious_ingest.parse_ingredients import parse_ingredient

_GOLDEN_DIR = (
    Path(__file__).parent / ".." / ".." / "tests" / "DAOlicious.Knowledge.Tests" / "Golden"
)
_GOLDEN = _GOLDEN_DIR / "traits-golden.txt"
_TABLE = _GOLDEN_DIR / "traits-golden.canonical.tsv"
_HEADER = "# Generated from traits-golden.txt with parse_ingredient (line <TAB> canonical name)."


def _golden_lines() -> list[str]:
    lines = []
    for line in _GOLDEN.read_text(encoding="utf-8").splitlines():
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        lines.append(line.split("=>")[0].strip())
    return lines


def _expected_table() -> str:
    rows = [f"{line}\t{parse_ingredient(line).name}" for line in _golden_lines()]
    return (
        "\n".join(
            [
                _HEADER,
                *rows,
            ]
        )
        + "\n"
    )


def test_canonical_table_matches_parser() -> None:
    expected = _expected_table()
    if os.environ.get("DAO_UPDATE_GOLDEN") == "1":
        _TABLE.write_text(expected, encoding="utf-8")
    actual = _TABLE.read_text(encoding="utf-8") if _TABLE.is_file() else ""
    assert actual == expected, (
        "traits-golden.canonical.tsv is stale: "
        "run DAO_UPDATE_GOLDEN=1 pytest tests/test_golden_canonical.py"
    )
