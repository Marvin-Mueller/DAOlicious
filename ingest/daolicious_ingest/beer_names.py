"""Beers that go by their colour alone: "1 Flasche Helles", "Zwiebeln, 5 dl Dunkles".

Without its noun such a beer reads like an adjective of the food next to it, and the line loses
its gluten, alcohol and histamine. So it is written out as "Helles Bier" before anything else
reads the line.
"""

from __future__ import annotations

import re

_COLOUR = r"(?:hell|dunkl)es"
_BEER_RE = re.compile(
    rf"(?<![\w-]){_COLOUR}"
    # A name goes on with a noun ("Helles Sesammus"), so only what cannot be one may follow.
    r"(?=\s*(?:$|[,;:()/+&!*]|[-\u2013]\s|(?:und|oder|sowie|plus|bzw|zum|zur|für|fürs|mit|ohne|nach|à)\b))",
    re.IGNORECASE,
)
# What beer is measured in, right in front of it.
_MEASURE_RE = re.compile(
    r"(?<!\w)(?:flaschen?|fl\.?|dosen?|glas|gläser|büchsen?|krug|krüge|becher|schuss"
    r"|[mdc]?l|(?:milli|dezi|zenti)?liter)\s+$",
    re.IGNORECASE,
)
# "Helles, feines Mehl", "Helles oder dunkles Brot": an adjective that shares its noun.
_SHARES_A_NOUN_RE = re.compile(
    r"\s*(?:,|/|und\b|oder\b|bzw\.?|bis\b)\s*(?:(?:sehr|extra|besonders|leicht|fein|grob)\s+)*"
    r"(?!helles\b|dunkles\b)[a-zäöüß]+es\b"
    r"|\s*(?:,|/|und\b|oder\b|bzw\.?|bis\b)\s*(?:hell|dunkl)es\s+\w"
)
# "Mehl Type 550, helles", "Sesammus (Helles)": behind a neuter food it says which kind.
_KIND_OF_FRONT_RE = re.compile(
    r"(?:mehl|brot|brötchen|baguette|toast|mus|malz|tahini?|miso|karamell|fleisch|öl|bier|pils)"
    rf"(?![a-zäöüß])[^,;()]*[,;(]\s*(?:{_COLOUR}\s*(?:,|/|und|oder)\s*)*$",
    re.IGNORECASE,
)


def beer_written_out(line: str) -> str:
    """*line* with "Bier" behind each "Helles" and "Dunkles" that is one."""
    has_capitals = line != line.lower()

    def written(match: re.Match[str]) -> str:
        front, behind = line[: match.start()], line[match.end() :]
        is_noun = match[0][0].isupper()
        if _MEASURE_RE.search(front):
            # "1 Glas helles, cremiges Sesammus"
            is_beer = is_noun or not _SHARES_A_NOUN_RE.match(behind)
        else:
            is_beer = (
                (is_noun or not has_capitals)
                and not _SHARES_A_NOUN_RE.match(behind)
                and not _KIND_OF_FRONT_RE.search(front)
            )
        if not is_beer:
            return match[0]
        # A capital would tell the parser that this line marks its foods with one.
        return f"{match[0]} {'Bier' if has_capitals else 'bier'}"

    return _BEER_RE.sub(written, line)
