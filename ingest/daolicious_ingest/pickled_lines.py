"""The name of a whole line with a pickled or soaked vegetable in it.

Apart from pickled_vegetables.py, because the comma lists read here need the spellings, and those
need the vegetables.
"""

from __future__ import annotations

import re
from collections.abc import Callable

from daolicious_ingest.comma_lists import listed_foods
from daolicious_ingest.left_out_words import with_left_out
from daolicious_ingest.pickled_patterns import (
    HOW_PICKLED_RE,
)
from daolicious_ingest.pickled_vegetables import (
    is_understood,
    pickle_in_a_list,
)

_GHERKINS_RE = re.compile(r"(?<![\w-])gurken?(?![\w-])", re.IGNORECASE)


def name_of_pickled_line(
    text: str, written: str, name_of: Callable[[str], str], whole: Callable[[str], str]
) -> str | None:
    """The name of a line with a pickled or soaked vegetable, or None if a food would be lost.

    ``whole`` names a line that is no list. The name is never a choice: each option would be rated
    by its name alone, without what it lies in.
    """
    pickled = pickle_in_a_list(text, written, name_of)
    if pickled is None:
        return None
    name = listed_foods(pickled, name_of) or whole(written)
    return name if is_understood(written, name, name_of) else None


def with_foods_left_out(
    written: str, name: str, name_of: Callable[[str], str], *, is_list: bool
) -> str:
    """The name of a pickled line with every food of ``written`` it lost.

    What the vegetable lies in is left out on purpose: "Gurken, eingelegt in Essig + Reis" lost
    nothing. No choice here either, so "mit oder ohne Butter" has butter.
    """
    if "essiggurke" in name:
        written = _GHERKINS_RE.sub("Essiggurke", written)
    written = HOW_PICKLED_RE.sub(r"\g<said>", written)
    return with_left_out(written, name, name_of, is_list=is_list).replace(" oder ", " und ")
