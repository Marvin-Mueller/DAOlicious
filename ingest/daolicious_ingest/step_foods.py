"""step_foods.py -- Which foods a sentence names: "Einen Topf mit Crème fraîche" -> "Crème fraîche".

``known_foods`` answers for a word that stands in an ingredient list. A sentence holds other words
too, and some of them look like a food there: "Einen" is a form of "Ei", "Deckel" holds an "Ecke",
"Muffinform" is what muffins are baked in. ``draft_trust`` asks a person about every food only a
step names, so a wrong one would ask about nothing.
"""

from __future__ import annotations

import re
from collections.abc import Iterator, Sequence
from functools import cache, lru_cache
from itertools import pairwise

from daolicious_ingest.carried_traits import carried_by, names_with_traits
from daolicious_ingest.departments import (
    A_OR_ONE,
    OTHER,
    PLURAL_ENDINGS,
    department_of,
    normalize,
)
from daolicious_ingest.known_foods import is_known_food

_WORD_RE = re.compile(r"\d+(?:[.,/]\d+)?|[^\W\d_]+")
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
#: A step often says it in general or by its other name: "die Nudeln" for spaghetti, "den Käse" for
#: Parmesan, "die Brühe" for bouillon. The word, and what the list has for it.
_CALLED = [
    (re.compile(called), re.compile(listed))
    for called, listed in (
        (
            r"^(?:nudeln?|pasta)$",
            r"spaghetti|penne|fusilli|tagliatelle|linguine|rigatoni|farfalle|makkaroni|hoernli"
            r"|lasagne(?:blaetter|platten)|conchiglie|orecchiette|bucatini",
        ),
        (
            r"^fisch(?:e[ns]?|s)?$",
            r"lachs|forelle|kabeljau|dorsch|thunfisch|zander|egli|felchen|saibling|hecht|karpfen"
            r"|makrele|hering|sardine|scholle|heilbutt|pangasius|barsch|dorade|tilapia",
        ),
        (
            r"^kaeses?$",
            r"parmesan|gouda|emmentaler|gruyere|feta|mozzarella|ricotta|cheddar|camembert|halloumi"
            r"|sbrinz|pecorino|raclette|edamer|appenzeller|manchego",
        ),
        (r"^(?:bruehe|bouillon|fond)$", r"brueh(?:e|pulver|wuerfel)|bouillon|fond$"),
        (r"^(?:huhn|huhns|huehnchen|haehnchen|poulet)$", r"huhn|huehn|haehnchen|poulet"),
        (r"^(?:spiegel|ruehr)eier[n]?$", r"^eie?r?$"),
        (r"^muskatnuss$", r"^muskat$"),
        (
            r"^n(?:uss|uessen?)$",
            r"^(?:wal|hasel|erd|cashew|pekan|para|macadamia)n(?:uss|uesse)(?:n|kerne?n?|haelften)?$"
            r"|^(?:mandel|pistazie|cashew)n?$|^nuss(?:kerne?n?|mischung)$",
        ),
        (r"^paprikaschoten?$", r"^paprikas?$"),
        (r"^lasagne(?:blaettern?|platten)$", r"^lasagne(?:blaetter|platten)$"),
    )
]
_OF_AN_EGG = frozenset({"eiweiss", "eigelb", "eigelbe", "eidotter", "eischnee", "eiklar"})
#: Named after what comes out of the oven or the pan: "Die Muffins auskühlen lassen" in a recipe for
#: "Apfelmuffins" names the dish.
_BAKED = frozenset({
    "muffin", "muffins", "plaetzchen", "guetzli", "keks", "kekse", "waffeln", "pfannkuchen",
    "crepes", "brot", "brote", "brotes", "broetchen", "fladenbrot", "quiche", "lasagne", "pizza",
    "knoedel", "roesti",
    "gnocchi", "kompott", "konfituere", "marmelade", "pesto", "curry",
    "pudding", "schnitzel", "frikadellen", "burger", "brownies", "cookies", "scones", "zopf",
})  # fmt: skip
#: A dough of its own name is made of the flour in the list. These mostly come from the shop.
_DOUGH_RE = re.compile(r"^(\w+teig)(?:e[ns]?|s|platten|blaetter[n]?|rollen?)?$")
_BOUGHT_DOUGHS = ("blaetterteig", "filoteig", "yufkateig")
#: "Mehligkochend" and "Mehlwürmer" are no flour.
_FLOUR_RE = re.compile(r"(?:mehle?s?|griess(?:es)?)$")
#: "Mehl" in a step ("die Arbeitsfläche mit Mehl bestäuben") is mostly wheat: only plain flour and
#: flours of wheat and its kinds in the list explain it. Rye and barley hold gluten, but no wheat.
_WHEAT_FLOUR_RE = re.compile(
    r"^(?:weizen|ur|dinkel|emmer|einkorn|kamut|vollkorn|halb|weiss|ruch|hart|weich"
    r"|zopf|brot|back|kuchen|pizza|spaetzle|spaetzli|bauern|universal|instant)*mehle?s?$"
)
#: Named after a food they are not: nutmeg and coconut are no nuts, a pomegranate is no apple.
_BORROWED_RE = re.compile(
    r"^(?:(?:muskat|kokos|tiger|betel|pfeffer)n(?:uss|uess(?:en?)?)|(?:granat|erd)(?:apfel|aepfeln?))$"
)
#: "Walnusskerne" and "Walnusshälften" are the "Walnüsse".
_PIECES_RE = re.compile(r"(?:kerne?n?|haelften?)$")
#: What is pressed or mixed from a food does not say that the food itself is in the recipe.
_MADE_OF_IT_RE = re.compile(
    r"(?:kern)?(?:oel|essig|gewuerz|aroma|saft|mus|extrakt|pueree|paste|pulver|mark|creme"
    r"|sauce|sosse|sirup|likoer|drink|essenz)(?:e?[ns])?$"
)
#: Letters that may stand between the two: "Olivenöl", "Sojabohnenöl" with "Sojaboh" as the shortest
#: form of the bean.
_LINK_MAX = 3
#: Spices and broth, mostly sold ground: "Zimt" in a step is the "Zimtpulver" of the list.
_GROUND_RE = re.compile(
    r"^(?:zimt|kakao|curry|kurkuma|chili|kreuzkuemmel|kuemmel|kardamom|koriander|nelken|pfeffer"
    r"|paprika|ingwer|knoblauch|zwiebel|vanille|matcha|laktose|anis|fenchel|muskat|senf"
    r"|\w*brueh)pulvers?$|^vanillemarks?$"
)
#: Made in the recipe from what stands in the list, not bought: "Kartoffelpüree", "Orangensaft".
_MASHED_RE = re.compile(r"^(?:e?[ns])?(?:pueree|mus|saft)s?$")
#: What a step says in general, and a food of the list it means although that one holds less:
#: noodles of another flour, and peanuts for "die Nüsse".
_SAID_IN_GENERAL = [
    (re.compile(called), re.compile(listed))
    for called, listed in (
        (r"^(?:nudeln?|pasta)$", r"nudeln?$"),
        (r"^n(?:uss|uessen?)$", r"^erdn(?:uss|uesse)(?:n|kerne?n?|haelften)?$"),
    )
]
#: "Äpfel" of the list is the "Apfel" of "Apfelspalten", "Kräuter" is no "Kraut" and "Brötchen" are
#: no "Brot".
_UMLAUT_RE = re.compile(r"(?<=[aou])e")
_NO_PLURAL_RE = re.compile(r"^kraeuter|chen$")
#: Shorter words also end others by chance: "Ei" in "Brei".
_HEAD_MIN = 4
_PART_MIN = 3
#: Baked goods of this shape carry it in their name ("Laugenecke"); in a sentence it is the shape
#: of something else, or part of another word: "Deckel", "Stück", "Zimtstange".
_SHAPES = frozenset({"ecke", "eckchen", "stange", "staengel"})
#: Articles, verbs and other words that only look like a food: "Ei", "Reis", "Soba", "Würze".
_NO_FOOD_RE = re.compile(
    r"^(?:k?eine?[mnrs]?|eins|sobald|wuerzen|\w*mehlieren|einmehlen|(?:ein)?buttern|(?:ein)?fetten"
    r"|(?:ueber|ein)?zuckern|pfeffern|salzen|(?:ein)?oelen|panieren|(?:an|mit|fertig|scharf|kurz)?braten"
    r"|halbieren|vierteln|\w*hacker[ns]?|(?:holz|grill)kohlen?|braeter[ns]?|stocken"
    r"|(?:\w*[kp]|durch|ab|an)?reisen?|\w*[kp]reis(?:es)?"
    # By chance: "herum" (Rum), "Moment" (Ente), "gleichmässig" (Essig), "Flamme" (Lamm).
    r"|\w*herum|[dw]arum|worum|drum|wiederum|andersrum|\w*zentrum|\w*(?:m|pon)enten?|\w*[au]essig\w*"
    r"|flammen?|klammern?|\w*schaff\w*|\w*probier\w*|\w*eisen|\w*haken|\w*kleber|schlauch|rahmens?"
    r"|\w*schicken|hacken|\w*glueck\w*|feiern?|starten?|rande|rinde"
    # "Darüber" and "gegenüber" end like a "Rübe".
    r"|(?:dar|hier|wor|gegen|vor)ueber"
    # Told by what the list has: nothing here names a food of its own.
    r"|gemuese|fleisch|obst|dosen?|kuchen|torten?|dressing|\w*(?<!spargel)wasser[ns]?|stock)$"
    # Equipment, named after what it is for. "Reispapier" and "Esspapier" are eaten.
    r"|(?<!^reis)(?<!^ess)papiere?s?$"
    r"|(?:form|holz|topf|reibe|wolf|presse|stampfer|klopfer|thermometer|kocher|loeffel|messer|kasten"
    r"|heber|behaelter|muehle|tasse|teller|schuessel|hobel|schaeler|schneider|stein|maschine|automat"
    r"|streuer|schaber|pinsel|buerste|korb|brett|gabel|zange|sieb|kelle|tuch|rost|blech|gitter|folie"
    r"|waage|schere|pfanne|toepfe|toepfen|koerbe|bretter|tuecher|staebchen|ausstecher|zeit)"
    r"(?:e[ns]?|[ns])?$"
)
#: Names in the knowledge data that a step uses for the dish itself, a shape, a tool or whatever the
#: recipe has: not asked about alone ("Den Boden in die Form legen"). Meat has a rule of its own.
_SAID_OF_THE_DISH = _SHAPES | {
    "kuchen", "torte", "torten", "teig", "boden", "fett", "dressing",
    "gemuese", "gemuese allgemein", "gemischtes gemuese", "buntes gemuese", "frisches gemuese",
    "fleisch", "braten", "knochen",
}  # fmt: skip
#: Grain that is only crushed: "Weizenschrot" ends like a colour.
_CRUSHED = "schrot"
#: Meat without its kind. Any meat of the list is meant by it; next to none it is asked about.
_ANY_MEAT_RE = re.compile(r"^(?:fleisch(?:e?s)?|knochens?)$")
_ROAST = "Braten"
#: "Zum Braten", "nach dem Braten", "beim scharfen Braten": what is done, not the roast.
_FRYING_RE = re.compile(
    r"\b(?:zum|beim|vom|das|f(?:ü|ue)rs|durchs?|unter|ohne"
    r"|(?:nach|vor|w(?:ä|ae)hrend|statt) de[ms])"
    r"(?:\s+[a-zäöüß]+)?\s+$",
    re.IGNORECASE,
)
#: What the store shelves know beside the knowledge data (honey, vinegar, yeast, doughs) counts, but
#: not these: salt and oil, and words for whatever the recipe has ("den Salat", "die Kerne").
_SHELF_ONLY_RE = re.compile(
    r"(?:salz|oel|gewuerz|kraeuter|kern|samen|saft|salat|gemuese|streusel|teigware|kaffee)"
    r"(?:e[ns]?|[ns])?$"
)
#: "Roter Bete" is the "Rote Bete" the data names.
_ADJECTIVE_ENDING_RE = re.compile(r"(?<=e)[mnrs]$")


@lru_cache(maxsize=4096)
def names_food(word: str) -> bool:
    """Whether one word of a sentence is a food."""
    plain = normalize(word)
    return bool(plain) and (_looks_like_food(plain) or _is_named_food(plain))


def _looks_like_food(plain: str) -> bool:
    if _NO_FOOD_RE.search(plain):
        return False
    if is_known_food(plain, besides=_SHAPES) or _DOUGH_RE.match(plain):
        return True
    return not _SHELF_ONLY_RE.search(plain) and department_of(plain) != OTHER


def _is_named_food(plain: str) -> bool:
    """Whether the knowledge data names a food with an allergen that only looks like something else:
    "Topfen" is no pot, "Seewolf" no mincer and "Suppengrün" no colour."""
    forms = {plain, plain.removesuffix("s")}
    if plain.endswith(_CRUSHED):
        return bool(carried_by(plain).contains)
    return bool(forms & _named_foods()) or any(
        # "Stopfen" is no curd: what stands in front has to be a word.
        form.endswith(name) and len(form) - len(name) >= _PART_MIN
        for form in forms
        for name in _misread_heads()
    )


@cache
def _named_foods() -> frozenset[str]:
    return frozenset(names_with_traits()) - _SAID_OF_THE_DISH


@cache
def _misread_heads() -> tuple[str, ...]:
    """The names other foods may end in ("Räucherfischstäbchen") and ``_looks_like_food`` drops."""
    return tuple(
        name
        for name, place in names_with_traits().items()
        if place in {"part", "suffix"}
        and name in _named_foods()
        and " " not in name
        and not _looks_like_food(name)
    )


@cache
def _long_names() -> dict[int, tuple[str, ...]]:
    """Names of several words, by their number: "Loup de mer"."""
    by_length: dict[int, tuple[str, ...]] = {}
    for name in _named_foods():
        if count := name.count(" "):
            by_length[count + 1] = (*by_length.get(count + 1, ()), name)
    return dict(sorted(by_length.items(), reverse=True))


def foods_in(sentence: str) -> Iterator[tuple[int, int]]:
    """Where *sentence* names a food, one of two words ("Pak Choi") as one."""
    # "würzen", "braten": foods are nouns, unless somebody writes everything small.
    small = sentence[1:] == sentence[1:].lower()
    words = list(_WORD_RE.finditer(sentence))
    taken = -1
    for i, word in enumerate(words):
        if i <= taken:
            continue
        if length := _long_name_at(sentence, words[i:], small=small):
            taken = i + length - 1
            yield word.start(), words[taken].end()
            continue
        after = words[i + 1] if i + 1 < len(words) else None
        if after and sentence[word.end() : after.start()] in {" ", "-"}:
            noun = small or not (word[0].islower() and after[0].islower())
            if noun and _is_pair(word[0], after[0]):
                taken = i + 1
                yield word.start(), after.end()
                continue
        if (small or not word[0].islower()) and (
            names_food(word[0])
            or _ANY_MEAT_RE.search(normalize(word[0]))
            or (word[0] == _ROAST and not _FRYING_RE.search(sentence[: word.start()]))
        ):
            yield word.span()


def _long_name_at(sentence: str, words: list[re.Match[str]], *, small: bool) -> int:
    """How many of *words* are the food they start with, 0 if it has no name of several words.

    Where one word alone is a food ("geräucherter Lachs"), that one is looked for in the list.
    """
    for length, names in _long_names().items():
        part = words[:length]
        between = {sentence[a.end() : b.start()] for a, b in pairwise(part)}
        nouns = [word[0] for word in part if small or not word[0].islower()]
        if len(part) < length or not nouns or not between <= {" ", "-"}:
            continue
        text = " ".join(normalize(word[0]) for word in part)
        if text.startswith(names) and not any(names_food(noun) for noun in nouns):
            return length
    return 0


def _is_pair(first: str, second: str) -> bool:
    """Whether only both words together are a food: "Crème fraîche", not "Butter schmelzen"."""
    alone = (normalize(first), normalize(second))
    if not all(alone) or _NO_FOOD_RE.search(alone[0]) or any(is_known_food(word) for word in alone):
        return False
    stem = _ADJECTIVE_ENDING_RE.sub("", alone[0])
    return any(is_known_food(f"{start} {alone[1]}") for start in {alone[0], stem})


def unlisted_foods(sentence: str, listed: set[str], dish: Sequence[str] = ()) -> list[str]:
    """The foods of *sentence* that none of the *listed* words stands for.

    *dish* are the words of the title: what is baked may be named after it.
    """
    foods = (sentence[start:end] for start, end in foods_in(sentence))
    return [food for food in foods if is_unlisted(food, listed, dish)]


def is_unlisted(food: str, listed: set[str], dish: Sequence[str] = ()) -> bool:
    """Whether none of the *listed* words stands for *food*, of one word or two."""
    words = normalize(food).split()
    if len(words) == 1:
        return is_unlisted_food(food, listed, dish)
    return not _is_long_name_listed(words, listed, dish)


def _is_long_name_listed(words: list[str], listed: set[str], dish: Sequence[str]) -> bool:
    if all(_is_listed(word, listed) for word in words):
        return True
    if dough := _DOUGH_RE.match("".join(words)):
        return _has_dough(dough[1], {*listed, *dish})
    # "Die Linzer Torte backen": the dish of the title, made of what the list has.
    there = frozenset[str]().union(*(carried_by(other).any for other in listed))
    return set(words) <= set(dish) and carried_by(" ".join(words)).contains <= there


def is_unlisted_food(word: str, listed: set[str], dish: Sequence[str] = ()) -> bool:
    """Whether one word is a food that none of the *listed* words stands for."""
    plain = normalize(word)
    if _ANY_MEAT_RE.search(plain) or word == _ROAST:
        return not any("Meat" in carried_by(other).contains for other in listed)
    if not names_food(plain):
        return False
    if any(
        called.search(plain) and kind.search(other) and _carries_as_much(plain, other)
        for called, kind in _CALLED
        for other in listed
    ):
        return False
    if (plain in _OF_AN_EGG and listed & {"ei", "eier"}) or (
        plain in _BAKED and any(title.endswith(plain) for title in dish)
    ):
        return False
    if dough := _DOUGH_RE.match(plain):
        return not _has_dough(dough[1], {*listed, *dish})
    return not _is_listed(plain, listed, dish)


def _has_dough(dough: str, listed: set[str]) -> bool:
    """Whether *dough* stands in the list, or the flour it is made of."""
    if any(dough in other for other in listed):
        return True
    return dough not in _BOUGHT_DOUGHS and any(_FLOUR_RE.search(other) for other in listed)


def _is_listed(word: str, listed: set[str], dish: Sequence[str] = ()) -> bool:
    return any(
        _carries_as_much(word, other) for other in listed if _sounds_like(word, other)
    ) or _is_made_of(word, listed, dish)


def _carries_as_much(word: str, other: str) -> bool:
    """Whether *other* of the list warns of everything *word* of a step holds: "Heilbutt" says
    nothing of the milk in "Butter", however much the two look alike."""
    return (
        word == other
        or carried_by(word).contains <= carried_by(other).any
        or any(called.search(word) and kind.search(other) for called, kind in _SAID_IN_GENERAL)
    )


def _sounds_like(word: str, other: str) -> bool:
    """Whether *word* in a step means *other* of the list: "Zwiebelringe", "Nudeln", "Zimt" for
    "Bandnudeln" and "Zimtstange"."""
    forms, others = _forms(word), _forms(other)
    if "mehl" in forms:
        return bool(_WHEAT_FLOUR_RE.search(other))
    singular = _without_umlaut(others)
    if (forms | _without_umlaut(forms)) & (others | singular | {_PIECES_RE.sub("", other)}):
        return True
    themselves = bool(forms & _LISTED_THEMSELVES)
    if any(
        len(form) >= _HEAD_MIN
        and name.endswith(form)
        and not _BORROWED_RE.search(name)
        # "Magerquark" is quark, "Kokosmilch" is no milk.
        and not (themselves and names_food(name.removesuffix(form)))
        for form in forms
        for name in others
    ):
        return True
    return not themselves and any(
        len(form) >= _HEAD_MIN
        and other.startswith(form)
        and (_GROUND_RE.search(other) or not _is_made_from(other, form))
        and not names_food(other[len(form) :])
        for form in forms
    )


def _is_made_from(other: str, food: str) -> bool:
    """Whether *other* is an oil, a juice or the like of *food*, which it starts with."""
    made = _MADE_OF_IT_RE.search(other)
    return made is not None and made.start() - len(food) <= _LINK_MAX


def _is_made_of(word: str, listed: set[str], dish: Sequence[str]) -> bool:
    """Whether *word* starts with a food of the list and holds nothing besides: "Zwiebelringe".

    "Buttermilch" is no butter: what follows is a food of its own. "Safranreis" is made of both, and
    the "Apfelstrudel" of the title of everything in the list. "Vanilleeis" next to vanilla holds
    milk, so it is asked.
    """
    for other in listed:
        others = _forms(other)
        for name in others | _without_umlaut(others):
            if len(name) < _HEAD_MIN or not word.startswith(name):
                continue
            rest = word[len(name) :]
            parts = listed if word in dish else {other}
            if word not in dish and names_food(rest):
                if rest in _LISTED_THEMSELVES or rest not in listed:
                    continue
                parts = {other, rest}
            there = frozenset[str]().union(*(carried_by(part).any for part in parts))
            carried = carried_by(word)
            homemade = word in dish or _MASHED_RE.search(rest)
            if (carried.contains if homemade else carried.any) <= there:
                return True
    return False


def _forms(word: str) -> set[str]:
    """The word, what it may be in the singular, and the animal a cut is from."""
    if word == "eis" or word in A_OR_ONE:
        return {word}  # not several of an "Ei"
    return {word} | {
        word.removesuffix(ending)
        for ending in (*PLURAL_ENDINGS, *_CUTS)
        if ending and len(word.removesuffix(ending)) > 1
    }


def _without_umlaut(forms: set[str]) -> set[str]:
    """The singular of "Äpfel" and "Nüsse". Only for the same word or a cut of it: as the end of
    another word, "Nuss" would be found in "Muskatnuss"."""
    plurals = {form for form in forms if not _NO_PLURAL_RE.search(form)}
    singular = {_UMLAUT_RE.sub("", form) for form in plurals} - forms
    return {form for form in singular if names_food(form)}
