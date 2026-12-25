"""draft_trust.py -- Whether a read draft can be stored without a person checking it (ADR 0095).

A misread or left-out ingredient can hide an allergen, so the reader's own word is not enough:

- **Text and captions** are compared with their source, without a model: every ingredient line has
  to stand there word for word, and nothing in the source that looks like an ingredient may be
  missing from the draft.
- **Photos and PDFs** have no text to compare with: their ingredients are read a second time in a
  request of its own (``second_look``), and both readings have to agree. Handwriting and pages
  that are cut off always go to the person.

In both, a food that only a step names may be missing from the list, so it is asked too.

``judge`` adds four fields to the draft: ``sure``, ``doubts`` (indexes of the ingredient lines to
look at), ``left_out`` (lines of the source or of the second reading, or foods of a step, the draft
does not list) and ``whole_unclear``: more than single lines needs a look (cut off, handwritten,
servings unknown), so the check page shows everything.
"""

from __future__ import annotations

import re
from collections import Counter
from collections.abc import Callable, Iterator
from concurrent.futures import ThreadPoolExecutor
from contextlib import contextmanager
from dataclasses import dataclass, field
from typing import Any

from daolicious_ingest.departments import PLURAL_ENDINGS, normalize
from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.known_foods import is_known_food
from daolicious_ingest.logs import get_logger

_log = get_logger(__name__)

SECOND_READING_PROMPT = """\
You check the ingredient list of a recipe in photos, scans or a PDF. Someone with an allergy \
relies on it. Copy every ingredient line exactly as it is printed: amount, unit, ingredient, notes.

Rules:
- One ingredient per line. Split lines that name several ingredients.
- Do not correct, translate, convert or complete anything. Read letter by letter: "Haselnuss" is \
not "Walnuss", "1/2" is not "1".
- handwritten: true when any ingredient or amount is written by hand, also a note on a printed page.
- servings: the number of portions or people the amounts are for, null when it is not printed.
- complete: true only when the whole ingredient list is in the picture and every line of it is \
readable. False when it is cut off, covered, blurred, or goes on somewhere else."""

SECOND_READING_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "ingredients": {"type": "array", "items": {"type": "string"}},
        "servings": {"type": ["integer", "null"]},
        "handwritten": {"type": "boolean"},
        "complete": {"type": "boolean"},
    },
    "required": ["ingredients", "servings", "handwritten", "complete"],
    "additionalProperties": False,
}

#: Origins that have a source to compare with. A generated dish has none.
_COMPARED = frozenset({"text", "social"})

_FRACTIONS = {"½": "1/2", "¼": "1/4", "¾": "3/4", "⅓": "1/3", "⅔": "2/3", "⅛": "1/8"}
_TOKEN_RE = re.compile(r"\d+(?:[.,/]\d+)?|[^\W\d_]+")
#: The same unit written out or short, so "2 Esslöffel" and "2 EL" are one reading.
_UNITS = {
    "essloeffel": "el", "teeloeffel": "tl", "gramm": "g", "gr": "g", "kilogramm": "kg",
    "kilo": "kg", "milliliter": "ml", "liter": "l", "deziliter": "dl", "packung": "pck",
    "paeckchen": "pck", "pkt": "pck", "stk": "stueck", "prisen": "prise",
}  # fmt: skip
#: Left over between two ingredients of one line these name nothing: "Salz und Pfeffer".
_JOINERS = frozenset({"und", "u", "sowie", "zutaten", "ca", "etwa"})
_HASHTAG_RE = re.compile(r"[#@][\w.]+")
_BULLET_RE = re.compile(r"[•▪◦‣;]+")
#: "Für 4 Personen", "30 Minuten", "180 °C": numbers that are no amount of a food.
_NO_AMOUNT_RE = re.compile(
    r"(?:personen|portionen)\s*:?\s*\d+"
    r"|\d+(?:\s*(?:-|\u2013|bis)\s*\d+)?\s*(?:personen|person|portionen|portion|min(?:uten?|\.)?\b"
    r"|std\b|stunden?|sekunden?|sek\b|tage?\b|°\s*c?|grad)",
    re.IGNORECASE,
)
#: "Für die Tomatensauce:" names a part of the dish, its ingredients follow.
_PART_OF_THE_DISH_RE = re.compile(r"(?:f(?:ü|ue)r|zu[mr])\s[^\d,]+:$", re.IGNORECASE)
_STEP_NUMBER_RE = re.compile(r"^\d{1,2}[.)]\s+")
#: How many the amounts are for, in front of or behind its word: "4 Personen", "Portionen: 4".
_SERVINGS_RE = re.compile(
    r"(\d+)(?:\s*(?:-|\u2013|bis)\s*(\d+))?\s*(?:personen|person|portionen|portion|leute|esser)\b"
    r"|(?:personen|portionen|portionsanzahl)\s*:?\s*(\d+)"
    r"|\bf(?:ü|ue)r\s+(\d+)\s*[:.)]?\s*$",
    re.IGNORECASE | re.MULTILINE,
)
#: In a step these stand for what is listed, or are no food there ("braten", "eine Dose").
_NOT_ASKED = frozenset({"gemuese", "fleisch", "obst", "braten", "dose", "deckel", "kuchen"})
#: "Kokosmilch" in the list does not explain "Milch" in a step: these have to be listed themselves.
_LISTED_THEMSELVES = frozenset({"milch", "butter", "sahne", "rahm", "joghurt", "quark", "kaese"})
#: "Hähnchen" and "Hähnchenfleisch" in a step are the "Hähnchenbrust" of the list.
_CUTS = (
    "fleisch",
    "brust",
    "brueste",
    "filet",
    "filets",
    "schenkel",
    "keule",
    "keulen",
    "hack",
    "zehe",
    "zehen",
)
_PASTA = frozenset({"nudel", "nudeln", "pasta"})
_PASTA_KINDS = frozenset({
    "spaghetti", "penne", "fusilli", "tagliatelle", "linguine", "rigatoni", "farfalle",
    "makkaroni", "hoernli", "lasagneblaetter", "conchiglie", "orecchiette", "bucatini",
})  # fmt: skip
#: Shorter words also end others by chance: "Ei" in "Brei".
_HEAD_MIN = 4
#: A step is a sentence. "Salz" alone is an ingredient, also when a step names salt.
_STEP_WORDS = 5


@dataclass
class _Line:
    """One line of the source and which of its words the draft's ingredients account for."""

    text: str
    words: list[str]
    used: list[bool] = field(default_factory=list)

    def __post_init__(self) -> None:
        self.used = [False] * len(self.words)

    def take(self, words: list[str]) -> bool:
        """Mark the first free place where *words* stand next to each other."""
        size = len(words)
        for start in range(len(self.words) - size + 1):
            span = slice(start, start + size)
            if self.words[span] == words and not any(self.used[span]):
                self.used[span] = [True] * size
                return True
        return False

    def left(self) -> list[str]:
        pairs = zip(self.words, self.used, strict=True)
        return [word for word, used in pairs if not used and word not in _JOINERS]


def words_of(text: str) -> list[str]:
    """Words and numbers as they are compared: "200g Mehl" and "200 g Mehl" are the same."""
    for sign, plain in _FRACTIONS.items():
        text = text.replace(sign, f" {plain} ")
    return [_plain(token) for token in _TOKEN_RE.findall(text)]


def _plain(token: str) -> str:
    if token[0].isdigit():
        return token.replace(",", ".")
    word = normalize(token) or token.lower()
    return _UNITS.get(word, word)


@contextmanager
def second_look(
    ask: Callable[..., dict[str, Any]], photos: list[dict[str, Any]]
) -> Iterator[Callable[[], dict[str, Any]] | None]:
    """The second reading of *photos*, side by side with the first, so nobody waits longer.

    Gives what ``judge`` calls for it; None without photos. A reading that fails is empty, and an
    empty one makes nobody sure.
    """

    def read() -> dict[str, Any]:
        try:
            return ask(
                [*photos, {"type": "text", "text": "Copy the ingredient list."}],
                system=SECOND_READING_PROMPT,
                schema=SECOND_READING_SCHEMA,
                max_tokens=3000,
            )
        except DraftError as exc:
            _log.warning("Second reading failed: %s", exc)
            return {}

    if not photos:
        yield None
        return
    with ThreadPoolExecutor(max_workers=1) as pool:
        yield pool.submit(read).result


def judge(
    draft: dict[str, Any], source: str, second: Callable[[], dict[str, Any]] | None = None
) -> dict[str, Any]:
    """*draft* with ``sure``, ``doubts`` and ``left_out``.

    *source* is the text it was read from, *second* gives the second reading of a photo.
    """
    lines: list[str] = draft["ingredients"]
    doubts, certain = _own_doubts(draft), False
    left_out: list[str] = []
    if second is not None:
        reading = second()
        found, left_out = _compare_readings(lines, reading)
        doubts |= found
        if source:  # words sent along with the photo may name what neither reading lists
            left_out += [
                line for line in _compare_with_text(draft, source)[1] if line not in left_out
            ]
        certain = (
            reading.get("handwritten") is False
            and reading.get("complete") is True
            and reading.get("servings") == draft["servings"]
        )
    elif draft["source_kind"] in _COMPARED and not draft["translated_from"]:
        found, left_out = _compare_with_text(draft, source)
        doubts |= found
        certain = _servings_stand_there(draft, source)
    left_out += _foods_only_in_steps(draft, left_out)
    whole_unclear = (
        not certain
        or bool(draft["translated_from"] or draft["unit_origin"])
        or not (draft["title"] and draft["instructions"])
    )
    return {
        **draft,
        "sure": not (whole_unclear or doubts or left_out or draft["uncertain"]),
        "doubts": sorted(doubts),
        "left_out": left_out,
        "whole_unclear": whole_unclear,
    }


def _foods_only_in_steps(draft: dict[str, Any], left_out: list[str]) -> list[str]:
    """Foods the steps name and no ingredient line has, as the step writes them."""
    listed = {word for line in [*draft["ingredients"], *left_out] for word in words_of(line)}
    found: dict[str, str] = {}
    for step in draft["instructions"]:
        # "würzen", "braten": foods are nouns, unless somebody writes everything small.
        small = step[1:] == step[1:].lower()
        for token in _TOKEN_RE.findall(step):
            word = _plain(token)
            if (
                (small or not token.islower())
                and word not in found
                and _is_unlisted_food(word, listed)
            ):
                found[word] = token
    return list(found.values())


def _is_unlisted_food(word: str, listed: set[str]) -> bool:
    if word in _NOT_ASKED or word[0].isdigit() or word.endswith("wasser"):
        return False
    if not is_known_food(word) or (word in _PASTA and listed & _PASTA_KINDS):
        return False
    if word == "eiweiss" and listed & {"ei", "eier"}:
        return False
    return not any(_stands_for(word, other) for other in listed)


def _stands_for(word: str, listed: str) -> bool:
    """Whether *word* in a step means *listed*: "Zwiebelringe", "Nudeln" for "Bandnudeln"."""
    forms, others = _forms(word), _forms(listed)
    if forms & others:
        return True
    if not forms & _LISTED_THEMSELVES and any(
        len(form) >= _HEAD_MIN and other.endswith(form) for form in forms for other in others
    ):
        return True
    # "Buttermilch" is no butter: what follows is a food of its own.
    return any(
        len(other) >= _HEAD_MIN
        and word.startswith(other)
        and not is_known_food(word.removeprefix(other))
        for other in others
    )


def _forms(word: str) -> set[str]:
    """The word, what it may be in the singular, and the animal a cut is from."""
    return {word} | {
        word.removesuffix(ending)
        for ending in (*PLURAL_ENDINGS, *_CUTS)
        if ending and len(word.removesuffix(ending)) > 1
    }


def _own_doubts(draft: dict[str, Any]) -> set[int]:
    """The lines the reader itself was not sure of."""
    unsure = [words_of(line) for line in draft["uncertain"]]
    return {i for i, line in enumerate(draft["ingredients"]) if words_of(line) in unsure}


def _servings_stand_there(draft: dict[str, Any], source: str) -> bool:
    """The amounts per portion depend on it, so a guessed number is not sure."""
    said = {number for match in _SERVINGS_RE.findall(source) for number in match if number}
    return draft["servings"] is None or str(draft["servings"]) in said


def _compare_readings(lines: list[str], reading: dict[str, Any]) -> tuple[set[int], list[str]]:
    """Lines only the first reading has, and lines only the second has."""
    again = [str(line).strip() for line in reading.get("ingredients") or [] if str(line).strip()]
    free = Counter(tuple(words_of(line)) for line in again)
    doubts: set[int] = set()
    for i, line in enumerate(lines):
        key = tuple(words_of(line))
        if key and free[key] > 0:
            free[key] -= 1
        else:
            doubts.add(i)
    left_out: list[str] = []
    for line in again:
        key = tuple(words_of(line))
        if free[key] > 0:
            free[key] -= 1
            left_out.append(line)
    return doubts, left_out


def _compare_with_text(draft: dict[str, Any], source: str) -> tuple[set[int], list[str]]:
    """Lines that do not stand in the text, and lines of the text the draft does not have."""
    texts = _lines_of(_HASHTAG_RE.sub(" ", source))
    text_lines = [_Line(text, words_of(text)) for text in texts]
    # The shortest first: "Salz" is the line of the list, not a word of a step.
    by_length = sorted(text_lines, key=lambda line: len(line.words))
    doubts: set[int] = set()
    # Long lines pick first, so "Salz" does not take a word of "1 Prise Salz".
    wanted = sorted(enumerate(draft["ingredients"]), key=lambda pair: -len(words_of(pair[1])))
    for i, ingredient in wanted:
        words = words_of(ingredient)
        if not words or not any(line.take(words) for line in by_length):
            doubts.add(i)
    title = words_of(draft["title"])
    # "Zitronenpasta, so einfach!": the dish is no ingredient the draft misses.
    listed = {word for line in draft["ingredients"] for word in words_of(line)} | set(title)
    steps = [words_of(step) for step in draft["instructions"]]
    in_list = _list_lines(text_lines)
    left_out = [
        line.text
        for i, line in enumerate(text_lines)
        if line.words != title and _misses_food(line, steps, listed, in_list=i in in_list)
    ]
    return doubts, left_out


def _lines_of(source: str) -> list[str]:
    """Lines and bullets. An empty line stays: it ends the ingredient list."""
    texts: list[str] = []
    for line in source.splitlines():
        parts = [part.strip() for part in _BULLET_RE.split(line)]
        texts += [_STEP_NUMBER_RE.sub("", part) for part in parts if part] or [""]
    return texts


def _list_lines(lines: list[_Line]) -> set[int]:
    """The ingredient list: from the first line with an ingredient on, with the lines next to it.

    A step that names an ingredient alone ("Salz") can only widen it, which means more to check.
    """
    taken = [i for i, line in enumerate(lines) if any(line.used)]
    if not taken:
        return set()
    first, last = taken[0], taken[-1]
    while first > 0 and _is_short(lines[first - 1]):
        first -= 1
    while last + 1 < len(lines) and _is_short(lines[last + 1]):
        last += 1
    return set(range(first, last + 1))


def _is_short(line: _Line) -> bool:
    return 0 < len(line.words) < _STEP_WORDS and not _is_heading(line)


def _is_heading(line: _Line) -> bool:
    """ "Für den Teig:", "Zutaten für 4 Personen", "Zubereitung"."""
    return line.text.endswith(":") or bool(
        re.match(
            r"(?:zutaten|zubereitung|anleitung|portionen|personen|f(?:ü|ue)r \d)",
            line.text,
            re.IGNORECASE,
        )
    )


def _misses_food(line: _Line, steps: list[list[str]], listed: set[str], *, in_list: bool) -> bool:
    """Whether the line may name an ingredient the draft does not have."""
    left = line.left()
    if not left or _PART_OF_THE_DISH_RE.match(line.text):
        return False
    if any(line.used):
        return not _is_heading_with_food(line, left)
    if _is_step(line, steps, listed, in_list=in_list):
        return False
    foreign = [word for word in left if word not in listed]
    if any(is_known_food(word) for word in foreign):
        return True
    amounts = (word for word in words_of(_NO_AMOUNT_RE.sub(" ", line.text)) if word[0].isdigit())
    return not _is_heading(line) and (in_list or any(amounts))


def _is_step(line: _Line, steps: list[list[str]], listed: set[str], *, in_list: bool) -> bool:
    """A step as a whole, or a sentence of one. "Salz" in the list is no step that names salt.

    Nor is "2 EL Butter zum Braten" there, although a step can hold all of its words.
    """
    if not in_list and line.words in steps:
        return True
    if in_list and (
        line.words[0][0].isdigit() or any(_is_unlisted_food(word, listed) for word in line.words)
    ):
        return False
    return len(line.words) >= _STEP_WORDS and any(
        set(step).issuperset(line.words) for step in steps
    )


def _is_heading_with_food(line: _Line, left: list[str]) -> bool:
    """ "Zum Garnieren: Petersilie": the words in front of the colon name no food."""
    before, colon, _ = line.text.partition(":")
    head = words_of(before)
    return (
        bool(colon)
        and left == [word for word in head if word not in _JOINERS]
        and not any(line.used[: len(head)])
        and not any(is_known_food(word) for word in head)
    )
