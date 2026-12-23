"""heat_state.py -- Whether a recipe line reaches the plate raw or heated (ADR 0071).

Pollen-related food allergies mostly matter only for raw food: cooking destroys the main
allergens (``docs/features/pollen-food-fit.md``). Whether a line is heated belongs
to the recipe line, not to the ingredient (apple in a muesli versus apple in a cake), so the
ingest decides it here, next to the cooking context, and the C# scorer stores it on flags
that carry a heat-labile trait. The runtime only compares it with the person's settings.

Returns one of these literals (mirrors ``DAOlicious.Domain.HeatState``):

    'heated'  -- every sign says the line is cooked, baked or fried.
    'raw'     -- the line is served raw (garnish, topping, "roh", "nach dem Backen").
    'unknown' -- anything else. Counts as raw: nothing turns heated by guessing.

Rules (in this order):

0. A food that is heated when it is made (``heated_products.json``: apple sauce, compote,
   passata, tomato paste, canned tomatoes) is heated, whatever the line or the steps say:
   the cooking happened before it reached the kitchen.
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
   A step heats it with a heat verb in a clause about it (not in "Den Reis kochen und den Apfel
   würfeln" or "während der Reis kocht"), by putting it into or onto a dough, form or tray that
   one of the next two steps bakes ("Äpfel darauf verteilen" ... "40 Minuten backen"; tips and
   "nach dem Backen" steps do not count), or by only preparing it when the very next step goes
   on with it ("Mit Zucker weich köcheln", "Auf dem Teig verteilen" ... "backen") and heats.
   Any other step that only prepares it ("schälen und schneiden") counts neither way. Otherwise
   unknown.
5. A line of several foods ("Äpfel, Zwiebeln") is judged food by food: raw when one of them is
   raw, heated only when all are, or one raw apple would count as cooked with the onions. Salt,
   sugar and water have no say: no step tells whether they were heated.

Pure function, no I/O, no LLM. Deterministic: same input -> same output.
"""

from __future__ import annotations

import json
import re
from collections.abc import Sequence
from functools import cache
from pathlib import Path

from daolicious_ingest.cooking_context import RAW_TOPPING
from daolicious_ingest.either_or import NO_LOAD, alternatives, is_joined, named_foods
from daolicious_ingest.name_mentions import mention_words

HEATED = "heated"
RAW = "raw"
UNKNOWN = "unknown"

ALL_HEAT_STATES: tuple[str, ...] = (HEATED, RAW, UNKNOWN)

_HEATED_PRODUCTS = Path(__file__).with_name("heated_products.json")


@cache
def _heated_parts() -> tuple[str, ...]:
    data = json.loads(_HEATED_PRODUCTS.read_text(encoding="utf-8"))
    return tuple(part.lower() for part in data["parts"])


@cache
def _heated_categories() -> frozenset[str]:
    data = json.loads(_HEATED_PRODUCTS.read_text(encoding="utf-8"))
    return frozenset(tag.lower() for tag in data["categories"])


def is_heated_product(canonical_name: str) -> bool:
    """Whether the food is heated when it is made (apple sauce, compote, passata, tomato paste)."""
    name = (canonical_name or "").strip().lower()
    return bool(name) and any(part in name for part in _heated_parts())


def is_heated_category(category_tags: Sequence[object]) -> bool:
    """Whether a scanned product's Open Food Facts categories say it is heated when made.

    ``category_tags`` is the product's ``categories_tags`` ("en:compotes", parents included).
    Non-string entries are ignored; no tags means not heated (nothing turns heated by guessing).
    """
    heated = _heated_categories()
    return any(isinstance(tag, str) and tag.strip().lower() in heated for tag in category_tags)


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
# A part after a comma that goes on with everything before it ("alles", "zusammen").
_TOGETHER = re.compile(r"(?:alles|zusammen)(?!\w)")
# A subordinate clause about something else ("Während der Reis kocht, ..."): its heat verb is
# not about the food the main clause names.
_SIDE_CLAUSE = re.compile(r"(?<!\w)(?:während|sobald|solange|wenn)\s+(?!\d)[^,;]*(?:[,;]|$)")
# Clauses of one sentence: split at "," and ";" always, and at "und"/"sowie" when the part
# before it ends with a verb ("Den Reis kochen und den Apfel würfeln"), not inside a list of
# foods ("mit Zucker und Zimt dünsten").
_CLAUSE_SPLIT = re.compile(r"\s*[,;:]\s*")
_AND_SPLIT = re.compile(r"\s+(?:und|sowie)\s+")
_INFINITIVE = re.compile(r"(?:en|eln|ern)$")
# Words that open the part after "und" when it goes on with the same food: numbers, amounts
# and adverbs that lead to a verb. Prepositions are not among them: "in der Zwischenzeit die
# Kartoffeln kochen" opens with one and is about another food (``_PREPOSITION``).
_GOES_ON = re.compile(
    r"\d|(?:ein|eine|einen|zwei|drei|vier|fünf|zehn|zwanzig|dreissig|dreißig|einige|wenige|"
    r"weitere|weiteren|weich|kurz|langsam|leicht|zugedeckt|ca|etwa|nochmals|noch|gut|"
    r"darauf|darin|darüber|dazu|ganz|goldbraun|knusprig|kräftig|minuten|min|stunden|std|"
    r"sekunden|lassen)$"
)
# A part that opens with a preposition goes on with the same food only when the phrase after
# the preposition (an optional article and at most two words: "in Butter", "bei mittlerer
# Hitze") leads to the verb through numbers, adverbs and further such phrases only ("mit dem
# Knoblauch im Rapsöl andünsten"). A second noun phrase ("in einer Pfanne die Zwiebeln
# anbraten") starts a clause of its own.
# Words that open a clause of its own about something else, whatever follows ("währenddessen
# die Kartoffeln kochen"). Checked first: "währenddessen" ends like the verb "essen".
_NEW_CLAUSE = re.compile(
    r"(?:währenddessen|inzwischen|nebenbei|gleichzeitig|parallel|indessen|unterdessen)$"
)
_PREPOSITION = re.compile(r"(?:in|im|ins|bei|beim|auf|aufs|unter|mit|zu|zum|zur|bis|über|an|am)$")
_ARTICLE = re.compile(r"(?:der|die|das|den|dem|des|ein|eine|einen|einem|einer|eines)$")
_PHRASE_WORDS = 2
_ADJECTIVE = re.compile(r"(?:en|er|em|es)$")
# The verbs a clause can end with ("... kochen", "... würfeln", "... ziehen lassen").
_CLAUSE_END = re.compile(
    r"\w*?(?:backen|kochen|köcheln|dünsten|braten|schmoren|rösten|garen|dämpfen|blanchieren|"
    r"pochieren|frittieren|karamellisieren|schälen|waschen|putzen|schneiden|würfeln|hacken|"
    r"entkernen|entsteinen|halbieren|vierteln|raspeln|reiben|abtropfen|tupfen|heben|mischen|"
    r"mengen|rühren|geben|legen|teilen|richten|servieren|füllen|streuen|essen|pürieren|mixen|"
    r"marinieren|lassen|ziehen|gießen|giessen|schlagen|quirlen|stellen|setzen|verteilen|"
    r"vorheizen|aufheizen|formen|rollen|kneten|abschmecken|würzen|salzen|pfeffern)"
)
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
    if not is_joined(canonical_name):
        return _heat_of_food(raw_line, canonical_name, context, instructions)
    foods = named_foods(canonical_name)
    judged = [f for f in foods if f not in NO_LOAD] or foods
    states = {_heat_of_food(raw_line, food, context, instructions) for food in judged}
    if RAW in states:
        return RAW
    return HEATED if states == {HEATED} else UNKNOWN


def _heat_of_food(
    raw_line: str, canonical_name: str, context: str, instructions: Sequence[str]
) -> str:
    if is_heated_product(canonical_name):
        return HEATED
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
    verdicts = [_step_heats(sentences, i, whole) for i in steps]
    vetoes = [
        _step_heats(sentences, i, compound) for i in in_compound if not _ASIDE.search(sentences[i])
    ]
    if False in verdicts or False in vetoes:
        return UNKNOWN
    return HEATED if True in verdicts else UNKNOWN


def _step_heats(sentences: list[str], index: int, patterns: list[re.Pattern[str]]) -> bool | None:
    """Whether the step at *index*, which names the food, heats it (None: only prepares it).

    A step heats the food when it has a heat verb outside a side clause, when it puts the food
    into or onto a dough, form or tray that one of the next steps bakes, or when it only
    prepares the food and the very next step goes on with it ("Mit Zucker und Wasser weich
    köcheln", "Auf dem Teig verteilen") and heats.
    """
    sentence = sentences[index]
    if _puts_in_heat(sentences, index, patterns):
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


def _puts_in_heat(
    sentences: list[str], index: int, patterns: list[re.Pattern[str]] | None = None
) -> bool:
    """Whether this step heats what it handles: a heat verb about it, or into a dish baked next.

    With *patterns* (the step names the food), only the clauses that name it count: in "Den
    Reis kochen und den Apfel würfeln" the heat verb is about the rice. Without them (a
    carry-on step that does not name the food) the whole main clause counts.
    """
    sentence = sentences[index]
    about = [_main_clause(sentence)] if patterns is None else _clauses(sentence, patterns)
    if any(_HEAT_VERB.search(c) for c in about):
        return True
    if not any(_INTO_DISH.search(c) for c in about):
        return False
    later = [
        s for s in sentences[index + 1 :] if not _AFTER_HEAT.search(s) and not _ASIDE.search(s)
    ]
    return any(_BAKE.search(s) for s in later[:_BAKE_WINDOW])


def _clauses(sentence: str, patterns: list[re.Pattern[str]]) -> list[str]:
    """The clauses of a sentence (side clauses removed) that are about the food.

    A clause is about the food when it names it, or when it does not name it, comes right after
    a clause about the food and goes on with it: it opens with "alles" or "zusammen", or as in
    ``_goes_on`` ("Die Äpfel schälen, mit Zucker dünsten"). "Den Reis kochen, mit dem Apfel
    mischen": the first clause is about the rice. A part after "und" that names the food is
    always a clause of its own ("Kartoffeln kochen und mit den Äpfeln anrichten").
    """
    parts: list[str] = []
    for part in _comma_parts(sentence):
        pieces = _AND_SPLIT.split(part)
        current = pieces[0]
        for piece in pieces[1:]:
            words = current.split()
            if (
                words
                and _CLAUSE_END.fullmatch(words[-1])
                and (not _goes_on(piece) or _names(patterns, piece))
            ):
                parts.append(current)
                current = piece
            else:
                current = f"{current} und {piece}"
        parts.append(current)
    about: list[str] = []
    previous_about = False
    for part in (p.strip() for p in parts):
        if not part:
            continue
        if _names(patterns, part):
            about.append(part)
            previous_about = True
        elif previous_about and (_TOGETHER.match(part) or _goes_on(part)):
            about[-1] = f"{about[-1]}, {part}"
        else:
            previous_about = False
    return about


def _comma_parts(sentence: str) -> list[str]:
    """The main clause split at "," and ";", with list items joined to the part they belong to.

    A part that does not end with a verb or a word that may be one ("-en", "-eln", "-ern") is an
    item of a list ("Mehl, Eier und Milch zu einem Teig verrühren") and stays with the part after
    it. "Tomaten, Zwiebeln und ..." are split instead: that errs on raw.
    """
    parts: list[str] = []
    pending = ""
    for raw in _CLAUSE_SPLIT.split(_main_clause(sentence)):
        part = f"{pending}, {raw}" if pending else raw
        last = part.split()[-1] if part.split() else ""
        if last and not _CLAUSE_END.fullmatch(last) and not _INFINITIVE.search(last):
            pending = part
            continue
        parts.append(part)
        pending = ""
    if pending:
        parts.append(pending)
    return parts


def _goes_on(piece: str) -> bool:
    """Whether the part after "und" goes on with the same food ("und 20 Minuten köcheln lassen").

    It does when it reaches its verb through numbers, adverbs ("weich", "darauf") and short
    phrases after a preposition only ("mit Zucker weich dünsten", "in die Form geben"). Anything
    else on the way, above all an article or a noun ("und den Reis kochen", "und kurz den Speck
    braten", "und darin die Zwiebeln anbraten") or a preposition with a second noun phrase ("und
    in der Zwischenzeit die Kartoffeln kochen"), starts a clause of its own, as does a word such
    as "währenddessen" (``_NEW_CLAUSE``): that errs on raw.
    """
    words = piece.split()
    return bool(words) and _rest_goes_on(words)


def _phrase_goes_on(words: list[str]) -> bool:
    """Whether the words after a preposition are a short phrase and then only lead to a verb.

    The phrase is an optional article and a noun, or an adjective and a noun ("dem Knoblauch",
    "mittlerer Hitze", "einer heissen Pfanne"); no word of it is a verb ("zum Kochen bringen"
    is no such phrase), and a first word of two must have an adjective ending, so "in einer
    Pfanne Zwiebeln anbraten" is no such phrase. After it may come numbers and adverbs, another
    such phrase ("im Rapsöl") or the verb; with the verb the clause is reached and the rest is
    not checked.
    """
    if words and _ARTICLE.fullmatch(words[0]):
        words = words[1:]
    return any(
        _rest_goes_on(words[taken:])
        for taken in range(1, min(_PHRASE_WORDS, len(words)) + 1)
        if not any(_is_verb(w) for w in words[:taken])
        and (taken == 1 or _ADJECTIVE.search(words[0]))
    )


def _rest_goes_on(words: list[str]) -> bool:
    if not words:
        return True
    first = words[0]
    if _NEW_CLAUSE.fullmatch(first):
        return False
    if _is_verb(first):
        return True
    if _PREPOSITION.fullmatch(first):
        return _phrase_goes_on(words[1:])
    return bool(_GOES_ON.match(first)) and _rest_goes_on(words[1:])


def _is_verb(word: str) -> bool:
    return bool(_CLAUSE_END.fullmatch(word) or _HEAT_VERB.fullmatch(word))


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
    # "tomate oder peperoni": every alternative names the food.
    ordered = sorted({w for part in alternatives(canonical_name) for w in mention_words(part)})
    whole = [
        re.compile(r"(?<!\w)" + re.escape(w) + r"(?:e|n|en|s|es|er|ern)?(?!\w)") for w in ordered
    ]
    compound = [re.compile(r"(?<!\w)" + re.escape(w) + r"\w+") for w in ordered]
    return whole, compound


def _sentences(instructions: Sequence[str]) -> list[str]:
    result: list[str] = []
    for step in instructions or ():
        if not step:
            continue
        result.extend(s.strip() for s in _SENTENCE_SPLIT.split(step.lower()) if s.strip())
    return result
