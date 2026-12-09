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
   says it is raw ("roh", "ungekocht", "garnieren", "zum Schluss darüber", "nach dem
   Backen", "nach dem Kochen", "vor dem Servieren"). Fresh fruit on a baked tart stays raw.
2. ``raw_topping`` context: raw.
3. A step that names the ingredient and uses it without heating it ("auf den Teig legen" after
   the base is baked blind, "restlichen Apfel dazu essen"): unknown, for every context. A step
   that names it only inside a compound ("Apfelsaft", "Apfelspalten") can keep it unknown this
   way, but never makes it heated.
4. Every context, ``baking`` and ``searing`` included: heated only when at least one step names
   the ingredient as a whole word and heats it, and no step uses it without heating it. The
   cooking context alone heats nothing (raw berries on a baked base are a baking context too).
   A step heats it with a heat verb that is about it (not one in a "während der Reis kocht,"
   clause), by putting it into or onto a dough, form or tray that one of the next two steps
   bakes ("Äpfel darauf verteilen" ... "40 Minuten backen"; tips and "nach dem Backen" steps
   do not count), or by only preparing it when the very next step goes on with it ("Mit
   Zucker weich köcheln", "Auf dem Teig verteilen" ... "backen") and heats. Any other step
   that only prepares it ("schälen und schneiden") counts neither way. Otherwise unknown.

Pure function, no I/O, no LLM. Deterministic: same input -> same output.
"""

from __future__ import annotations

import re
from collections.abc import Sequence

from daolicious_ingest.cooking_context import RAW_TOPPING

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
    r"|zum\s+schluss|vor\s+dem\s+servieren|zum\s+servieren"
    r"|nach\s+dem\s+(?:backen|kochen|aufkochen|garen|braten|dünsten|köcheln|rösten|abkühlen)"
    r"|(?<!\w)un(?:gekocht|gegart|gebacken|gebraten|erhitzt)"
    r"|(?<!\w)frisch\s+dar[üu]ber"
)

# Heat verbs as whole words, with any prefix ("an-", "auf-", "mit-", "weich-"): the infinitive,
# the participle and the forms recipes use in steps.
_HEAT_VERB = re.compile(
    r"(?<!\w)(?!un)\w*?(?:backen|gebacken|bäckt|kochen|gekocht|kocht|köcheln|köchelt|dünsten|gedünstet|"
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
    r"(?<!\w)(?:teig(?!waren)\w*|(?:back|spring|auflauf|tarte|kuchen|gratin)?form|(?:back)?blech|boden"
    r"|darauf|darin)(?!\w)"
)
_BAKE = re.compile(r"(?<!\w)\w*?(?:backen|bäckt)(?!\w)")
# A step that goes on with what the previous step prepared, without naming it again: it opens
# with "mit", "alles" or "zusammen", or puts it straight into or onto the dish ("Auf dem Teig
# verteilen"). Words that only mark the order ("dann", "danach") are no such sign: "Dann den
# Reis kochen" is about the rice.
_CARRY_ON = re.compile(
    r"(?:mit|alles|zusammen)(?!\w)"
    r"|(?:auf|in|über)\s+(?:den|die|das|dem|der|eine|einen|einem|einer)?\s*"
    r"(?:teig|(?:back|spring|auflauf|tarte|kuchen|gratin)?form|(?:back)?blech|boden)"
)
# A subordinate clause about something else ("Während der Reis kocht, ..."): its heat verb is
# not about the food the main clause names.
_SIDE_CLAUSE = re.compile(r"(?<!\w)(?:während|sobald|solange|wenn)\s+(?!\d)[^,]*,")
# A side remark, not a step of this cooking: "Tipp: Den Boden kann man am Vortag backen."
_ASIDE = re.compile(
    r"^(?:tipp|hinweis|info|variante)(?!\w)|(?<!\w)(?:kann|können|lässt\s+sich)(?!\w)|vortag"
)
# A step that happens after the heat ("Nach dem Backen ...", "Zum Schluss ..."): its bake verb
# does not bake what an earlier step put into the dish.
_AFTER_HEAT = re.compile(r"nach\s+dem\s+\w+|zum\s+schluss|vor\s+dem\s+servieren|zum\s+servieren")
# How many steps after putting the food into the dish may bake it.
_BAKE_WINDOW = 2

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
    whole, compound = _mentions(canonical_name)
    naming = [i for i, sentence in enumerate(sentences) if _names(whole, sentence)]
    in_compound = [
        i for i, sentence in enumerate(sentences) if i not in naming and _names(compound, sentence)
    ]
    if any(_RAW_SIGNS.search(sentences[i]) for i in naming + in_compound):
        return RAW
    if context == RAW_TOPPING:
        return RAW
    steps = [i for i in naming if not _ASIDE.search(sentences[i])]
    verdicts = [_step_heats(sentences, i) for i in steps]
    vetoes = [_step_heats(sentences, i) for i in in_compound if not _ASIDE.search(sentences[i])]
    if False in verdicts or False in vetoes:
        return UNKNOWN
    return HEATED if True in verdicts else UNKNOWN


def _step_heats(sentences: list[str], index: int) -> bool | None:
    """Whether the step at *index*, which names the food, heats it (None: only prepares it).

    A step heats the food when it has a heat verb outside a side clause, when it puts the food
    into or onto a dough, form or tray that one of the next steps bakes, or when it only
    prepares the food and the very next step goes on with it ("Mit Zucker und Wasser weich
    köcheln", "Auf dem Teig verteilen") and heats.
    """
    sentence = sentences[index]
    if _puts_in_heat(sentences, index):
        return True
    if not _only_prepares(sentence):
        return False
    following = index + 1
    if (
        following < len(sentences)
        and _CARRY_ON.match(sentences[following])
        and not _RAW_SIGNS.search(sentences[following])
        and not _ASIDE.search(sentences[following])
        and _puts_in_heat(sentences, following)
    ):
        return True
    return None


def _puts_in_heat(sentences: list[str], index: int) -> bool:
    """Whether this step heats what it handles: a heat verb about it, or into a dish baked next."""
    sentence = sentences[index]
    if _HEAT_VERB.search(_main_clause(sentence)):
        return True
    if not _INTO_DISH.search(sentence):
        return False
    later = [
        s for s in sentences[index + 1 :] if not _AFTER_HEAT.search(s) and not _ASIDE.search(s)
    ]
    return any(_BAKE.search(s) for s in later[:_BAKE_WINDOW])


def _main_clause(sentence: str) -> str:
    """The sentence without side clauses about something else ("während der Reis kocht,")."""
    return _SIDE_CLAUSE.sub(" ", sentence)


def _only_prepares(sentence: str) -> bool:
    """Whether a step only prepares the food (peel, cut) without heating, mixing or serving it."""
    return (
        bool(_PREP_VERB.search(sentence))
        and not _HEAT_VERB.search(_main_clause(sentence))
        and not _USE_WORD.search(sentence)
    )


def _names(patterns: list[re.Pattern[str]], sentence: str) -> bool:
    return any(p.search(sentence) for p in patterns)


def _mentions(canonical_name: str) -> tuple[list[re.Pattern[str]], list[re.Pattern[str]]]:
    """Patterns for the name, its last word and their umlaut plural ("Äpfel").

    The first list matches them as whole words, with the usual plural and case endings
    ("Birnen", "Kirschen"); only such a step can make a line heated. The second matches
    compounds that start with them ("Apfelsaft", "Apfelspalten"): such a step may be about
    another food, so it can only keep a line from turning heated.
    """
    name = (canonical_name or "").strip().lower()
    if not name:
        return [], []
    words = {name, name.split()[-1]}
    words |= {_umlaut_last(w) for w in words}
    ordered = sorted(words)
    whole = [
        re.compile(r"(?<!\w)" + re.escape(w) + r"(?:e|n|en|s|es|er|ern)?(?!\w)") for w in ordered
    ]
    compound = [re.compile(r"(?<!\w)" + re.escape(w) + r"\w+") for w in ordered]
    return whole, compound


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
