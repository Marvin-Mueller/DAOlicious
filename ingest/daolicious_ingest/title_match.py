"""Does an ingredient line name the dish? Title matching and soup bases.

Split from ``structural_role``: the title match is a hard 'defining' signal, and a broth
is the dish only in a soup. Both read names and titles only, no amounts.
"""

from __future__ import annotations

from collections.abc import Sequence

from daolicious_ingest.name_mentions import head_parts, starts_a_word
from daolicious_ingest.pickled_vegetables import (
    foods_of_pickled_line,
    is_fresh,
    pickled_vegetable,
)
from daolicious_ingest.spellings import without_kept_state

# Minimum stem length for prefix-based title matching.  Prevents short words
# like "ei" (2) or "öl" (2) from producing false positives — a candidate stem
# must be at least this many characters long before we check whether it appears
# as a substring of the recipe title.
_MIN_STEM_LENGTH = 4


# ─── Title matching ──────────────────────────────────────────────────────────


def ingredient_matches_title(canonical_name: str, title: str, others: Sequence[str] = ()) -> bool:
    """Return True if the ingredient name (or its stem) appears in the recipe title.

    Matching strategy
    -----------------
    1. Normalise both strings to lowercase; a meat goes without how it is kept.
    2. Exact substring check: if ``name_lower`` is a substring of ``title_lower``,
       return True immediately.
    3. Prefix scan: iterate over all prefixes of ``name_lower`` from the full
       length down to ``_MIN_STEM_LENGTH``.  Return True as soon as any prefix
       appears as a substring of the (hyphen-normalised) title.  This handles
       German compound nouns such as:
         - "erdbeere"  → stem "erdbeer" matches "erdbeer-holunderblüten-marmelade"
         - "holunderblütendolde" → prefix "holunderblüten" matches the same title
    4. Head word and compound parts: the last word of the name and the trailing parts of
       that word ("lachs" for "geräucherter lachs", "crevetten" for "riesencrevetten",
       "plätzli" for "schweinsplätzli") match where a title word starts with them, unless
       they also name another line of the recipe (``others``, see
       ``name_mentions.head_parts``).
    5. Return False if nothing matches.

    A pickled vegetable matches only where a title word starts with the vegetable itself.

    Short-word guard
    ----------------
    Prefixes shorter than ``_MIN_STEM_LENGTH`` (4 chars) are never tested, so
    single-syllable words like "ei" or "öl" cannot fire on unrelated titles.

    Parameters
    ----------
    canonical_name:
        The ingredient's canonical name as stored (lowercase or mixed case).
    title:
        The recipe title (any case).
    others:
        The canonical names of the other lines of the recipe.

    Returns
    -------
    bool
    """
    if not canonical_name or not title:
        return False

    name_lower = without_kept_state(canonical_name.lower())

    # Short-word guard: names shorter than _MIN_STEM_LENGTH are never matched as
    # substrings because a 2-3 character sequence would hit too many unrelated words.
    if len(name_lower) < _MIN_STEM_LENGTH:
        return False

    # Normalise the title: lowercase, hyphens stripped so that compound words like
    # "Erdbeer-Holunderblüten-Marmelade" become "erdbeerholunderblütenmarmelade".
    title_norm = title.lower().replace("-", "")
    title_orig = title.lower()

    if vegetable := pickled_vegetable(name_lower):
        return _pickled_matches_title(*vegetable, title_orig, others)
    if foods := foods_of_pickled_line(name_lower):
        return any(ingredient_matches_title(food, title, others) for food in foods)

    # Step 1: exact substring against the original title, hyphens included.
    # Step 2: longest-prefix scan — try progressively shorter prefixes down to
    # _MIN_STEM_LENGTH characters.  Returns True as soon as any prefix is found
    # as a substring of the normalised title.
    stems = range(len(name_lower), _shortest_stem(name_lower) - 1, -1)
    if name_lower in title_orig or any(name_lower[:length] in title_norm for length in stems):
        return True

    # Step 3: head word and compound parts at the start of a title word.
    return any(p.search(title_orig) for p in starts_a_word(head_parts(name_lower, others)))


def _pickled_matches_title(named: str, bare: str, title: str, others: Sequence[str]) -> bool:
    """ "Zwiebelkuchen" is about its fresh onions, if it has any, not about pickled ones on top."""
    rest = [o.lower() for o in others if o]
    fresh = [o for o in rest if not pickled_vegetable(o) and is_fresh(o, bare)]
    words = [named, bare, *head_parts(named, others)]
    if fresh and "eingelegt" not in title:
        # "Perlzwiebel-Tarte" still names the pickled ones, "Zwiebelkuchen" does not.
        words = [] if any(named in o for o in fresh) or named == bare else [named]
    return any(p.search(title) for p in starts_a_word(words))


def _shortest_stem(name: str) -> int:
    """Shortest prefix of ``name`` that may stand for it in a title.

    The front of a broth compound names what the broth is made from, and in a title that
    is the food itself: "Gemüselasagne" is about the vegetables, not about a spoonful of
    "Gemüsebrühe". So a broth's prefix must keep its broth word ("hühnerbrüh" still
    matches "Hühnerbrühsuppe").
    """
    if not is_broth(name):
        return _MIN_STEM_LENGTH
    for root in _BROTH_ROOTS:
        at = name.find(root)
        if at > 0:
            return max(_MIN_STEM_LENGTH, at + len(root))
    return _MIN_STEM_LENGTH


# Broth and stock lines, and titles of dishes that are mostly broth (de, en, es, it).
_BROTH_PARTS: tuple[str, ...] = (
    "brühe",
    "bouillon",
    "dashi",
    "broth",
    "brodo",
    "caldo",
    "consommé",
)
_BROTH_ENDS: tuple[str, ...] = (
    "fond",
    "stock",
    "suppenwürfel",
    "brühpulver",
    "brühwürfel",
    "brühpaste",
    "brühkonzentrat",
)
# The part of each broth word a title prefix must keep: the root, so "brüh" covers
# "Gemüsebrühe", "Gemüsebrühpulver" and "Hühnerbrühwürfel" alike.
_BROTH_ROOTS: tuple[str, ...] = (
    "brüh",
    "bouillo",
    "dashi",
    "broth",
    "brod",
    "cald",
    "consomm",
    "fond",
    "stock",
    "suppenwürfel",
)
_SOUP_WORDS: tuple[str, ...] = (
    "suppe",
    "eintopf",
    "ramen",
    "pho",
    "udon",
    "bouillon",
    "brühe",
    "minestrone",
    "borschtsch",
    "soup",
    "stew",
    "broth",
    "sopa",
    "caldo",
    "brodo",
    "zuppa",
)


def is_broth(canonical_name: str) -> bool:
    """True for broth, stock and their powders, cubes and pastes ("hühnerbrühwürfel").

    Only whole broth words and endings count: "fond" inside "schokoladenfondant" or
    "käsefondue" is no broth.
    """
    name = canonical_name.lower()
    return any(p in name for p in _BROTH_PARTS) or name.endswith(_BROTH_ENDS)


def is_soup_base(canonical_name: str, title: str) -> bool:
    """True when the line is broth or stock and the title names a soup or stew.

    In a soup the broth carries the dish ("Ramen": without the broth there is no ramen),
    so a broth that cannot be replaced must make the recipe Red, not "leave it out".
    Elsewhere a splash of stock stays a supporting line.
    """
    name = canonical_name.lower()
    words = title.lower().replace("-", " ").split()
    return is_broth(name) and any(
        w.startswith(_SOUP_WORDS) or w.endswith(_SOUP_WORDS) for w in words
    )
