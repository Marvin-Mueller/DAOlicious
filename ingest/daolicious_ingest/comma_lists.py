"""Lines that list several foods with commas: "Zwiebeln, Tomaten und Gurken", "Salz, Pfeffer".

A comma usually starts a note on the food in front of it ("Zwiebeln, fein gehackt", "Zitrone,
Saft"), and the name drops it. When a second food follows instead, dropping it would hide that
food from the histamine and lactose rating, so such a line is joined with "und" like "Zwiebeln
und Tomaten" and the knowledge base rates every food (sources.md, "joined lines").
"""

from __future__ import annotations

import re
from collections.abc import Callable

from daolicious_ingest.alternative_names import alternative_name
from daolicious_ingest.alternative_notes import (
    UNREAD_OPENING_RE,
    says_no_food,
    without_opening,
)
from daolicious_ingest.departments import OTHER, department_of
from daolicious_ingest.describing_words import (
    HOLDS_MORE_RE,
    PRESERVED_RE,
    describes_what_follows,
    names_another_food,
    only_describes,
)
from daolicious_ingest.either_or import (
    NOT_A_FOOD,
    STATE_WORDS,
    alternatives,
    named_foods,
)
from daolicious_ingest.kinds_behind import kinds_behind
from daolicious_ingest.known_foods import is_known_food
from daolicious_ingest.lactose_free_notes import (
    LACTOSE_FREE_PART_RE,
    LACTOSE_FREE_RE,
    MARK,
    MARK_RE,
    is_lactose_free_kind,
    note_lactose_free,
    with_note,
)
from daolicious_ingest.parts_of_a_food import PARTS_OF_A_FOOD

_AND = " und "
_MIN_FOODS = 2

# Not the decimal comma of "1,5 dl".
_COMMA_RE = re.compile(r"\s*[,;](?:\s+|(?=[^\s\d]))")
# The last foods of the list. "oder" too: which of the foods it offers a choice of is open
# ("Salz, Pfeffer, Thymian oder Rosmarin"), and rating all of them is the safe reading.
_LAST_JOINER_RE = re.compile(r"(?:^|\s+)(?:und|sowie|plus|oder|bzw\.?|u\.|&|\+)\s+")
_FOODS_OF_A_LINE_RE = re.compile(rf"{_COMMA_RE.pattern}|{_LAST_JOINER_RE.pattern}")
_OR_JOINER_RE = re.compile(r"\s+(?:oder|bzw\.?)\s+")
_AND_JOINER_RE = re.compile(r"(?:^|\s+)(?:und|sowie|plus|u\.|&|\+)\s+")
# "Rindfleisch, 300 g Braten": with an amount of its own a cut is a second food.
_AMOUNT_RE = re.compile(r"[\d¼½¾⅓⅔]|\b(?:eine?[nr]?|zwei|drei|vier|einige|mehrere|paar)\b", re.I)
# What to do with the food in front: "Poulet, Hühnerhaut entfernt". One noun only, so that
# "Zwiebeln, Tomaten Kerne entfernt" keeps the tomato. Or that a choice may be both.
_REMARK_RE = re.compile(
    r"(?:(?:der|die|das|den)\s+)?[\w-]+\s+entfern(?:t|en)|(?:gerne?\s+)?(?:auch\s+)?beides", re.I
)
# German nouns: the piece names a thing, not only a state ("fein gehackt"). No unit ("2 EL") and
# no quoted hint ("siehe «Gewusst wie»").
_NOUN_RE = re.compile(r"(?<![\w«-])(?:[A-ZÄÖÜ][\w-]*[a-zäöüß]|[A-ZÄÖÜ]{3,})(?!\w)")

# A piece that opens with one of these says something of the food in front of it:
# "Hackfleisch, vom Rind", "Joghurt, ohne Zucker", "Kartoffeln, Sorte Charlotte".
_NOTE_START_WORDS = """
    ab alternativ als am an auf aus bei bis bzw ca circa davon dazu ersatzweise eventuell evtl für
    fuer gemischt grösse größe im in inkl inklusive je klasse marke max min mind nur oder pro
    qualität sorte statt typ vom von vor wenn wie z
"""
_NOTE_STARTS = (NOT_A_FOOD - {"etwas"}) | frozenset(_NOTE_START_WORDS.split())
# These say how much or whether at all, and a food may follow: "ca. 200 g Mehl", "evtl. Rahm".
_HOW_MUCH_RE = re.compile(
    r"(?:\s*(?:(?:ca|evtl|max|min|mind)\b\.?|(?:circa|etwas?|ungefähr|eventuell|optional|auch"
    r"|mindestens|maximal|höchstens|ein\s+(?:wenig|bisschen)"
    r"|(?:nach|bei)\s+(?:belieben|bedarf|wunsch)|pro\s+(?:person|portion))\b"
    r"|(?:nur|je)(?=\s+(?:\d|wenig|etwas)))\s*)+",
    re.IGNORECASE,
)
# In front of the whole list: "Für die Sauce: Tomaten, Rahm", "Zum Bestreuen Parmesan, Salz",
# "Nur Tomaten, Salz". Never more than the opening itself, a food may follow without a colon.
_HEADING_RE = re.compile(
    r"\s*(?:(?:f(?:ü|ue)r(?:s|\s+(?:die|den|das|dem|eine?n?|\d+))?+|zu[mr])\s+[^\s:,]+"
    r"(?:\s*:\s*|\s+)|nur\s+)(?=\S)",
    re.IGNORECASE,
)
# "Für die Form, Butter, Mehl": only what the list is for. Listed, any other word may be a food.
_ONLY_PURPOSE_RE = re.compile(
    r"\s*(?:f(?:ü|ue)r(?:s|\s+(?:die|den|das|eine?n?))?|zu[mr])\s+(?:(?:\w*(?:form|blech|pfanne))"
    r"|garnieren|garnitur|bestreuen|bestäuben|bestreichen|bepinseln|einfetten|ausfetten"
    r"|ausstreichen|ausbuttern|dekorieren|dekoration|deko|verzieren|servieren|braten|anbraten"
    r"|frittieren|backen|kochen|abschmecken|würzen|teig|belag|füllung|guss|glasur|sauce|marinade)"
    r"\s*:?\s*",
    re.IGNORECASE,
)
# "(oder z. B. Tomaten)", "(oder mit Rahm)": in front of the food an alternative names.
_ALTERNATIVE_OPENING_RE = re.compile(
    r"^\s*(?:(?:z\.?\s?b\.?|zum\s+beispiel|mit|vo[nm]|besser|lieber|wahlweise|alternativ"
    r"|ersatzweise)\s+)+",
    re.IGNORECASE,
)
# "Butter, oder Margarine": another food for the one in front.
OTHERWISE = r"(?:oder|bzw\.?|alternativ|ersatzweise)"
_OTHERWISE_RE = re.compile(rf"\s*{OTHERWISE}\s+", re.IGNORECASE)
# "Erbsen, TK-Ware", "spinat, tiefgekühlter": the state, whatever its ending. Not "TK-Erbsen".
_FROZEN_RE = re.compile(
    r"(?:tk|tiefkühl)(?:-?(?:ware|kost|produkte?))?|(?:tief)?gefroren\w*|tiefgekühlt\w*"
)
# "Schokolade, 70 % Kakao" says what its food holds; "35% Rahm" and "3,5%ige Milch" are foods.
_NUMBER = r"\d+(?:[.,]\d+)?\s*"
_SHARE = (
    r"(?:(?:mindestens\s|maximal\s|(?:mind|min|max)\.)\s*)?"
    rf"(?:(?:{_NUMBER}[-\u2013]\s*)?{_NUMBER})?%(?:ige[mnrs]?)?"
)
_HELD = (
    r"(?:\w*(?:anteil|gehalt)|[kc]a[kc]ao(?:masse|bestandteile)?|(?:milch)?fett|f\.?\s*i\.?\s*tr?"
    r"|trockenmasse|säure|frucht|alkohol|vol)\b"
)
_DRY_MATTER = r"(?:\s*(?:i\.\s*(?:d\.\s*)?T(?:r\b)?\.?|in\s+(?:der\s+)?Trockenmasse\b))?"
#: The same as a pattern: "45 % Fett i. Tr.", "3,5 %", never the start of "3,5%ige Milch".
SHARE_NOTE = rf"{_SHARE}(?!\w)(?:\s*{_HELD}\.?{_DRY_MATTER})?"
_SHARE_OF_FRONT_RE = re.compile(rf"\s*{_SHARE}\s*{_HELD}", re.IGNORECASE)
_SHARE_RE = re.compile(rf"\s*{_SHARE}(?:$|\s+(?!{_HELD}))", re.IGNORECASE)
# As beer_names.py writes it. No unknown noun is a note on it: "1 Glas Helles, Mandelmus".
_WRITTEN_OUT_BEER_RE = re.compile(r"\b(?:hell|dunkl)es bier$", re.IGNORECASE)
# A bracketed alternative, carried the same way: "Zucchini (oder Tomaten), Zwiebeln".
_OR_MARK_RE = re.compile(r"\s*\[oder ([^\]]+)\]")


def alternative_mark(text: str, name_of: Callable[[str], str]) -> str:
    """The foods of a bracket "(oder …)" as a mark behind the food they can stand for.

    A list rates them all, so "(oder Aubergine oder Tomaten)" counts too. Empty for no food.
    """
    foods = [name for name, _ in _alternative_foods(text, name_of)]
    return f" [oder {'|'.join(foods)}]" if foods else ""


def is_note_in_a_list(part: str, line: str) -> bool:
    """Whether *part* of the list *line* is a part, pack or kind of a food: "Nuss" of the veal.

    Never with an amount of its own: "1 dl Saft" is used too.
    """
    if any(c.isdigit() for c in part):
        return False
    kinds = kinds_behind(line, line).union(
        *(kinds_behind(food, food) for food in _FOODS_OF_A_LINE_RE.split(line))
    )
    words = [w.strip(".:") for w in part.lower().split()]
    return bool(words) and all(
        w in PARTS_OF_A_FOOD or w in kinds or _only_describes(w) for w in words
    )


def listed_foods(text: str, name_of: Callable[[str], str]) -> str | None:
    """The joined name of the foods *text* lists with commas, or None when it names one food.

    ``name_of`` gives the canonical name of one piece. A note stays with the food in front of it
    ("Rindfleisch, gehackt, Zwiebeln"). None unless a food behind the comma is known by its
    department or to the knowledge base; then an unknown noun counts too, so the rating shows a
    gap instead of losing it.
    """
    if "," not in text and ";" not in text:
        return None
    has_capitals = text != text.lower()
    text = LACTOSE_FREE_PART_RE.sub(MARK, text)
    parts = [p for p in _COMMA_RE.split(text) if p]
    # "Zitronen-, Orangen- und Limettensaft" shares its last part.
    if len(parts) < _MIN_FOODS or any(p.endswith("-") for p in parts):
        return None

    found = _Foods(name_of, has_capitals=has_capitals)
    for i, part in enumerate(parts):
        if describes_what_follows(parts[i:]) and not found.may_be_a_food(part):
            found.skip(part)
        else:
            found.read(part)
    return found.joined()


class _Foods:
    """The foods of one line while its comma parts are read from left to right."""

    def __init__(self, name_of: Callable[[str], str], *, has_capitals: bool) -> None:
        self._name_of = name_of
        self._has_capitals = has_capitals
        self._foods: list[str] = []
        # What else a food may be and what makes it lactose-free, by its place in the list.
        self._others: dict[int, list[tuple[str, str | None]]] = {}
        self._lactose_free: dict[int, str] = {}
        self._parts_with_food = 0
        self._has_choice = False
        self._has_known_choice = False
        self._openings: list[str] = []  # "Säuerliche" of "Säuerliche, feste Äpfel"
        self._said_of_next: list[str] = []  # "geräucherte, feine forelle" is no fresh trout
        self._said_in_front: dict[int, str] = {}  # the same, by the place of the food
        # While notes on it may follow: as written, and its place in _others.
        self._last_choice = ("", 0)
        self._is_one_choice = False  # "Butter oder Margarine", with no other food
        self._mixed = ""  # "Butter oder Margarine und Salz" as written, a choice next to a food

    def may_be_a_food(self, part: str) -> bool:
        """Behind a food a capital marks a noun: "Zwiebeln, Gewürfeltes, frisches Brot"."""
        says_more = PRESERVED_RE.search(part) or HOLDS_MORE_RE.search(part)
        return bool(self._foods) and (part[0].isupper() or says_more is not None)

    def skip(self, part: str) -> None:
        """Pass over a comma part that only describes what follows it."""
        if not self._foods:
            self._openings.append(part)
        if names_another_food(part):
            self._said_of_next.append(part)

    def _add_food(self, piece: str) -> None:
        self._said_in_front[len(self._foods)] = " ".join([*self._said_of_next, ""]).lower()
        self._foods.append(piece)
        self._said_of_next = []

    def _named(self, food: int) -> str:
        return self._said_in_front[food] + self._name_of(self._foods[food])

    def read(self, marked_part: str) -> None:
        """Take the foods and notes of one comma part."""
        before = len(self._foods)
        part = _without_opening(
            _OR_MARK_RE.sub("", marked_part), self._name_of, is_first=not before
        )
        if before and (otherwise := _OTHERWISE_RE.match(part)):
            part = self._read_otherwise(part[otherwise.end() :])
        if not before:
            state = MARK_RE.sub("", part)
            if _only_describes(state):  # not "Frische oder" of "Frische oder getrocknete Tomaten"
                self.skip(state)
                self._said_of_next += MARK_RE.findall(part)
            self._is_one_choice = not _AND_JOINER_RE.search(part)
            is_mixed = not self._is_one_choice and _OR_JOINER_RE.search(part)
            self._mixed = MARK_RE.sub("", part) if is_mixed else ""
        # "mit Butter oder Margarine" is one note, not a note and a food.
        pieces = [part] if _opens_a_note(part) else filter(None, _LAST_JOINER_RE.split(part))
        for piece in pieces:
            self._read_piece(
                _without_opening(piece, self._name_of, is_first=False), before_comma=not before
            )
        bracketed = [n for names in _OR_MARK_RE.findall(marked_part) for n in names.split("|")]
        self._add_others(len(self._foods) - 1, [(name, None) for name in bracketed])
        self._parts_with_food += len(self._foods) > before

    def _read_otherwise(self, text: str) -> str:
        """Take what the food in front may be instead; returns the text behind it.

        Only up to the next "und": "Butter, oder Margarine und Mehl" always needs the flour.
        """
        choice, *rest = _AND_JOINER_RE.split(text, maxsplit=1)
        named = _alternative_foods(choice, self._name_of)
        food = len(self._foods) - 1
        written = "" if rest or len(named) != 1 else _alternative_text(choice, self._name_of)
        self._last_choice = (written, len(self._others.get(food, [])))
        self._add_others(food, named)
        self._has_choice |= bool(named)
        self._has_known_choice |= any(_is_food(name) for name, _ in named)
        return "".join(rest)

    def _say_of_choice(self, note: str) -> None:
        """Name "Reis, oder Lachs, geräuchert" by the smoked fish."""
        written, place = self._last_choice
        if written:
            self._last_choice = (f"{written}, {note}", place)
            others = self._others[len(self._foods) - 1]
            others[place] = (self._name_of(self._last_choice[0]), others[place][1])

    def _add_others(self, food: int, names: list[tuple[str, str | None]]) -> None:
        self._others.setdefault(max(food, 0), []).extend(names)

    def _read_piece(self, marked: str, *, before_comma: bool) -> None:
        said = LACTOSE_FREE_RE.fullmatch(marked.strip())
        marks = [said["free"]] if said else MARK_RE.findall(marked)
        unmarked = "" if said else MARK_RE.sub("", marked)
        piece = _SHARE_RE.sub(" ", unmarked).strip()
        name = self._name_of(piece)
        foods = self._foods
        # "Erbsen frisch oder TK, Butter": behind the first food a bare state is a note.
        is_note = bool(foods) and (
            _opens_a_note(piece)
            or _only_describes(piece)
            # "Salz + 20 g gesalzene, geröstete Pistazien"
            or _only_describes(name)
            # "Butter + 1 TL für die Form, Mehl": more of the food in front.
            or _ONLY_PURPOSE_RE.fullmatch(name) is not None
        )
        if before_comma and not is_note:
            # A note needs a food and a comma in front of it, so whatever stands first is a food.
            if _only_describes(piece) or not name or _ONLY_PURPOSE_RE.fullmatch(piece):
                return
            self._add_food(piece)
        elif is_lactose_free_kind(name, self._name_of(foods[-1]), self._name_of):
            foods[-1] = piece
        elif not _SHARE_OF_FRONT_RE.match(unmarked) and _names_a_food(
            piece, name, foods[-1], self._name_of, has_capitals=self._has_capitals
        ):
            self._add_food(piece)
            self._last_choice = ("", 0)
        else:
            foods[-1] += f", {piece}"
            self._say_of_choice(piece)
        if marks:
            note_lactose_free(self._lactose_free, len(foods) - 1, marks)

    def joined(self) -> str | None:
        """The name of the list, the choice of a line that has only one, or None."""
        others = [name for names in self._others.values() for name, _ in names]
        if self._has_choice and self._parts_with_food < _MIN_FOODS:
            joiner = " oder " if self._is_one_choice else _AND
            foods = joiner.join(dict.fromkeys(map(self._named, range(len(self._foods)))))
            if self._mixed:
                foods = self._said_in_front[0] + self._name_of(self._mixed)
            choice = " oder ".join(dict.fromkeys([foods, *others]))
            return _AND.join([*self._unread_openings(), choice])
        # Behind an opening the comma rule would keep only "säuerliche" of "Säuerliche, feste
        # Äpfel und Butter", so such a line is always named here.
        if not (self._openings and self._foods):
            if self._parts_with_food < _MIN_FOODS:
                return None  # "Butter oder Margarine, weich" keeps its choice
            # A food behind ", oder" counts, one in a bracket ("Rahm (oder Milch), kühl") does not.
            second_is_known = self._has_known_choice or any(
                _is_food(_without_states(name))
                for food in self._foods[1:]
                for name in named_foods(self._name_of(food))
            )
            if not (second_is_known or _WRITTEN_OUT_BEER_RE.search(self._foods[0])):
                return None
        # A choice inside the list ("Öl/Butter, Mehl") is joined with "und" for the same reason.
        names: list[str] = []
        for i in range(len(self._foods)):
            names += with_note(alternatives(self._named(i)), self._lactose_free.get(i))
            for name, lactose_free in self._others.get(i, []):
                names += with_note([name], lactose_free)
        is_choice = self._parts_with_food < _MIN_FOODS and self._is_one_choice
        listed = (" oder " if is_choice else _AND).join(dict.fromkeys(names))
        return _AND.join(dict.fromkeys([*self._unread_openings(), listed]))

    def _unread_openings(self) -> list[str]:
        """The openings that may make another food of it: "Gefüllte, frische Nudeln, Rahm".

        They stay in front as an unknown food, so the line keeps its gap. So do those of a single
        food with an unread note ("feste gurken, eingelegt").
        """
        # Typed small in front of a noun, the comma rule drops it as well ("gesalzene, geröstete
        # Pistazien").
        if not self._openings or (self._has_capitals and self._openings[0][0].islower()):
            return []
        notes = [note for food in self._foods for note in food.split(", ")[1:]]
        if self._parts_with_food < _MIN_FOODS and (
            not all(map(_only_describes, notes)) or PRESERVED_RE.search(", ".join(notes))
        ):
            unread = [part for part in self._openings if not names_another_food(part)]
        else:
            unread = [part for part in self._openings if HOLDS_MORE_RE.search(part)]
        return list(map(str.lower, unread))


def _is_food(name: str) -> bool:
    return department_of(name) != OTHER or is_known_food(name)


def _without_opening(part: str, name_of: Callable[[str], str], *, is_first: bool) -> str:
    """*part* without the heading of the list and without how much of the food it takes."""
    if is_first and (heading := _HEADING_RE.match(part)):
        rest = _without_amount_words(part[heading.end() :])
        # "Zum Braten geeignet" leaves no food behind the opening.
        says_more = ":" not in heading[0] and _only_describes(rest)
        if name_of(rest) and not says_more and not _opens_a_note(rest):
            return rest
    return _without_amount_words(part)


def _without_amount_words(text: str) -> str:
    return text[how_much.end() :] if (how_much := _HOW_MUCH_RE.match(text)) else text


def _only_describes(text: str) -> bool:
    """ "sehr reife", "rot gefärbte", "frisch oder TK": every word says how a food is.

    An unknown word may be a food, whatever its ending ("sauerkraut", "champagner"), and is kept.
    """
    words = text.split()
    return bool(words) and all(_is_state(w.lower()) or only_describes(w) for w in words)


def _alternative_text(marked: str, name_of: Callable[[str], str]) -> str:
    """ "besser Margarine [vegan]" as "Margarine"; "für Käse Spätzle" keeps the cheese."""
    unmarked = without_opening(_ALTERNATIVE_OPENING_RE.sub("", MARK_RE.sub("", marked)).strip())
    if UNREAD_OPENING_RE.fullmatch(unmarked):
        return unmarked
    return _without_opening(unmarked, name_of, is_first=True)


def _alternative_foods(text: str, name_of: Callable[[str], str]) -> list[tuple[str, str | None]]:
    """The foods *text* offers instead of another ("Margarine oder Rahm"), each with its note."""
    foods: list[tuple[str, str | None]] = []
    for marked in re.split(r"\s+oder\s+", text):
        # Asked before the preposition goes: "vom Vortag" would be left as "Vortag".
        if says_no_food(MARK_RE.sub("", marked).lower()):
            continue
        part = without_opening(_alternative_text(marked, name_of))
        name = alternative_name(part, name_of)
        # "Zucchini (oder tomaten)": this word was meant as a food even without its capital.
        has_capitals = _NOUN_RE.search(part) is not None
        if name and (
            UNREAD_OPENING_RE.fullmatch(part)
            or _names_a_food(part, name, "", name_of, has_capitals=has_capitals)
        ):
            note = next(iter(MARK_RE.findall(marked)), None)
            foods += [(food, note) for food in named_foods(name)]
    return foods


def _is_state(word: str) -> bool:
    return word in STATE_WORDS or _FROZEN_RE.fullmatch(word) is not None


def _without_states(name: str) -> str:
    return " ".join(w for w in name.split() if not _is_state(w))


def _opens_a_note(piece: str) -> bool:
    first = piece.lower().split(maxsplit=1)[:1]
    return any(w in _NOTE_STARTS or w.rstrip(".:") in _NOTE_STARTS for w in first)


def _names_a_food(
    piece: str, name: str, front: str, name_of: Callable[[str], str], *, has_capitals: bool
) -> bool:
    """Whether *piece*, with the canonical *name*, is a food of its own behind *front*."""
    # The name too: "Dose im eigenen Saft" opens with its unit.
    if not name or any(_opens_a_note(text) for text in (piece, name)):
        return False
    if not _without_states(name):
        return False
    if _REMARK_RE.fullmatch(piece):
        return False
    is_kind = front and not _AMOUNT_RE.search(piece)
    parts = PARTS_OF_A_FOOD | (kinds_behind(front, name_of(front)) if is_kind else frozenset())
    if has_capitals:
        nouns = [noun.lower() for noun in _NOUN_RE.findall(piece)]
        if not nouns or any(noun not in parts and not _is_state(noun) for noun in nouns):
            return bool(nouns)
    # Without a noun to go by, a food must be left when the parts and packs are taken away:
    # "1 zehe knoblauch" and "tomaten geschält" are foods, "saft" and "filet tk" are not.
    left = [w for w in _without_states(name).split() if w not in parts and not _only_describes(w)]
    rest = " ".join(left)
    if not left or _opens_a_note(rest):
        return False
    # Capitals mark the foods, so a small word is only one when it is known. Without them an
    # unknown word stays visible as a gap.
    return not has_capitals or _is_food(rest)
