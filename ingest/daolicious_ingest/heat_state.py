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
3. A step that names the ingredient and uses it without heating it ("auf den Teig legen" after
   the base is baked blind, "restlichen Apfel dazu essen"): unknown, for every context.
4. ``baking`` and ``searing`` context: heated (no naming step, or only steps that heat or
   prepare it).
5. ``any`` and ``sauce`` (sauce also covers dressings, dips and marinades, which are usually
   raw): heated only when at least one step names the ingredient and every step naming it
   heats it. A step heats it with a heat verb, by putting it into or onto a dough, form or
   tray that a later step bakes ("Äpfel darauf verteilen" ... "40 Minuten backen"), or by only
   preparing it when the very next step goes on with it and heats ("Birnen schälen und
   würfeln. Mit Zucker weich köcheln."). Any other step that only prepares it ("schälen und
   schneiden") counts neither way. Otherwise unknown.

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

# Putting the food into or onto what is baked next ("auf dem Teig verteilen", "in die Form").
_INTO_DISH = re.compile(
    r"(?<!\w)(?:teig|form|backform|springform|auflaufform|blech|backblech|boden|darauf|darin)\w*"
)
_BAKE = re.compile(r"(?<!\w)\w*?(?:backen|bäckt)(?!\w)")
# A step that goes on with what the previous step prepared, without naming it again.
_CARRY_ON = re.compile(r"(?:mit|alles|zusammen|dann|danach|anschliessend|anschließend)(?!\w)")

_SENTENCE_SPLIT = re.compile(r"[.!?;\n]+")
_UMLAUT = str.maketrans({"a": "ä", "o": "ö", "u": "ü"})


def detect_heat(
    raw_line: str, canonical_name: str, context: str, instructions: Sequence[str]
) -> str:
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
    sentences = _sentences(instructions)
    patterns = _mentions(canonical_name)
    naming = [
        i for i, sentence in enumerate(sentences) if any(p.search(sentence) for p in patterns)
    ]
    if any(_RAW_SIGNS.search(sentences[i]) for i in naming):
        return RAW
    if context == RAW_TOPPING:
        return RAW
    verdicts = [_step_heats(sentences, i) for i in naming]
    if False in verdicts:
        return UNKNOWN
    if context in (BAKING, SEARING) or True in verdicts:
        return HEATED
    return UNKNOWN


def _step_heats(sentences: list[str], index: int) -> bool | None:
    """Whether the step at *index*, which names the food, heats it (None: only prepares it).

    A step heats the food when it has a heat verb, when it puts the food into or onto a dough,
    form or tray and a later step bakes, or when it only prepares the food and the very next
    step goes on with it ("Mit Zucker und Wasser weich köcheln") and heats.
    """
    sentence = sentences[index]
    if _HEAT_VERB.search(sentence):
        return True
    later = sentences[index + 1 :]
    if _INTO_DISH.search(sentence) and any(_BAKE.search(s) for s in later):
        return True
    if not _only_prepares(sentence):
        return False
    if (
        later
        and _CARRY_ON.match(later[0])
        and _HEAT_VERB.search(later[0])
        and not _RAW_SIGNS.search(later[0])
    ):
        return True
    return None


def _only_prepares(sentence: str) -> bool:
    """Whether a step only prepares the food (peel, cut) without heating, mixing or serving it."""
    return (
        bool(_PREP_VERB.search(sentence))
        and not _HEAT_VERB.search(sentence)
        and not _USE_WORD.search(sentence)
    )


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
