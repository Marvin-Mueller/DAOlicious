"""The name of a whole line with a pickled or soaked vegetable in it.

Apart from pickled_vegetables.py, because the comma lists read here need the spellings, and those
need the vegetables.
"""

from __future__ import annotations

from collections.abc import Callable

from daolicious_ingest.comma_lists import listed_foods
from daolicious_ingest.pickled_vegetables import is_understood, pickle_in_a_list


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
