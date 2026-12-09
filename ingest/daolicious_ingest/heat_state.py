"""heat_state.py -- Whether a recipe line reaches the plate raw or heated (ADR 0071).

Pollen-related food allergies mostly matter only for raw food: cooking destroys the main
allergens (plan ``docs/plans/pollen-food-fit.md``, stage 2). Whether a line is heated belongs
to the recipe line, not to the ingredient (apple in a muesli versus apple in a cake), so the
ingest decides it here, next to the cooking context, and the C# scorer stores it on flags
that carry a heat-labile trait. The runtime only compares it with the person's settings.

Returns one of these literals (mirrors ``DAOlicious.Domain.HeatState``):

    'heated'  -- every sign says the line is cooked, baked or fried.
    'raw'     -- the line is served raw (garnish, topping, "roh", "nach dem Backen").
    'unknown' -- anything else. Counts as raw: nothing turns heated by guessing.

Rules (in this order):

1. Garnish first, for every context: the line itself or a step that names the ingredient
   says it is raw ("roh", "garnieren", "zum Schluss darüber", "nach dem Backen", "vor dem
   Servieren"). Fresh fruit on a baked tart stays raw.
2. ``raw_topping`` context: raw.
3. ``baking`` and ``searing`` context: heated.
4. ``any`` and ``sauce`` (sauce also covers dressings, dips and marinades, which are usually
   raw): heated only when at least one step names the ingredient and every step naming it
   has a heat verb. A step that only prepares it ("Äpfel schälen und in Spalten schneiden":
   a preparation verb, no heat verb, nothing that mixes or serves it) does not count either
   way. Otherwise unknown.

Pure function, no I/O, no LLM. Deterministic: same input -> same output.
"""

from __future__ import annotations

import re
from collections.abc import Sequence

from daolicious_ingest.cooking_context import BAKING, RAW_TOPPING, SEARING

HEATED = "heated"
RAW = "raw"
UNKNOWN = "unknown"

ALL_HEAT_STATES: tuple[str, ...] = (HEATED, RAW, UNKNOWN)

# Signs that a line is eaten raw. Matched at the start of a word in the lowercased line or
# step; "roh" as a whole word only ("Rohrzucker" is no raw sign, "rohe Äpfel" is).
_RAW_SIGNS = re.compile(
    r"(?<!\w)(?:roh|rohe|roher|rohem|rohen|rohes)(?!\w)"
    r"|(?<!\w)garnier|(?<!\w)garnitur|(?<!\w)dekorier|(?<!\w)verzier"
    r"|(?<!\w)(?:dar[üu]ber|über)streu|(?<!\w)bestreu|(?<!\w)dar[üu]ber\s*geben"
    r"|zum\s+schluss|nach\s+dem\s+backen|vor\s+dem\s+servieren|zum\s+servieren"
    r"|(?<!\w)frisch\s+dar[üu]ber"
)

# Heat verbs as whole words, with any prefix ("an-", "auf-", "mit-", "weich-"): the infinitive,
# the participle and the forms recipes use in steps.
_HEAT_VERB = re.compile(
    r"(?<!\w)\w*?(?:backen|gebacken|bäckt|kochen|gekocht|kocht|köcheln|köchelt|dünsten|gedünstet|"
    r"braten|gebraten|brät|schmoren|geschmort|schmort|rösten|geröstet|röstet|ablöschen|"
    r"garen|gegart|gart|dämpfen|gedämpft|blanchieren|blanchiert|pochieren|pochiert|frittieren|"
    r"frittiert|karamellisieren|karamellisiert)(?!\w)"
)

# A step that only prepares the food: washing, peeling, cutting. It neither heats nor serves it,
# so it does not keep a later "bake it" from counting. A step that also mixes, adds or serves
# ("Apfel reiben und unterheben") is no preparation step.
_PREP_VERB = re.compile(
    r"(?<!\w)\w*?(?:schälen|waschen|putzen|schneiden|würfeln|hacken|entkernen|entsteinen|"
    r"halbieren|vierteln|raspeln|reiben|abtropfen|trocken\s*tupfen)(?!\w)"
)
_USE_WORD = re.compile(
    r"(?<!\w)\w*?(?:heben|mischen|mengen|rühren|geben|legen|teilen|richten|servieren|füllen|"
    r"streuen|essen|pürieren|mixen|marinieren)(?!\w)|(?<!\w)(?:dazu|darauf|darüber|mit|zum|zur)(?!\w)"
)

_SENTENCE_SPLIT = re.compile(r"[.!?;\n]+")
_UMLAUT = str.maketrans({"a": "ä", "o": "ö", "u": "ü"})


def detect_heat(raw_line: str, canonical_name: str, context: str, instructions: Sequence[str]) -> str:
    """Decide the heat state of one recipe line.

    Parameters
    ----------
    raw_line:
        The ingredient line as written ("2 Äpfel, roh gerieben").
    canonical_name:
        The parsed canonical name ("apfel").
    context:
        The cooking context from ``cooking_context.detect_context``.
    instructions:
        All instruction steps of the recipe.

    Returns
    -------
    str
        One of ``ALL_HEAT_STATES``.
    """
    if _RAW_SIGNS.search((raw_line or "").lower()):
        return RAW
    naming = _sentences_naming(canonical_name, instructions)
    if any(_RAW_SIGNS.search(s) for s in naming):
        return RAW
    if context == RAW_TOPPING:
        return RAW
    if context in (BAKING, SEARING):
        return HEATED
    counted = [s for s in naming if not _only_prepares(s)]
    if counted and all(_HEAT_VERB.search(s) for s in counted):
        return HEATED
    return UNKNOWN


def _only_prepares(sentence: str) -> bool:
    """Whether a step only prepares the food (peel, cut) without heating, mixing or serving it."""
    return bool(_PREP_VERB.search(sentence)) and not _HEAT_VERB.search(sentence) and not _USE_WORD.search(sentence)


def _sentences_naming(canonical_name: str, instructions: Sequence[str]) -> list[str]:
    """Step sentences that name the ingredient (its whole name or its head word)."""
    patterns = _mentions(canonical_name)
    if not patterns:
        return []
    return [s for s in _sentences(instructions) if any(p.search(s) for p in patterns)]


def _mentions(canonical_name: str) -> list[re.Pattern[str]]:
    """Patterns for the name, its last word and their umlaut plural ("Äpfel"), at a word start."""
    name = (canonical_name or "").strip().lower()
    if not name:
        return []
    words = {name, name.split()[-1]}
    words |= {_umlaut_last(w) for w in words}
    # Compounds that start with the name count too ("Apfelspalten"): one more step to check
    # can only keep a line from turning heated, never make it heated.
    return [re.compile(r"(?<!\w)" + re.escape(w) + r"\w*") for w in sorted(words)]


def _umlaut_last(word: str) -> str:
    """The word with its last a, o or u as umlaut: "apfel" -> "äpfel", "topf" -> "töpf"."""
    for i in range(len(word) - 1, -1, -1):
        if word[i] in "aou":
            return word[:i] + word[i].translate(_UMLAUT) + word[i + 1 :]
    return word


def _sentences(instructions: Sequence[str]) -> list[str]:
    result: list[str] = []
    for step in instructions or ():
        if not step:
            continue
        result.extend(s.strip() for s in _SENTENCE_SPLIT.split(step.lower()) if s.strip())
    return result
