"""step_foods.py -- Which foods a sentence names: "Einen Topf mit Crème fraîche" -> "Crème fraîche".

``known_foods`` answers for a word that stands in an ingredient list. A sentence holds other words
too, and some of them look like a food there: "Einen" is a form of "Ei", "Deckel" holds an "Ecke",
"Muffinform" is what muffins are baked in. ``draft_trust`` asks a person about every food only a
step names, so a wrong one would ask about nothing.
"""

from __future__ import annotations

import re
from collections.abc import Iterator, Sequence

from daolicious_ingest.departments import OTHER, PLURAL_ENDINGS, department_of, normalize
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
        (r"^(?:bruehe|bouillon|fond)$", r"bruehe|bouillon|fond$"),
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
_FLOUR_RE = re.compile(r"mehl|griess")
#: "Mehl" in a step ("die Arbeitsfläche mit Mehl bestäuben") is mostly wheat: only plain flour and
#: flours of wheat and its kin in the list explain it.
_WHEAT_FLOUR_RE = re.compile(
    r"^(?:weizen|ur|dinkel|roggen|gersten|emmer|einkorn|kamut|vollkorn|halb|weiss|ruch|hart|weich"
    r"|zopf|brot|back|kuchen|pizza|spaetzle|spaetzli|bauern|universal|instant)*mehle?s?$"
)
#: Named after a food they are not: nutmeg and coconut are no nuts, a pomegranate is no apple.
_BORROWED_RE = re.compile(
    r"^(?:(?:muskat|kokos|tiger|betel)n(?:uss|uessen?)|(?:granat|erd)(?:apfel|aepfeln?))$"
)
#: "Walnusskerne" and "Walnusshälften" are the "Walnüsse".
_PIECES_RE = re.compile(r"(?:kerne?n?|haelften?)$")
#: What is pressed or mixed from a food does not say that the food itself is in the recipe.
_MADE_OF_IT_RE = re.compile(r"^(?:kern)?(?:oel|essig|gewuerz|aroma|saft|mus|extrakt)(?:e?[ns])?$")
#: "Äpfel" of the list is the "Apfel" of "Apfelspalten", "Kräuter" is no "Kraut" and "Brötchen" are
#: no "Brot".
_UMLAUT_RE = re.compile(r"(?<=[aou])e")
_NO_PLURAL_RE = re.compile(r"^kraeuter|chen$")
#: Shorter words also end others by chance: "Ei" in "Brei".
_HEAD_MIN = 4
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
#: What the store shelves know beside the knowledge data (honey, vinegar, yeast, doughs) counts, but
#: not these: salt and oil, and words for whatever the recipe has ("den Salat", "die Kerne").
_SHELF_ONLY_RE = re.compile(
    r"(?:salz|oel|gewuerz|kraeuter|kern|samen|saft|salat|gemuese|streusel|teigware|kaffee)"
    r"(?:e[ns]?|[ns])?$"
)
#: "Roter Bete" is the "Rote Bete" the data names.
_ADJECTIVE_ENDING_RE = re.compile(r"(?<=e)[mnrs]$")


def names_food(word: str) -> bool:
    """Whether one word of a sentence is a food."""
    plain = normalize(word)
    if not plain or _NO_FOOD_RE.search(plain):
        return False
    if is_known_food(plain, besides=_SHAPES) or _DOUGH_RE.match(plain):
        return True
    return not _SHELF_ONLY_RE.search(plain) and department_of(plain) != OTHER


def foods_in(sentence: str) -> Iterator[tuple[int, int]]:
    """Where *sentence* names a food, one of two words ("Pak Choi") as one."""
    # "würzen", "braten": foods are nouns, unless somebody writes everything small.
    small = sentence[1:] == sentence[1:].lower()
    words = list(_WORD_RE.finditer(sentence))
    taken = -1
    for i, word in enumerate(words):
        if i <= taken:
            continue
        after = words[i + 1] if i + 1 < len(words) else None
        if after and sentence[word.end() : after.start()] in {" ", "-"}:
            noun = small or not (word[0].islower() and after[0].islower())
            if noun and _is_pair(word[0], after[0]):
                taken = i + 1
                yield word.start(), after.end()
                continue
        if (small or not word[0].islower()) and names_food(word[0]):
            yield word.span()


def _is_pair(first: str, second: str) -> bool:
    """Whether only both words together are a food: "Crème fraîche", not "Butter schmelzen"."""
    alone = (normalize(first), normalize(second))
    if not all(alone) or any(is_known_food(word) for word in alone):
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
        return is_unlisted_food(words[0], listed, dish)
    return not all(_is_listed(word, listed) for word in words)


def is_unlisted_food(word: str, listed: set[str], dish: Sequence[str] = ()) -> bool:
    """Whether one word is a food that none of the *listed* words stands for."""
    plain = normalize(word)
    if not names_food(plain):
        return False
    if any(called.search(plain) and any(map(kind.search, listed)) for called, kind in _CALLED):
        return False
    if plain in _OF_AN_EGG and listed & {"ei", "eier"}:
        return False
    if plain in _BAKED and any(title.endswith(plain) for title in dish):
        return False
    if dough := _DOUGH_RE.match(plain):
        return not _has_dough(dough[1], {*listed, *dish})
    return not _is_listed(plain, listed)


def _has_dough(dough: str, listed: set[str]) -> bool:
    """Whether *dough* stands in the list, or the flour it is made of."""
    if any(dough in other for other in listed):
        return True
    return dough not in _BOUGHT_DOUGHS and any(_FLOUR_RE.search(other) for other in listed)


def _is_listed(word: str, listed: set[str]) -> bool:
    return any(_stands_for(word, other, listed) for other in listed)


def _stands_for(word: str, other: str, listed: set[str]) -> bool:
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
    if not themselves and any(
        len(form) >= _HEAD_MIN
        and other.startswith(form)
        and not _MADE_OF_IT_RE.search(other[len(form) :])
        and not names_food(other[len(form) :])
        for form in forms
    ):
        return True
    # "Buttermilch" is no butter: what follows is a food of its own. "Safranreis" is made of both.
    rests = {
        word[len(name) :]
        for name in others | singular
        if len(name) >= _HEAD_MIN and word.startswith(name)
    }
    return any(
        not names_food(rest) or (rest not in _LISTED_THEMSELVES and rest in listed)
        for rest in rests
    )


def _forms(word: str) -> set[str]:
    """The word, what it may be in the singular, and the animal a cut is from."""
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
