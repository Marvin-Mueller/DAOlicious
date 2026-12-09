"""The golden sets run through the real parser.

The C# golden tests need what the parser makes of each golden line. They read it from a
generated table next to the golden file:

- traits-golden.canonical.tsv (TraitMatcherTests): line, canonical name;
- nutrition-golden.parsed.tsv (NutritionGoldenTests): line, canonical name, amount, unit.

This test keeps both tables in sync with ``parse_ingredient``; regenerate them with

    DAO_UPDATE_GOLDEN=1 pytest tests/test_golden_canonical.py
"""

from __future__ import annotations

import os
from collections.abc import Callable
from pathlib import Path

import pytest

from daolicious_ingest.parse_ingredients import ParsedIngredient, parse_ingredient

_GOLDEN_DIR = (
    Path(__file__).parent / ".." / ".." / "tests" / "DAOlicious.Knowledge.Tests" / "Golden"
)


def _amount(value: float | None) -> str:
    """Invariant text of an amount ("" when absent, no trailing ".0")."""
    if value is None:
        return ""
    return f"{value:g}"


def _canonical_row(parsed: ParsedIngredient) -> list[str]:
    return [parsed.name]


def _nutrition_row(parsed: ParsedIngredient) -> list[str]:
    return [parsed.name, _amount(parsed.amount), parsed.unit or ""]


_TABLES: dict[str, tuple[str, str, Callable[[ParsedIngredient], list[str]]]] = {
    "traits": (
        "traits-golden.txt",
        "traits-golden.canonical.tsv",
        _canonical_row,
    ),
    "nutrition": (
        "nutrition-golden.txt",
        "nutrition-golden.parsed.tsv",
        _nutrition_row,
    ),
}

_HEADERS = {
    "traits": (
        "# Generated from traits-golden.txt with parse_ingredient (line <TAB> canonical name)."
    ),
    "nutrition": (
        "# Generated from nutrition-golden.txt with parse_ingredient "
        "(line <TAB> canonical name <TAB> amount <TAB> unit)."
    ),
}


def _golden_lines(golden: Path) -> list[str]:
    lines = []
    for line in golden.read_text(encoding="utf-8").splitlines():
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        lines.append(line.split("=>")[0].strip())
    return lines


def _expected_table(kind: str) -> str:
    golden, _, row = _TABLES[kind]
    rows = [
        "\t".join([line, *row(parse_ingredient(line))])
        for line in _golden_lines(_GOLDEN_DIR / golden)
    ]
    return "\n".join([_HEADERS[kind], *rows]) + "\n"


@pytest.mark.parametrize("kind", sorted(_TABLES))
def test_generated_table_matches_parser(kind: str) -> None:
    _, table_name, _ = _TABLES[kind]
    table = _GOLDEN_DIR / table_name
    expected = _expected_table(kind)
    if os.environ.get("DAO_UPDATE_GOLDEN") == "1":
        table.write_text(expected, encoding="utf-8")
    actual = table.read_text(encoding="utf-8") if table.is_file() else ""
    assert actual == expected, (
        f"{table_name} is stale: run DAO_UPDATE_GOLDEN=1 pytest tests/test_golden_canonical.py"
    )
