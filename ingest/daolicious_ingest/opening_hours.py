"""opening_hours.py -- OSM ``opening_hours`` into weekly intervals ("open now", stage 1).

Ingest-side: ``markets.py`` parses the text once when markets are loaded, the web app
only compares the stored intervals with the local time (no parsing at runtime).

Only the common forms are read: rules separated by ``;``, weekday ranges and lists
(``Mo-Fr``, ``Mo,We,Fr``), several time spans (``08:00-12:00,13:30-18:30``), ``off`` /
``closed``, ``24/7`` and spans past midnight (``22:00-02:00``). A later rule replaces the
days it names, as in OSM. Public and school holidays (``PH``, ``SH``) are not modelled and
are skipped (the web app applies holidays itself, ``PublicHolidays``); everything else that
cannot be read (months, dates, comments, open ends, fallback rules) makes the result
incomplete, and the app then shows the raw text.

Format: ``[{"day": 0-6, "from": "HH:MM", "to": "HH:MM"}]`` with 0 = Monday; ``to`` may be
``24:00``, and ``to <= from`` means the span runs into the next day.
"""

from __future__ import annotations

import re

# One opening span on a weekday: {"day": 0-6, "from": "HH:MM", "to": "HH:MM"}.
Hours = list[dict[str, int | str]]

DAYS = ("mo", "tu", "we", "th", "fr", "sa", "su")
ALL_DAYS = tuple(range(7))
HOLIDAYS = frozenset({"ph", "sh"})
OFF_WORDS = frozenset({"off", "closed"})
_TIME = re.compile(r"^([01]?\d|2[0-4]):([0-5]\d)$")
_DAY_RANGE = re.compile(r"^([a-z]{2})(?:-([a-z]{2}))?$")
_SELECTOR = re.compile(r"^[A-Za-z]{2}(?:-[A-Za-z]{2})?(?:,[A-Za-z]{2}(?:-[A-Za-z]{2})?)*$")


def _minutes(text: str) -> int | None:
    match = _TIME.match(text.strip())
    if not match:
        return None
    value = int(match.group(1)) * 60 + int(match.group(2))
    return value if value <= 24 * 60 else None


def _clock(minutes: int) -> str:
    return f"{minutes // 60:02d}:{minutes % 60:02d}"


def _days(selector: str) -> tuple[list[int], bool] | None:
    """Weekdays of a selector like ``Mo-Fr,Su,PH`` and whether it named holidays.

    None when a part is not a weekday or holiday (months, dates, ``Su[1]``)."""
    days: list[int] = []
    holidays = False
    for part in selector.lower().split(","):
        if part in HOLIDAYS:
            holidays = True
            continue
        match = _DAY_RANGE.match(part)
        if not match or match.group(1) not in DAYS or (match.group(2) or "mo") not in DAYS:
            return None
        start = DAYS.index(match.group(1))
        end = DAYS.index(match.group(2)) if match.group(2) else start
        # Wraps like "Sa-Mo" (Saturday, Sunday, Monday).
        span = (end - start) % 7
        days.extend((start + i) % 7 for i in range(span + 1))
    return days, holidays


def _spans(text: str) -> list[tuple[int, int]] | None:
    """Time spans like ``08:00-12:00,13:30-18:30``; None when one cannot be read."""
    spans: list[tuple[int, int]] = []
    for part in text.split(","):
        start_text, sep, end_text = part.strip().partition("-")
        start, end = _minutes(start_text), _minutes(end_text)
        if not sep or start is None or end is None or start in {24 * 60, end}:
            return None
        spans.append((start, end))
    return spans


def _rule(rule: str) -> tuple[list[int], list[tuple[int, int]]] | None:
    """Days and spans of one rule (``Mo-Fr 08:00-12:00``, ``Su off``, ``24/7``); no days for
    a holiday-only rule; None when the rule cannot be read."""
    if rule == "24/7":
        return list(ALL_DAYS), [(0, 24 * 60)]
    selector, _, rest = rule.partition(" ")
    if _SELECTOR.match(selector) and selector.lower() not in OFF_WORDS:
        parsed = _days(selector)
        if parsed is None:
            return None
        days, body = parsed[0], rest.strip()
    elif _TIME.match(selector.partition("-")[0]) or selector.lower() in OFF_WORDS:
        days, body = list(ALL_DAYS), rule
    else:
        return None
    if body.lower() in OFF_WORDS:
        return days, []
    if body == "24/7":
        return days, [(0, 24 * 60)]
    spans = _spans(body.replace(" ", "")) if body else None
    return None if spans is None else (days, spans)


def parse(text: str | None) -> tuple[Hours, bool]:
    """Weekly intervals of an OSM ``opening_hours`` text and whether every rule was read.

    An empty text gives ``([], False)``: nothing known, the app shows nothing."""
    raw = (text or "").strip()
    if not raw or "||" in raw or '"' in raw:
        return [], False
    week: dict[int, list[tuple[int, int]]] = {}
    complete = True
    for rule in (r.strip() for r in raw.split(";")):
        if not rule:
            continue
        parsed = _rule(rule)
        if parsed is None:
            complete = False
            continue
        days, spans = parsed  # Holiday-only rules have no days: the raw text keeps them.
        for day in days:
            week[day] = list(spans)
    if not week:
        # Only holiday rules ("PH off"): nothing known about a normal week.
        complete = False
    hours: Hours = [
        {"day": day, "from": _clock(start), "to": _clock(end)}
        for day in sorted(week)
        for start, end in sorted(week[day])
    ]
    return hours, complete
