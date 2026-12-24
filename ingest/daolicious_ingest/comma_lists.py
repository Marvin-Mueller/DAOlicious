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
from daolicious_ingest.departments import OTHER, department_of
from daolicious_ingest.describing_words import only_describes
from daolicious_ingest.either_or import (
    NOT_A_FOOD,
    STATE_WORDS,
    alternatives,
    named_foods,
)

_AND = " und "
_MIN_FOODS = 2

# Not the decimal comma of "1,5 dl".
_COMMA_RE = re.compile(r"\s*[,;](?:\s+|(?=[^\s\d]))")
# The last foods of the list. "oder" too: which of the foods it offers a choice of is open
# ("Salz, Pfeffer, Thymian oder Rosmarin"), and rating all of them is the safe reading.
_LAST_JOINER_RE = re.compile(r"(?:^|\s+)(?:und|sowie|plus|oder|bzw\.?|u\.|&|\+)\s+")
_AND_JOINER_RE = re.compile(r"(?:^|\s+)(?:und|sowie|plus|u\.|&|\+)\s+")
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
# A word that alone names a part, a cut or a kind of the food in front of it, not a second food:
# "Limetten, Saft", "Lachs, Filet", "Butter, Flocken".
_PART_WORDS = """
    abrieb bio blatt blätter blättchen brust brüste dip filet filets
    fleisch flocken form fruchtfleisch grün hals haut huft hüfte julienne keule keulen kern
    kerne knolle knollen körner mark mühle nadeln natur nuggets pulver püree rinde
    röschen rücken saft samen schale schalen schenkel schnitzel schote schoten schulter
    stange stangen steak steaks stiel stiele streifen stück stücke tranche tranchen vollkorn
    weisse weiße würfel würfeli würfelchen zehe zehen zeste zesten zweig
    zweige cm minute minuten std stunde stunden tag tage tagen woche wochen monat monate monaten
    jahr jahre jahren grad flüssig abtropfgewicht
"""
# What the food in front of it is packed in: "Thunfisch, Dose, Saft abgegossen".
_PACK_WORDS = "beutel dose dosen flasche glas karton packung päckchen tetrapak tube"
_PARTS_OF_A_FOOD = frozenset(f"{_PART_WORDS} {_PACK_WORDS}".split())
# "Erbsen, TK-Ware", "spinat, tiefgekühlter": the state, whatever its ending. Not "TK-Erbsen".
_FROZEN_RE = re.compile(
    r"(?:tk|tiefkühl)(?:-?(?:ware|kost|produkte?))?|(?:tief)?gefroren\w*|tiefgekühlt\w*"
)
# Words that are a part or kind only behind some foods, and a food of their own behind any other:
# "Kalbsschnitzel, Nuss" is the cut, "Schokolade, Nuss" is not; "Hackfleisch, Rind" is one food,
# "Zwiebeln, Rind" is two.
_MEAT_CUT = (
    r"fleisch|schnitzel|braten|\bhack|\bfilet|steak|geschnetzelte|plätzli|kotelett|wurst|würst"
    r"|ragout|gulasch|voressen"
)
_KINDS_BEHIND_TEXT: tuple[tuple[re.Pattern[str], frozenset[str]], ...] = (
    (
        re.compile(rf"kalb|rind(?!e)|schwein|lamm|hirsch|reh|{_MEAT_CUT}"),
        frozenset({"nuss"}),
    ),
    (
        re.compile(rf"{_MEAT_CUT}|gehacktes|entrec[oô]te|medaillon|roulade|roastbeef|ossobuco"),
        frozenset({"kalb", "lamm", "rind", "schwein"}),
    ),
)
_KINDS_BEHIND_NAME: tuple[tuple[re.Pattern[str], frozenset[str]], ...] = (
    (
        re.compile(r"\b(?:freiland|bio|hühner|land|wachtel)?-?ei(?:er|ern)?\b"),
        frozenset({"eigelb", "eiweiss", "eiweiß"}),
    ),
    (re.compile(r"schoko|kuvertüre|couverture"), frozenset({"vollmilch", "zartbitter"})),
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
# These take the lactose out of the one food they are said of (qualifiers in traits.json), and
# the joined name is rated food by food, so they must stand in the name of that food.
_LACTOSE_FREE = r"(?P<free>la[kc]tosefrei|vegan|pflanzlich)(?:e[mnrs]?)?"
_LACTOSE_FREE_BRACKET_RE = re.compile(rf"\s*\(\s*{_LACTOSE_FREE}\s*\)", re.IGNORECASE)
# The same said between commas, also in front of a choice ("Milch, laktosefrei oder Haferdrink").
_LACTOSE_FREE_PART_RE = re.compile(
    rf"\s*[,;]\s*{_LACTOSE_FREE}(?=\s*(?:[,;]|$)|\s+(?:oder|bzw\.?)\s)", re.IGNORECASE
)
# In front of "und" the comma stays, a second food follows: "Milch, laktosefrei und Parmesan".
_LACTOSE_FREE_RE = re.compile(_LACTOSE_FREE, re.IGNORECASE)
_CHOICE_RE = re.compile(r"\b(?:oder|bzw|od)\b|/", re.IGNORECASE)
# How such a note is carried behind its food until the foods are told apart: no comma, which would
# make a list of a line that has none, and no round bracket, which the parser drops.
_MARK = r" [\g<free>]"
_MARK_RE = re.compile(r"\s*\[(la[kc]tosefrei|vegan|pflanzlich)\]", re.IGNORECASE)
_LACTOSE_FREE_FOOD_RE = re.compile(rf"{_LACTOSE_FREE}\s+(?P<food>.+)")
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
    kinds = frozenset().union(
        *(
            kinds
            for food, kinds in _KINDS_BEHIND_TEXT + _KINDS_BEHIND_NAME
            if food.search(line.lower())
        )
    )
    words = [w.strip(".:") for w in part.lower().split()]
    return bool(words) and all(
        w in _PARTS_OF_A_FOOD or w in kinds or _only_describes(w) for w in words
    )


def lactose_free_food(text: str) -> str:
    """ "Milch (laktosefrei)" as "laktosefrei Milch", where a joined line looks its foods up.

    A choice stays: in "Rahm oder Milch (laktosefrei)" only one of the two may be lactose-free.
    """
    said = _LACTOSE_FREE_BRACKET_RE.search(text)
    if not said or _CHOICE_RE.search(text):
        return text
    return f"{said['free'].lower()} {_LACTOSE_FREE_BRACKET_RE.sub('', text).strip()}"


def is_lactose_free_note(part: str) -> bool:
    return _LACTOSE_FREE_RE.fullmatch(part.strip()) is not None


def mark_lactose_free(text: str) -> str:
    """ "Rahm (laktosefrei), Zucker" with the note marked, before brackets are dropped."""
    return _LACTOSE_FREE_BRACKET_RE.sub(_MARK, text)


def listed_foods(text: str, name_of: Callable[[str], str]) -> str | None:
    """The joined name of the foods *text* lists with commas, or None when it names one food.

    ``name_of`` gives the canonical name of one piece. A note stays with the food in front of it
    ("Rindfleisch, gehackt, Zwiebeln"). None unless a food behind the comma is known by its
    department; then an unknown noun counts too, so the rating shows a gap instead of losing it.
    """
    if "," not in text and ";" not in text:
        return None
    has_capitals = text != text.lower()
    text = _LACTOSE_FREE_PART_RE.sub(_MARK, text)
    parts = [p for p in _COMMA_RE.split(text) if p]
    # "Zitronen-, Orangen- und Limettensaft" shares its last part.
    if len(parts) < _MIN_FOODS or any(p.endswith("-") for p in parts):
        return None

    found = _Foods(name_of, has_capitals=has_capitals)
    for part in parts:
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
        self._last_choice = ""  # as written, while notes on it may follow
        self._is_one_choice = False  # "Butter oder Margarine", with no other food

    def read(self, marked_part: str) -> None:
        """Take the foods and notes of one comma part."""
        before = len(self._foods)
        part = _without_opening(
            _OR_MARK_RE.sub("", marked_part), self._name_of, is_first=not before
        )
        if before and (otherwise := _OTHERWISE_RE.match(part)):
            part = self._read_otherwise(part[otherwise.end() :])
        if not before:
            self._is_one_choice = not _AND_JOINER_RE.search(part)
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
        self._add_others(len(self._foods) - 1, named)
        self._last_choice = "" if rest or len(named) != 1 else choice
        self._has_choice |= bool(named)
        self._has_known_choice |= any(department_of(name) != OTHER for name, _ in named)
        return "".join(rest)

    def _say_of_choice(self, note: str) -> None:
        """Name "Reis, oder Lachs, geräuchert" by the smoked fish."""
        if self._last_choice:
            self._last_choice += f", {note}"
            others = self._others[len(self._foods) - 1]
            others[-1] = (self._name_of(self._last_choice), others[-1][1])

    def _add_others(self, food: int, names: list[tuple[str, str | None]]) -> None:
        self._others.setdefault(max(food, 0), []).extend(names)

    def _read_piece(self, marked: str, *, before_comma: bool) -> None:
        said = _LACTOSE_FREE_RE.fullmatch(marked.strip())
        marks = [said["free"]] if said else _MARK_RE.findall(marked)
        unmarked = "" if said else _MARK_RE.sub("", marked)
        piece = _SHARE_RE.sub(" ", unmarked).strip()
        name = self._name_of(piece)
        foods = self._foods
        # "Erbsen frisch oder TK, Butter": behind the first food a bare state is a note.
        is_note = bool(foods) and (
            _opens_a_note(piece)
            or _only_describes(piece)
            # "Butter + 1 TL für die Form, Mehl": more of the food in front.
            or _ONLY_PURPOSE_RE.fullmatch(name) is not None
        )
        if before_comma and not is_note:
            # A note needs a food and a comma in front of it, so whatever stands first is a food.
            if not name or _only_describes(piece) or _ONLY_PURPOSE_RE.fullmatch(piece):
                return
            foods.append(piece)
        elif _is_lactose_free_kind(name, self._name_of(foods[-1]), self._name_of):
            foods[-1] = piece
        elif not _SHARE_OF_FRONT_RE.match(unmarked) and _names_a_food(
            piece, name, foods[-1], self._name_of, has_capitals=self._has_capitals
        ):
            foods.append(piece)
            self._last_choice = ""
        else:
            foods[-1] += f", {piece}"
            self._say_of_choice(piece)
        if marks:
            _note_lactose_free(self._lactose_free, len(foods) - 1, marks)

    def joined(self) -> str | None:
        """The name of the list, the choice of a line that has only one, or None."""
        if self._has_choice and self._parts_with_food < _MIN_FOODS:
            others = [name for names in self._others.values() for name, _ in names]
            joiner = " oder " if self._is_one_choice else _AND
            foods = joiner.join(dict.fromkeys(map(self._name_of, self._foods)))
            return " oder ".join(dict.fromkeys([foods, *others]))
        if self._parts_with_food < _MIN_FOODS:
            return None  # "Butter oder Margarine, weich" keeps its choice
        # A food behind ", oder" counts, one in a bracket ("Rahm (oder Milch), kühl") does not.
        second_is_known = self._has_known_choice or any(
            department_of(_without_states(name)) != OTHER
            for food in self._foods[1:]
            for name in named_foods(self._name_of(food))
        )
        if not second_is_known:
            return None
        # A choice inside the list ("Öl/Butter, Mehl") is joined with "und" for the same reason.
        names: list[str] = []
        for i, food in enumerate(self._foods):
            names += _with_note(alternatives(self._name_of(food)), self._lactose_free.get(i))
            for name, lactose_free in self._others.get(i, []):
                names += _with_note([name], lactose_free)
        return _AND.join(dict.fromkeys(names))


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


def _alternative_foods(text: str, name_of: Callable[[str], str]) -> list[tuple[str, str | None]]:
    """The foods *text* offers instead of another ("Margarine oder Rahm"), each with its note."""
    foods: list[tuple[str, str | None]] = []
    for marked in re.split(r"\s+oder\s+", text):
        unmarked = _ALTERNATIVE_OPENING_RE.sub("", _MARK_RE.sub("", marked))
        part = _without_opening(unmarked, name_of, is_first=True)
        name = alternative_name(part, name_of)
        # "Zucchini (oder tomaten)": this word was meant as a food even without its capital.
        has_capitals = _NOUN_RE.search(part) is not None
        if name and _names_a_food(part, name, "", name_of, has_capitals=has_capitals):
            note = next(iter(_MARK_RE.findall(marked)), None)
            foods += [(food, note) for food in named_foods(name)]
    return foods


def _is_state(word: str) -> bool:
    return word in STATE_WORDS or _FROZEN_RE.fullmatch(word) is not None


def _without_states(name: str) -> str:
    return " ".join(w for w in name.split() if not _is_state(w))


def _note_lactose_free(notes: dict[int, str], food: int, said: list[str]) -> None:
    """Keep what is said of *food*: "vegan" and "pflanzlich" name another food, so they win."""
    words = [w.lower() for w in ([notes[food]] if food in notes else []) + said]
    notes[food] = next((w for w in words if not w.endswith("tosefrei")), words[0])


def _with_note(names: list[str], lactose_free: str | None) -> list[str]:
    """The names with what the line says of their food; for a choice it is open which is meant."""
    if lactose_free is None or len(names) != 1:
        return names
    return [f"{lactose_free} {names[0]}"]


def _is_lactose_free_kind(name: str, front: str, name_of: Callable[[str], str]) -> bool:
    """ "Milch, laktosefreie Milch": the second piece only says which milk it is."""
    kind = _LACTOSE_FREE_FOOD_RE.fullmatch(name)
    return kind is not None and name_of(kind["food"]) == front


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
    parts = _PARTS_OF_A_FOOD | _kinds_behind(front, name_of)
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
    return not has_capitals or department_of(rest) != OTHER


def _kinds_behind(front: str, name_of: Callable[[str], str]) -> frozenset[str]:
    """The words that are a part or kind behind *front*, a food with its notes."""
    if not front:
        return frozenset()
    # The meat may stand in a note ("Plätzli, vom Kalb, Nuss"), the egg only in the name itself
    # ("Mehl, ein Ei gross").
    text, name = front.lower(), name_of(front)
    return frozenset().union(
        *(kinds for food, kinds in _KINDS_BEHIND_TEXT if food.search(text)),
        *(kinds for food, kinds in _KINDS_BEHIND_NAME if food.search(name)),
    )
