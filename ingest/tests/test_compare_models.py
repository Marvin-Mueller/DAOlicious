"""The comparison of the models has to notice a receipt that was read wrongly."""

from __future__ import annotations

import pytest

from compare_models import PAGES, lost

PAGE = next(page for page in PAGES if page.kind == "receipt")
GOOD = [
    "DORFLADEN",
    "Vollmilch 1.5% 1l 1.65",
    "Ruchbrot 500g 2.80",
    "Cherrytomaten 3.95",
    "Butter mödelig 3.40",
    "Freilandeier 6er 4.20",
    "Sojasauce hell 5.10",
    "Parmesan gerieben 4.75",
    "TOTAL CHF 25.85",
]


def _mistakes(text: str) -> list[str]:
    return lost(PAGE, {"receipt": True, "text": text})


def test_a_receipt_read_well_has_no_mistakes() -> None:
    assert _mistakes("\n".join(GOOD)) == []
    assert (
        _mistakes("\n".join(GOOD).replace("2.80", "2.80 CHF").replace("TOTAL CHF", "Total")) == []
    )


def test_swapped_amounts_are_mistakes() -> None:
    swapped = "\n".join(GOOD).replace("2.80", "x").replace("3.95", "2.80").replace("x", "3.95")

    assert "not as printed: Ruchbrot 500g 2.80" in _mistakes(swapped)
    assert "not as printed: Cherrytomaten 3.95" in _mistakes(swapped)


@pytest.mark.parametrize(("right", "wrong"), [("3.95", "13.95"), ("25.85", "125.85")])
def test_one_more_digit_is_a_mistake(right: str, wrong: str) -> None:
    assert _mistakes("\n".join(GOOD).replace(right, wrong))


@pytest.mark.parametrize(
    "line",
    ["Joghurt 1.20", "Cherrytomaten 3.95", "Rabatt Treuepunkte", "9999 Musterdorf", "4821"],
)
def test_a_line_that_should_not_be_there_is_a_mistake(line: str) -> None:
    assert _mistakes("\n".join([*GOOD, line])) == [f"extra line: {line}"]
