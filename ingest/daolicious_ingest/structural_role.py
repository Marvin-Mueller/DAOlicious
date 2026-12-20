"""structural_role.py — Heuristic assignment of structural role to a recipe ingredient.

Returns one of three literals:
    'defining'   — The ingredient defines the dish (Tomate in Shakshuka).
    'supporting' — Present and important but not identity-defining.
    'garnish'    — Decorative / finishing touch; could be omitted.

Heuristic signals
-----------------
IngredientSignals holds all input signals. No I/O, no LLM calls in this module.

Scoring model (weighted sum)
----------------------------
Each signal contributes a score component. The combined score is mapped to a role
using two thresholds:

    score >= DEFINING_THRESHOLD  → 'defining'
    score >= GARNISH_THRESHOLD   → 'supporting'
    else                          → 'garnish'

Title-override (hard rule, evaluated before scoring)
-----------------------------------------------------
If the canonical ingredient name or its stem appears in the (normalised, lowercase)
recipe title, the role is unconditionally 'defining'.  This covers German compound
nouns such as "Erdbeere" → stem "erdbeer" matching "Erdbeer-Holunderblüten-Marmelade".

Short-word guard: stems shorter than MIN_STEM_LENGTH characters are never used for
prefix matching to avoid false positives on words like "ei" or "öl".

Signal weights for the non-title scoring path (tuned against Shakshuka fixture):

    +2.5  relative_amount (scaled: score += weight * sqrt(rel_amount / 0.5); capped at
          weight). The relative amount is in rough grams (``amount_units``), so "7 dl"
          weighs 700 against "300 g". The square root lets a sauce share of 5-15 %
          (cream, wine, stock) count as more than garnish (accuracy audit).
    +2.0  step_mention_ratio  (scaled: score += weight * ratio / 0.6; capped at weight).
          Steps are the non-empty pieces between "." (a final "." adds no step).
    -1.2  position penalty: applies only to ingredients in the bottom third of the list
          (position_ratio > 0.67). The penalty ramps steeply (x3.0) so that
          late-list + low-amount items reliably fall below GARNISH_THRESHOLD.

Borderline cases (LLM hook)
---------------------------
Only the boundary between 'defining' and the rest changes the verdict (a
non-replaceable problem ingredient is Red only when it is 'defining'). When the
score lies within BORDERLINE_MARGIN of DEFINING_THRESHOLD, ``is_borderline``
returns True and the ingest step may ask an LLM to decide
(see ``llm_role.py``). This module itself stays pure: no I/O, no LLM calls.
"""

from __future__ import annotations

import math
import re
from collections.abc import Sequence
from dataclasses import dataclass

from daolicious_ingest.amount_units import MEASURED_UNITS, line_grams
from daolicious_ingest.either_or import alternatives
from daolicious_ingest.name_mentions import head_parts, names_line, starts_a_word, whole_words
from daolicious_ingest.parse_ingredients import ParsedIngredient

# ─── Thresholds ──────────────────────────────────────────────────────────────

# Tuned on grams with the square-root amount scale; the cases that pin both
# thresholds are the golden roles in tests/fixtures/golden_roles.json (big liquid
# lines never garnish, side lines at 15-25 % stay supporting, spices and sachets
# stay small).

DEFINING_THRESHOLD = 3.5
GARNISH_THRESHOLD = 0.5

# Scores within this distance of DEFINING_THRESHOLD count as borderline and may
# be handed to the optional LLM classifier during ingest (llm_role.py).
BORDERLINE_MARGIN = 0.75

# Signal weights (used only for the non-title scoring path in _compute_score)
_W_AMOUNT = 2.5  # scaled by sqrt(rel_amount / 0.5); capped at weight
_W_STEPS = 2.0  # scaled by step_mention_ratio / _STEP_SATURATION; capped at weight
_STEP_SATURATION = 0.6
_W_POSITION = 1.2  # penalty applies only to the last third of the list

# Position penalty kicks in only for ingredients in the bottom third of the list.
# Ingredients in the first two thirds incur no positional penalty — they are
# structurally neutral or positive contributors.
_POSITION_PENALTY_START = 0.67  # fraction threshold (last ~1/3 of the list)

# A line weighed or measured at 100 g or 1 dl and more is part of the dish even at the end
# of the list ("200 g Käse" over a bake): the position penalty must not make it garnish.
# Typical weights of counts and containers ("1 Zitrone", "1 Kistchen Kresse") stay out:
# they are guesses, and such a line at the end is often the finishing touch.
_NEVER_GARNISH_GRAMS = 100.0

# Lines the recipe itself marks as optional: the dish exists without them.
_OPTIONAL_RE = re.compile(
    r"^\s*(?:evtl\.?|eventuell|optional|nach\s+belieben|n\.\s*b\.?|wer\s+mag)(?=[\s,.:]|$)"
    r"|\(\s*(?:evtl\.?|eventuell|optional|nach\s+belieben|n\.\s*b\.?)\s*\)"
    r"|,\s*(?:optional|nach\s+belieben|evtl\.?|n\.\s*b\.?)\s*$",
    re.IGNORECASE,
)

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
    1. Normalise both strings to lowercase.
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

    name_lower = canonical_name.lower()

    # Short-word guard: names shorter than _MIN_STEM_LENGTH are never matched as
    # substrings because a 2-3 character sequence would hit too many unrelated words.
    if len(name_lower) < _MIN_STEM_LENGTH:
        return False

    # Normalise the title: lowercase, hyphens stripped so that compound words like
    # "Erdbeer-Holunderblüten-Marmelade" become "erdbeerholunderblütenmarmelade".
    title_norm = title.lower().replace("-", "")
    title_orig = title.lower()

    # Step 1: exact substring against both normalised and original title
    if name_lower in title_norm or name_lower in title_orig:
        return True

    # Step 2: longest-prefix scan — try progressively shorter prefixes down to
    # _MIN_STEM_LENGTH characters.  Returns True as soon as any prefix is found
    # as a substring of the normalised title.
    for length in range(len(name_lower) - 1, _shortest_stem(name_lower) - 1, -1):
        stem = name_lower[:length]
        if stem in title_norm:
            return True

    # Step 3: head word and compound parts at the start of a title word.
    return any(p.search(title_orig) for p in starts_a_word(head_parts(name_lower, others)))


def _shortest_stem(name: str) -> int:
    """Shortest prefix of ``name`` that may stand for it in a title.

    The front of a broth compound names what the broth is made from, and in a title that
    is the food itself: "Gemüselasagne" is about the vegetables, not about a spoonful of
    "Gemüsebrühe". So a broth's prefix must keep its broth word ("hühnerbrüh" still
    matches "Hühnerbrühsuppe").
    """
    for root in _BROTH_ROOTS:
        at = name.find(root)
        if at > 0:
            return max(_MIN_STEM_LENGTH, at + len(root))
    return _MIN_STEM_LENGTH


# ─── Data type ────────────────────────────────────────────────────────────────


@dataclass(frozen=True)
class IngredientSignals:
    """Input signals for the structural-role heuristic.

    Attributes
    ----------
    position_index:     0-based index of this ingredient in the ingredient list.
    total_ingredients:  Total number of ingredients in the recipe.
    relative_amount:    This ingredient's rough grams as a fraction of the recipe's
                        rough total grams (0.0-1.0, see ``amount_units``).
                        Use 0.0 if the ingredient has no measurable amount.
    in_title:           True if the ingredient's canonical name appears in the
                        recipe title (case-insensitive).
    step_mention_ratio: Fraction of instruction steps that mention this ingredient
                        (0.0-1.0).
    soup_base:          True if the line is the broth or stock of a soup or stew
                        (see ``is_soup_base``): the dish is that broth.
    optional:           True if the line says it may be left out ("evtl.", "nach
                        Belieben", "(optional)"): it is never 'defining'.
    grams:              The line's grams when weighed or measured in g, kg, ml, cl, dl
                        or l (``amount_units.MEASURED_UNITS``); 0.0 for counts and
                        containers.
    """

    position_index: int
    total_ingredients: int
    relative_amount: float
    in_title: bool
    step_mention_ratio: float
    soup_base: bool = False
    optional: bool = False
    grams: float = 0.0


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
_BROTH_ENDS: tuple[str, ...] = ("fond", "stock", "suppenwürfel")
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


def is_soup_base(canonical_name: str, title: str) -> bool:
    """True when the line is broth or stock and the title names a soup or stew.

    In a soup the broth carries the dish ("Ramen": without the broth there is no ramen),
    so a broth that cannot be replaced must make the recipe Red, not "leave it out".
    Elsewhere a splash of stock stays a supporting line.
    """
    name = canonical_name.lower()
    words = title.lower().replace("-", " ").split()
    is_broth = any(p in name for p in _BROTH_PARTS) or name.endswith(_BROTH_ENDS)
    return is_broth and any(w.startswith(_SOUP_WORDS) or w.endswith(_SOUP_WORDS) for w in words)


def is_optional(raw_line: str) -> bool:
    """True when the line says it may be left out ("evtl. Senf", "Kresse (optional)")."""
    return bool(_OPTIONAL_RE.search(raw_line))


# ─── Public API ───────────────────────────────────────────────────────────────


def assign_role(signals: IngredientSignals) -> str:
    """Assign a structural role to an ingredient based on heuristic signals.

    Parameters
    ----------
    signals:
        Pre-computed ``IngredientSignals`` for the ingredient.

    Returns
    -------
    str
        One of ``'defining'``, ``'supporting'``, or ``'garnish'``.

    Notes
    -----
    A line the recipe marks as optional (``signals.optional``) is at most 'supporting',
    and a measured line of 100 g or more (``signals.grams``) is at least 'supporting'
    unless it is optional (``clamp_role``).

    Title override (hard rule): when ``signals.in_title`` is True the ingredient
    is unconditionally 'defining', regardless of amount, position, or step signals.
    ``in_title`` is set by ``build_ingredient_signals`` using the stem-aware
    ``ingredient_matches_title`` function.

    Borderline cases (see ``is_borderline``) can be refined by ``llm_role``.
    """
    # Hard overrides: a title match, or the broth of a soup, always means defining,
    # unless the recipe itself says the line may be left out.
    if (signals.in_title or signals.soup_base) and not signals.optional:
        return "defining"

    score = _compute_score(signals)

    if score >= DEFINING_THRESHOLD:
        return "supporting" if signals.optional else "defining"
    if score >= GARNISH_THRESHOLD:
        return "supporting"
    return clamp_role("garnish", signals)


def clamp_role(role: str, signals: IngredientSignals) -> str:
    """``role`` with the floor applied: a measured line of 100 g or more is never garnish.

    The LLM tie-breaker's answer goes through here too, so it cannot undo the floor. An
    optional line keeps its role: the dish exists without it, however much it weighs.
    """
    if role == "garnish" and not signals.optional and signals.grams >= _NEVER_GARNISH_GRAMS:
        return "supporting"
    return role


def is_borderline(signals: IngredientSignals) -> bool:
    """Return True if the heuristic is unsure whether the ingredient is 'defining'.

    Title matches and soup bases are never borderline (hard rules). Otherwise the score must lie
    within ``BORDERLINE_MARGIN`` of ``DEFINING_THRESHOLD``. The garnish/supporting
    boundary is deliberately ignored: it never changes the verdict, so spending an
    LLM call on it would be wasted money.
    """
    if signals.in_title or signals.soup_base or signals.optional:
        return False
    return abs(_compute_score(signals) - DEFINING_THRESHOLD) < BORDERLINE_MARGIN


# ─── Internal scoring ─────────────────────────────────────────────────────────


def build_ingredient_signals(  # noqa: PLR0913, PLR0917 -- seven domain signals; no sensible grouping
    ingredient: ParsedIngredient,
    idx: int,
    total: int,
    total_amount: float,
    title: str,
    instructions_text: str,
    other_names: Sequence[str] = (),
) -> IngredientSignals:
    """Compute IngredientSignals from a parsed ingredient and its recipe context.

    This is the bridge between the parsed ingredient representation and the
    structural-role heuristic.  Kept here (next to ``assign_role``) so both
    ``pipeline`` and ``import_recipes`` can import it without circular dependencies.

    Parameters
    ----------
    ingredient:
        A parsed ingredient with ``amount`` and ``name`` fields.
    idx:
        0-based index of this ingredient in the full ingredient list.
    total:
        Total number of ingredients in the recipe.
    total_amount:
        Rough grams of the whole recipe (``amount_units.total_grams``), the base of
        ``relative_amount``; the line itself is converted with ``line_grams``.
    title:
        Recipe title (case-insensitive membership check).
    instructions_text:
        All instruction steps joined and lowercased
        (used for ``step_mention_ratio``).
    other_names:
        Canonical names of all lines of the recipe. A step or title word names this line
        through its head word or a compound part ("die Bouillon" for ``gemüsebouillon``)
        only when that word names no other line.
    """
    grams = line_grams(ingredient)
    rel_amount = grams / total_amount if total_amount > 0 else 0.0
    # "tomate oder peperoni": a mention of any alternative is a mention of the line.
    names = alternatives(ingredient.name)
    in_title = any(ingredient_matches_title(n, title, other_names) for n in names)

    if instructions_text and names:
        # A text ending in "." leaves an empty piece after it; counting it would cap a
        # three-step recipe at 3/4. Only pieces with text are steps.
        steps = [s for s in instructions_text.split(".") if s.strip()]
        patterns = [p for n in names for p in names_line(n)] + whole_words(
            [p for n in names for p in head_parts(n, other_names)]
        )
        mentions = sum(1 for s in steps if any(p.search(s) for p in patterns))
        step_ratio = mentions / len(steps) if steps else 0.0
    else:
        step_ratio = 0.0

    return IngredientSignals(
        position_index=idx,
        total_ingredients=total,
        relative_amount=rel_amount,
        in_title=in_title,
        step_mention_ratio=step_ratio,
        soup_base=any(is_soup_base(n, title) for n in names),
        optional=is_optional(ingredient.raw),
        grams=grams if ingredient.unit in MEASURED_UNITS else 0.0,
    )


def _compute_score(signals: IngredientSignals) -> float:
    """Compute a continuous score from the ingredient signals.

    Called only when ``signals.in_title`` is False; the title-override short-circuit
    in ``assign_role`` means this function never receives an in-title ingredient.

    Design
    ------
    Positive signals:
      - relative_amount:     square root of the share of 50% of the total grams; above
                             that, full weight.
      - step_mention_ratio:  linear up to 60% of steps; above that, full weight.

    Position penalty:
      Only ingredients in the bottom third of the list are penalised.
      The first two-thirds of a recipe list are typically key contributors;
      garnish items appear at the end. The penalty ramps steeply in the last
      third so late-list + low-amount items reliably score below GARNISH_THRESHOLD.
    """
    score = 0.0

    # Relative amount: square-root scale, capped at the weight. An ingredient with
    # ≥50% of the total grams contributes the full weight; small sauce shares still count.
    amount_contrib = _W_AMOUNT * min(math.sqrt(signals.relative_amount / 0.5), 1.0)
    score += amount_contrib

    # Step mention ratio: scale linearly, capped at the weight
    step_contrib = _W_STEPS * min(signals.step_mention_ratio / _STEP_SATURATION, 1.0)
    score += step_contrib

    # Position penalty: only applies to ingredients in the last third of the list.
    # A steeply rising penalty keeps garnish items (last + tiny) well below threshold.
    if signals.total_ingredients > 1:
        position_ratio = signals.position_index / (signals.total_ingredients - 1)
    else:
        position_ratio = 0.0  # single ingredient: no penalty

    if position_ratio > _POSITION_PENALTY_START:
        excess = position_ratio - _POSITION_PENALTY_START
        score -= _W_POSITION * excess * 3.0  # steeper ramp in final third

    return score
