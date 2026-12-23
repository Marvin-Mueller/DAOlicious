"""cooking_context.py — Heuristic detection of the cooking context of a recipe line.

The cooking context says *how* an ingredient is used in a concrete recipe
(e.g. butter for searing vs. butter in a cake batter).  It belongs to the
recipe line — like the structural role — and never to the ingredient itself.
The C# scorer uses it only to pick the best matching substitution from the
curated knowledge base (``substitutions.json``); the intrinsic load of the
ingredient is unaffected.

Returns one of these literals (mirrors ``DAOlicious.Domain.CookingContext``):

    'any'         — no clear context; the scorer falls back to context-free substitutions.
    'searing'     — frying / searing / sweating in a pan.
    'baking'      — oven baking, doughs and batters, greasing a tin.
    'raw_topping' — sprinkled, drizzled, whipped or served raw on top.
    'sauce'       — sauce, dressing or liquid base (deglazing, simmering, binding).

Signals (in priority order)
---------------------------
1. Usage hint in the ingredient line itself ("Butter zum Anbraten",
   "Parmesan zum Bestreuen", "Butter für die Form").  Authors state the purpose
   explicitly, so a hint is decisive.
2. Whipping in the clause that names the ingredient ("Sahne steif schlagen"):
   whipped means served raw, so this is decisive too. A whipped egg white
   ("Eiweiss steif schlagen", any "Eischnee") is 'baking' when the recipe uses the
   oven at all (meringue), else 'raw_topping' (mousse).
3. Instruction sentences that mention the ingredient.  Each sentence is checked
   for context keywords; the context with the most hits wins.

0. A tomato base that eggs are cooked in (shakshuka) is the dish itself: 'any', so no
   sauce swap applies (see ``_TOMATO_BASE``). Passata is otherwise always a sauce base.

A line of several foods ("Sahne, Vanillezucker") takes the signals of all of them, except of
salt, pepper, sugar and the like next to another food: "mit Salz bestreuen" says nothing about
the butter of "Butter, Salz".

Conservative by design: no signal, or a tie between contexts, yields 'any'.
A wrong specific context could suggest an unsuitable substitution (oil instead
of butter in a cake), whereas 'any' only falls back to the generic entries.

Pure function, no I/O, no LLM.  Deterministic: same input -> same output.

TODO / LLM hook: ties between two contexts are the natural borderline cases
for an optional LLM classification during ingest (cache the result per recipe).
"""

from __future__ import annotations

import re
from collections.abc import Sequence

from daolicious_ingest.either_or import NO_LOAD, SEASONED_TOGETHER, named_foods
from daolicious_ingest.name_mentions import umlaut_last

ANY = "any"
SEARING = "searing"
BAKING = "baking"
RAW_TOPPING = "raw_topping"
SAUCE = "sauce"

ALL_CONTEXTS: tuple[str, ...] = (ANY, SEARING, BAKING, RAW_TOPPING, SAUCE)

# ─── Line hints ("zum Anbraten", "für die Form") ─────────────────────────────

# Each pattern is searched in the lowercased raw ingredient line.
# Shared article group: "zum/zur Garnieren", "fürs Blech", "für die/den/das/dem Teig".
_FOR = r"\b(?:zum|zur|fürs|fuers|(?:für|fuer)\s+(?:die|den|das|dem))\s+"

_LINE_HINTS: tuple[tuple[str, re.Pattern[str]], ...] = (
    (
        SEARING,
        re.compile(
            _FOR + r"(?:an)?(?:braten|brät|schwitzen|anschwitzen|dünsten|andünsten|rösten|"
            r"anrösten|frittieren|ausbacken|pfanne)\b"
        ),
    ),
    (
        BAKING,
        re.compile(
            _FOR + r"(?:form|backform|springform|auflaufform|blech|backblech|einfetten|fetten|"
            r"ausfetten|teig|mürbeteig|rührteig|hefeteig|backen|boden|kuchen)\b"
        ),
    ),
    (
        RAW_TOPPING,
        re.compile(
            _FOR + r"(?:bestreuen|garnieren|garnitur|deko|dekoration|dekorieren|verzieren|"
            r"servieren|beträufeln|topping|darüberstreuen|überstreuen|bestäuben|aufschlagen)\b"
        ),
    ),
    (
        SAUCE,
        re.compile(_FOR + r"(?:sauce|soße|sosse|dressing|ablöschen|binden|marinade|dip|jus)\b"),
    ),
)

# ─── Instruction keywords ────────────────────────────────────────────────────

# Word stems; matched at the start of a word in the lowercased sentence.
_INSTRUCTION_KEYWORDS: dict[str, tuple[str, ...]] = {
    SEARING: (
        "anbraten",
        "anbrät",
        "braten",
        "brät",
        "anschwitzen",
        "schwitzen",
        "andünsten",
        "dünsten",
        "rösten",
        "frittieren",
        "pfanne",
        "bratpfanne",
        # Deliberately NOT "zerlassen"/"schmelzen": melted butter is just as
        # common in cake batters, so melting says nothing about the context.
    ),
    BAKING: (
        "backen",
        "backofen",
        "ofen",
        "teig",
        "backform",
        "springform",
        "auflaufform",
        "form einfetten",
        "einfetten",
        "blech",
        "backblech",
        "kneten",
    ),
    RAW_TOPPING: (
        "bestreuen",
        "streuen",
        "darüberstreuen",
        "garnieren",
        "dekorieren",
        "verzieren",
        "beträufeln",
        "darüber geben",
        "darübergeben",
        "zum servieren",
        "vor dem servieren",
    ),
    SAUCE: (
        "sauce",
        "soße",
        "sosse",
        "dressing",
        "ablöschen",
        "köcheln",
        "einköcheln",
        "einkochen",
        "einrühren",
        "unterrühren",
        "binden",
        "aufgießen",
        "angießen",
        "marinade",
    ),
}

# Whipping ("Sahne steif schlagen") is decisive like a line hint: whipped cream is served raw,
# so it needs a whippable substitute, never a cooking cream (#401). Checked only in the clause
# that names the ingredient ("Eier unterrühren, Sahne steif schlagen" whips the cream, not the
# eggs). Deliberately NOT plain "schlagen": butter and eggs are beaten "schaumig" for batters.
# Only creams are whipped: "Butter schaumig aufschlagen" (cake batter) and "Eier aufschlagen"
# (cracking eggs) use the same verb, so the signal applies only to these names and compounds
# ending in "sahne"/"rahm" (plant creams like "Hafersahne"), never to sour cream.
_WHIP = re.compile(r"(?<!\w)(?:halb)?steif|(?<!\w)auf(?:ge)?schlagen")
_WHIPPABLE = re.compile(r"(?:sahne|rahm)$")
_NOT_WHIPPABLE = re.compile(r"sauer|saure|schmand")

_KEYWORD_PATTERNS: dict[str, tuple[re.Pattern[str], ...]] = {
    context: tuple(re.compile(r"(?<!\w)" + re.escape(k)) for k in keywords)
    for context, keywords in _INSTRUCTION_KEYWORDS.items()
}

# A tomato base that eggs are cooked in (shakshuka, menemen, huevos rancheros) is the dish
# itself, not a sauce one could swap: a pumpkin purée would make another dish. The core rule
# names tomato in shakshuka as the example of Red (CLAUDE.md), so such tomato lines get 'any'
# and never a sauce swap. Tomato family only: other sauce lines keep their sauce swaps.
# Passata is a sauce base by nature, so it counts as 'sauce' unless it is such a dish base.
_TOMATO_BASE = re.compile(r"tomat|passata|pelati|pomodor")
_PASSATA = re.compile(r"passata")
# "ein Ei", "die Eier", "den Eiern", "Eigelb"; never "ein" or "einer".
_EGG = re.compile(r"(?<!\w)ei(?:er|ern)?(?!\w)|(?<!\w)eigelb")
# A dough made in a flour well ("eine Mulde formen, die Eier hineinschlagen") is no dish base.
_DOUGH = re.compile(r"mehl|teig")
_COOKED_IN_IT = re.compile(
    r"hineinschlagen|hineingleiten|hineingeben|hineinsetzen|mulde|stocken|pochier|"
    r"(?<!\w)(?:auf|in)\s+(?:die|der)\s+(?:sauce|soße|sosse|tomaten)\S*\s+(?:schlagen|geben|gleiten|setzen)"
)
# Beaten egg white carries meringue and mousse; aquafaba whips to the same foam, but only a
# baked or a raw foam takes it. So a whipped white is decisive like whipped cream: 'baking'
# when the recipe goes into the oven at all (meringue, folded into a sponge), else
# 'raw_topping' (mousse). "Eischnee" is whipped by its name. Never egg-white protein powder.
_EGG_WHITE = re.compile(r"^(?:eiwei(?:ss|ß)|eiklar|eischnee)(?!\w)")
_EGG_WHITE_WHIP = re.compile(r"(?<!\w)(?:halb)?steif|schnee|auf(?:ge)?schlagen|schaumig")
# How a nut was cut, in front of its name. Never "getrocknet" or "geräuchert": dried tomatoes
# and smoked salmon are other foods than the bare noun.
_CUT_ADVERBS = ("grob", "fein", "frisch")
_CUT_ADJECTIVES = re.compile(
    rf"^(?:(?:{'|'.join(_CUT_ADVERBS)})\s+)?"
    r"(?:(?:gemahlen|gehackt|gehobelt|gerieben|gestiftelt|geschält|blanchiert)e[nrs]?\s+)+"
)
# Kernels, halves and pieces are the nut itself, and steps say just "die Walnüsse". Never flour
# ("walnussmehl"), which stands next to whole nuts as a line of its own.
_HALF_NUT = re.compile(r"^halbe[nrs]?\s+(?=\w*n[uü]ss)")
_NUT_PIECE = re.compile(
    r"(nuss|mandel|cashew|pistazie)n?(?:kern(?:e|en)?|(?:kern)?hälften?|stück(?:e|en|chen)?)$"
)
# Steps say just "die Sahne" for "laktosefreie Sahne".
_FREE_FROM = re.compile(r"^(?:(?:la[kc]tosefrei|glutenfrei|vegan|pflanzlich)(?:e[nrs]?)?\s+)+")
# What a food is packed in ("Thunfisch in Öl", "Thon im eigenen Saft"): steps say just "Thunfisch".
# Never a sauce it comes in: "in Tomatensauce" is part of the dish.
_PACKED_IN = re.compile(
    r"(?:\s+(?:naturell\s+)?(?:in\s+\w*öl|in\s+(?:salz)?(?:wasser|lake)|"
    r"(?:im|in)\s+eigene[mn]\s+saft|aus\s+der\s+dose))+$"
)
# Kept fish whose sauce swap is frozen fish that has to cook through. Dressings, marinades and
# cold cream sauces count as 'sauce' too, so for these names only a sauce that gets hot does.
_KEPT_FISH = re.compile(
    r"thunfisch|(?<!\w)(?:thon|tuna)|makrele|(?<!\w)hering|matjes|b(?:ü|ue)ckling|"
    r"(?:r(?:ä|ae)ucher|gebeizt|graved|ger(?:ä|ae)uchert)\w*[\s-]*(?:lachs|forelle|fisch)"
)
_SIMMERS = re.compile(r"köcheln|einkochen|ablöschen|schmoren|gar\s?ziehen")
_SAUCE_GETS_HOT = re.compile(r"kochen|kocht|erhitzen|erwärmen|garen")
_SAUCE_WORD = re.compile(r"sauce|soße|sosse")
# The topping swap for sesame oil is a cold oil that must never get hot (sources.md SEED), so for
# this name only an oil that stays cold to the end counts as a topping.
_SESAME_OIL = re.compile(r"sesam[\s-]*(?:öl|oel)")
# Verbs, not the food they made ("gerösteter Sesam"), nor "nicht mehr kochen" and "nach dem Braten".
_HEATS = re.compile(
    r"(?<!nicht )(?<!nicht mehr )(?<!nach dem )(?<!\w)(?:"
    r"(?:auf|ab)?(?:koch|back)(?:en|e|t)?(?!\w)|(?:an|mit)?(?:brat|röst|gar|dämpf)(?:en|e|et|t)?(?!\w)|"
    r"(?:er|auf)(?:hitz|wärm)|(?:an)?(?:brät|schwitz|dünst)|(?:ein)?köchel|schmor|frittier|"
    r"grill(?:en|e|t|ieren)(?!\w)|überback|gratinier|(?:back)?ofen(?!\w)|(?:back)?blech(?!\w))"
)
_SENTENCE_SPLIT = re.compile(r"[.!?;\n]+")
# Clauses of one sentence: "Eier unterrühren, Sahne steif schlagen" stirs the eggs, not the cream.
_CLAUSE_SPLIT = re.compile(r",\s*")
# Finer: "Das Gemüse braten und mit Sesamöl beträufeln" heats the vegetables, not the oil.
_ACTION_SPLIT = re.compile(r",\s*|\s+(?:und|dann)\s+")


# ─── Public API ──────────────────────────────────────────────────────────────


def context_from_line(raw_line: str) -> str | None:
    """Return the context stated in the ingredient line itself, or None."""
    if not raw_line:
        return None
    line = raw_line.lower()
    for context, pattern in _LINE_HINTS:
        if pattern.search(line):
            return context
    return None


def detect_context(raw_line: str, canonical_name: str, instructions: Sequence[str]) -> str:
    """Detect the cooking context of one recipe line.

    Parameters
    ----------
    raw_line:
        The ingredient line as written in the recipe ("2 EL Butter zum Anbraten").
    canonical_name:
        The parsed canonical ingredient name ("butter").
    instructions:
        All instruction steps of the recipe.

    Returns
    -------
    str
        One of ``ALL_CONTEXTS``.
    """
    name = (canonical_name or "").strip().lower()
    context = _named_context(raw_line, name, instructions)
    if context == SAUCE:
        fish = [f for f in named_foods(name) if _KEPT_FISH.search(f)]
        if fish and not _in_hot_sauce(fish, instructions):
            return ANY
    if context == RAW_TOPPING and _SESAME_OIL.search(name) and _oil_gets_hot(instructions):
        return ANY
    return context


# ─── Internal helpers ────────────────────────────────────────────────────────


def _named_context(raw_line: str, name: str, instructions: Sequence[str]) -> str:
    fixed = _fixed_context(raw_line, name, instructions)
    if fixed is not None:
        return fixed
    if not name or not instructions:
        return ANY

    foods = _telling_foods(name)
    if any(_is_cream(f) and _is_whipped(_mention([f], instructions), instructions) for f in foods):
        return RAW_TOPPING
    if any(_is_whipped_egg_white(f, _mention([f], instructions), instructions) for f in foods):
        return BAKING if _is_baked(instructions) else RAW_TOPPING

    mention = _mention(foods, instructions)
    counts: dict[str, int] = dict.fromkeys(_KEYWORD_PATTERNS, 0)
    for sentence in _sentences(instructions):
        if not mention.search(sentence):
            continue
        for context, patterns in _KEYWORD_PATTERNS.items():
            if any(p.search(sentence) for p in patterns):
                counts[context] += 1

    best = max(counts.values())
    if best == 0:
        return ANY
    winners = [c for c, n in counts.items() if n == best]
    return winners[0] if len(winners) == 1 else ANY


def _telling_foods(name: str) -> list[str]:
    """The foods of the line whose steps say how it is used; the seasonings only when alone."""
    foods = named_foods(name)
    return [f for f in foods if f not in NO_LOAD | SEASONED_TOGETHER] or foods


def _in_hot_sauce(fish: Sequence[str], instructions: Sequence[str]) -> bool:
    """Whether the fish simmers in the step that names it, or a sauce of the recipe is cooked."""
    if not instructions:
        return False
    mention = _mention(fish, instructions)
    return any(
        _SIMMERS.search(step)
        for step in map(str.lower, filter(None, instructions))
        if mention.search(step)
    ) or any(
        _SAUCE_WORD.search(s) and (_SIMMERS.search(s) or _SAUCE_GETS_HOT.search(s))
        for s in _sentences(instructions)
    )


def _oil_gets_hot(instructions: Sequence[str]) -> bool:
    """Whether the action that names the sesame oil, or any later one, heats something."""
    named = False
    for sentence in _sentences(instructions or ()):
        for action in _ACTION_SPLIT.split(sentence):
            named = named or bool(_SESAME_OIL.search(action))
            if named and _HEATS.search(action):
                return True
    return False


def _fixed_context(raw_line: str, name: str, instructions: Sequence[str]) -> str | None:
    """Decisive signals before the keyword count: a tomato dish base, a line hint, passata."""
    if _TOMATO_BASE.search(name) and eggs_cooked_in_base(instructions):
        return ANY
    hint = context_from_line(raw_line)
    if hint is not None:
        return hint
    return SAUCE if _PASSATA.search(name) else None


def eggs_cooked_in_base(instructions: Sequence[str]) -> bool:
    """Whether a step cooks eggs in the base ("Mulden formen, Eier hineinschlagen").

    Then the eggs are part of the dish (shakshuka, menemen, eggs on spinach): the tomato
    base gets 'any' here, and ``recipe_build`` makes the whole-egg line defining.
    """
    return any(
        _EGG.search(s) and _COOKED_IN_IT.search(s) and not _DOUGH.search(s)
        for s in _sentences(instructions or ())
    )


def _mention(foods: Sequence[str], instructions: Sequence[str]) -> re.Pattern[str]:
    """The pattern that finds any of the line's foods in a step.

    A step rarely repeats how the nut was cut ("gemahlene mandeln" is just "die Mandeln",
    "walnusskerne" are "die Walnüsse") or what a food was packed in, so the bare noun counts
    too, but only when no step uses the full name: with "gemahlene Mandeln" in the dough and
    "Mandeln" on top, the bare noun may be the other line.
    """
    sentences = _sentences(instructions)
    in_full = {f for f in foods if any(_whole_word([f]).search(s) for s in sentences)}
    return _whole_word([f if f in in_full else _bare_noun(f) for f in foods])


def _bare_noun(name: str) -> str:
    name = _FREE_FROM.sub("", name)
    uncut = _HALF_NUT.sub("", _CUT_ADJECTIVES.sub("", _PACKED_IN.sub("", name)))
    return _NUT_PIECE.sub(r"\1", uncut)


def _whole_word(names: Sequence[str]) -> re.Pattern[str]:
    # Whole word incl. common German inflection endings: "butter" matches
    # "Butter", but neither "Buttermilch" nor "ei" inside "einer".
    # "tomate oder peperoni": a step that names any alternative names the line.
    # Umlaut plurals only for nuts ("walnuss" -> "Walnüsse"): the general rule would find
    # "topfen" (quark) in "in zwei Töpfen".
    words = [*names, *(umlaut_last(n) for n in names if n.endswith("nuss"))]
    either = "|".join(_inflected_adjectives(w) for w in words)
    return re.compile(r"(?<!\w)(?:" + either + r")(?:e|n|en|s|es|er)?(?!\w)")


def _inflected_adjectives(name: str) -> str:
    """The name as a pattern whose cut adjectives take any ending.

    "Die gemahlenen Mandeln" is the full name of ``gemahlene mandeln``, and "die gehackten
    Nüsse" the one of ``grob gehackte nüsse``.
    """
    cut = _CUT_ADJECTIVES.match(name)
    if cut is None:
        return re.escape(name)
    adjectives = "".join(
        rf"(?:{w}\s+)?" if w in _CUT_ADVERBS else re.sub(r"e[nrs]?$", "", w) + r"e[mnrs]?\s+"
        for w in cut.group().split()
    )
    return adjectives + re.escape(name[cut.end() :])


def _is_cream(name: str) -> bool:
    return bool(_WHIPPABLE.search(name)) and not _NOT_WHIPPABLE.search(name)


def _is_whipped(
    mention: re.Pattern[str], instructions: Sequence[str], whip: re.Pattern[str] = _WHIP
) -> bool:
    return any(
        mention.search(clause) and whip.search(clause)
        for sentence in _sentences(instructions)
        for clause in _CLAUSE_SPLIT.split(sentence)
    )


def _is_whipped_egg_white(name: str, mention: re.Pattern[str], instructions: Sequence[str]) -> bool:
    if not _EGG_WHITE.search(name):
        return False
    return name.startswith("eischnee") or _is_whipped(mention, instructions, _EGG_WHITE_WHIP)


def _is_baked(instructions: Sequence[str]) -> bool:
    """Whether any step of the recipe bakes (oven, tin, tray), whatever it names."""
    return any(p.search(s) for s in _sentences(instructions) for p in _KEYWORD_PATTERNS[BAKING])


def _sentences(instructions: Sequence[str]) -> list[str]:
    result: list[str] = []
    for step in instructions:
        if not step:
            continue
        result.extend(s.strip() for s in _SENTENCE_SPLIT.split(step.lower()) if s.strip())
    return result
