"""The comparison of the models has to notice a receipt that was read wrongly."""

from __future__ import annotations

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


def test_two_swapped_amounts_are_mistakes() -> None:
    swapped = "\n".join(GOOD).replace("2.80", "x").replace("3.95", "2.80").replace("x", "3.95")

    assert "Ruchbrot 500g without its 2.80" in _mistakes(swapped)
    assert "Cherrytomaten without its 3.95" in _mistakes(swapped)


def test_an_invented_or_repeated_line_is_a_mistake() -> None:
    assert len(_mistakes("\n".join([*GOOD, "Joghurt 1.20"]))) == 1
    assert len(_mistakes("\n".join([*GOOD, GOOD[1]]))) == 1


def test_a_private_line_that_comes_back_is_a_mistake() -> None:
    assert _mistakes("\n".join([*GOOD, "Kundenkarte 2099 1234 5678"])) == ["kept 2099 1234 5678"]
