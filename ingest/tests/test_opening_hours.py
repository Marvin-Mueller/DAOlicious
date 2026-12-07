"""Tests for opening_hours.py (OSM opening_hours into weekly intervals)."""

from __future__ import annotations

import pytest

from daolicious_ingest import opening_hours


def spans(hours, day):
    return [(h["from"], h["to"]) for h in hours if h["day"] == day]


@pytest.mark.parametrize(
    ("text", "expected", "complete"),
    [
        ("Mo-Sa 08:00-20:00", {0: [("08:00", "20:00")], 5: [("08:00", "20:00")], 6: []}, True),
        (
            "Mo-Fr 08:00-12:00,13:30-18:30; Sa 08:00-16:00; Su off",
            {0: [("08:00", "12:00"), ("13:30", "18:30")], 5: [("08:00", "16:00")], 6: []},
            True,
        ),
        ("Mo,We,Fr 09:00-17:00", {0: [("09:00", "17:00")], 1: [], 4: [("09:00", "17:00")]}, True),
        ("24/7", {d: [("00:00", "24:00")] for d in range(7)}, True),
        ("Mo-Su 22:00-02:00", {3: [("22:00", "02:00")]}, True),
        ("Fr-Mo 10:00-14:00", {4: [("10:00", "14:00")], 0: [("10:00", "14:00")], 2: []}, True),
        ("07:00-22:00", {d: [("07:00", "22:00")] for d in range(7)}, True),
        ("Mo-Sa 08:00-20:00; PH off", {0: [("08:00", "20:00")], 6: []}, True),
        ("Mo-Sa 08:00-20:00; Sa 09:00-17:00", {5: [("09:00", "17:00")]}, True),
        ("Mo-Su,PH 07:00-21:00", {6: [("07:00", "21:00")]}, True),
        ("Mo-Fr 08:00 - 18:00", {0: [("08:00", "18:00")]}, True),
        ("off", {d: [] for d in range(7)}, True),
    ],
)
def test_parse_reads_common_forms(text, expected, complete):
    hours, is_complete = opening_hours.parse(text)
    assert is_complete is complete
    for day, want in expected.items():
        assert spans(hours, day) == want


@pytest.mark.parametrize(
    "text",
    [
        "Mo-Fr 08:00-20:00; Dec 24 08:00-16:00",
        'Mo-Fr 08:00-18:00 "nach Vereinbarung"',
        "Mo-Fr 08:00+",
        "Mo-Fr 08:00-20:00 || Sa 10:00-12:00",
        "Su[1] 10:00-12:00",
        "Mo-Fr 25:00-26:00",
        "sunrise-sunset",
        "Mo-Fr 08:00-20:00, Sa 08:00-17:00",
        "Xx 08:00-12:00",
        "Mo-Fr",
        "PH off",
        "PH 10:00-12:00",
    ],
)
def test_parse_marks_unreadable_rules_incomplete(text):
    _hours, complete = opening_hours.parse(text)
    assert complete is False


def test_parse_keeps_readable_rules_next_to_an_unreadable_one():
    hours, complete = opening_hours.parse("Mo-Sa 08:00-20:00; Dec 24 08:00-16:00")
    assert complete is False
    assert spans(hours, 0) == [("08:00", "20:00")]


@pytest.mark.parametrize("text", [None, "", "   "])
def test_parse_empty_is_unknown(text):
    assert opening_hours.parse(text) == ([], False)
