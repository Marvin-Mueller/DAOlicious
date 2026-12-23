"""label_traces.py -- What a product label says under "may contain", pure (ADR 0032 item 6).

Two sources name traces: the ``traces_tags`` of Open Food Facts and the statement itself
("Kann Spuren von Weizen und Buchweizen enthalten"), which many ingredient texts still carry.
The tags alone are not enough: Open Food Facts files wheat under gluten and has no tag of its
own for buckwheat, which is no EU label allergen. A note about the factory ("Hergestellt in
einem Betrieb, der auch Nüsse verarbeitet") says the same in other words and is read the same.

The statement is cut out of the ingredient list, because a trace is no ingredient: left in, it
would be rated as contained. Only what the label names counts; "Gluten" never becomes wheat.
Rye, barley and oats are gluten too, and their names go along (``GLUTEN_GRAINS``) when they are all
the gluten the statement can mean: then nobody has to wonder whether it is wheat. Rye is also a
trait of its own, so it stays in an open statement too, next to ``Open``.

Cutting too much hides a contained allergen, so every doubt leaves the text in the list: a
statement ends at its own verb, a list without one is cut whole only when it holds nothing but
allergen names, and a word we do not know stays a line. A factory note counts only with its verb.
"""

from __future__ import annotations

import re
from collections.abc import Iterable
from dataclasses import dataclass

# Open Food Facts trace tags -> our trait names (FoodTraits in the domain). Tags we do not
# rate are dropped; the label still says them. A name Open Food Facts does not know stays a
# tag in the language it was typed in ("de:buchweizen").
_TAG_TRAITS = {
    "en:gluten": "Gluten",
    "en:crustaceans": "Crustaceans",
    "en:eggs": "Egg",
    "en:fish": "Fish",
    "en:peanuts": "Peanut",
    "en:soybeans": "Soy",
    "en:milk": "Milk",
    "en:nuts": "TreeNuts",
    "en:celery": "Celery",
    "en:mustard": "Mustard",
    "en:sesame-seeds": "Sesame",
    "en:sulphur-dioxide-and-sulphites": "Sulphites",
    "en:lupin": "Lupin",
    "en:molluscs": "Molluscs",
    "en:wheat": "Wheat",
    "de:weizen": "Wheat",
    "en:rye": "Rye",
    "de:roggen": "Rye",
    "en:buckwheat": "Buckwheat",
    "de:buchweizen": "Buckwheat",
    "en:pine-nuts": "PineNuts",
    "de:pinienkerne": "PineNuts",
    "en:peas": "Pea",
    "de:erbsen": "Pea",
    "en:lentils": "Lentil",
    "de:linsen": "Lentil",
    "en:chickpeas": "Chickpea",
    "de:kichererbsen": "Chickpea",
    "en:beans": "Bean",
    "de:bohnen": "Bean",
    "en:fenugreek": "Fenugreek",
    "de:bockshornklee": "Fenugreek",
    "en:legumes": "Legumes",
    "de:hülsenfrüchte": "Legumes",
}
#: Trace tag -> trait name, for sources that name traits (label photo).
TRACE_TAGS = dict(_TAG_TRAITS)
#: The trait names a "may contain" list can name, as the app reads them (label photo answer).
TRACE_TRAIT_NAMES = sorted(set(_TAG_TRAITS.values()))

#: Grains with gluten other than wheat, stored next to "Gluten" (``GlutenGrains`` in the domain).
GLUTEN_GRAINS = frozenset({"Rye", "Barley", "Oats"})
# Stored next to rye, a trait of its own, when the statement can mean more grains than it names
# (``GlutenGrains.Open``). Without rye or wheat it says no more than "Gluten" and is left out.
_GRAIN_OPEN = "Open"

_NUT = r"n(?:ü|ue|u)(?:ss|ß)"
_WHEAT = r"weizen|dinkel|gr(?:ü|ue)nkern|emmer|einkorn|kamut|khorasan"
#: A cross of wheat and rye.
_TRITICALE = "triticale"
_EGG = (
    r"\b(?:(?:h(?:ü|ue)hner|voll|trocken|fl(?:ü|ue)ssig)-?)*"
    r"ei(?:er\w*|wei(?:ß|ss)\w*|gelb\w*|klar\w*|pulver|-?(?:bestandteil|produkt|erzeugnis)\w*)?\b"
)
# A pulse read in two parts is another food: "Kicher- erbsen" are peas, "Soja- bohnen" are beans.
# Labels break these words at the line end, and the photo path joins lines with a space. Twin of
# PulseNames.cs. "Kicher" alone is no food, so any gaps and dashes belong to the word; a dash with
# a space on both sides ("Soja - Bohnen") separates two foods.
_DASH = r"-\u00AD\u2010-\u2015\u2212"
_ANY_GAP = rf"[{_DASH}\s]*"
_WORD_GAP = rf"(?:\s+|[{_DASH}]+\s*)?"
_CHICKPEA = re.compile(
    rf"(?:k|ch)i{_ANY_GAP}cher{_ANY_GAP}(?:er)?b{_ANY_GAP}s{_ANY_GAP}(?:e|li)", re.IGNORECASE
)
_OTHER_BEAN = re.compile(
    rf"\b(soja|kaffee|espresso|kakao|vanille|tonka){_WORD_GAP}bohne", re.IGNORECASE
)
_BEAN_PRODUCT = re.compile(rf"bohne(n?){_WORD_GAP}(kraut|kaffee)", re.IGNORECASE)
# Not the beans that are no pulse here: "Sojabohnen", "Kaffeebohnen", savory.
_BEAN = (
    r"(?:\b|acker|azuki|adzuki|busch|dicke|feuer|kidney|lima|mungo?|sau|stangen|wachs)"
    r"bohne(?!n?(?:kraut|kaffee))"
)
# Words of the statement -> traits. A single nut stands for "nuts", as in the tags. A single
# pulse is stored as itself, never as "Legumes": that covers soy, peanut and lupin too, which the
# label does not name there.
_WORD_TRAITS = [
    (re.compile(pattern, re.IGNORECASE), traits)
    for pattern, traits in (
        (rf"(?<!buch)(?:{_WHEAT})", {"Wheat"}),
        (r"buchweizen", {"Buckwheat"}),
        (r"gluten(?!frei)", {"Gluten"}),
        (r"(?<!pi)roggen", {"Gluten", "Rye"}),  # not the filled dumplings "Piroggen"
        (_TRITICALE, {"Gluten", "Wheat", "Rye"}),
        (r"gerste", {"Gluten", "Barley"}),
        (r"hafer", {"Gluten", "Oats"}),
        (r"krebs|krusten|garnele|krabbe|hummer", {"Crustaceans"}),
        # "Schalentiere" means crustaceans and shellfish alike.
        (r"schalentier|schalen-", {"Crustaceans", "Molluscs"}),
        (_EGG, {"Egg"}),
        (r"(?<!tinten)fisch", {"Fish"}),
        (rf"erd(?:{_NUT}|-)", {"Peanut"}),
        (r"soja", {"Soy"}),
        (r"(?<!kokos)milch|la[kc]tose|molke", {"Milk"}),
        (
            rf"(?<!erd)(?<!kokos)(?<!muskat){_NUT}|schalenfr(?:ü|ue|u)cht|schalenobst"
            r"|(?<!erd)mandel|cashew|pistazie|pe[kc]an|ma[kc]adamia|\b(?:hasel|wal|para)-",
            {"TreeNuts"},
        ),
        (r"sellerie", {"Celery"}),
        (r"senf(?!r(?:ü|ue)cht)", {"Mustard"}),  # not the middle of "Hülsenfrüchte"
        (r"sesam", {"Sesame"}),
        (r"sulfit|schwefeldioxid", {"Sulphites"}),
        (r"lupine", {"Lupin"}),
        (r"weichtier|muschel|schnecke|tintenfisch|kalmar", {"Molluscs"}),
        (r"pinienkern", {"PineNuts"}),
        (r"h(?:ü|ue)lsenfr(?:ü|ue)cht", {"Legumes"}),
        (r"(?<!kicher)erbse", {"Pea"}),
        (r"(?:\b|beluga|berg|teller)linse", {"Lentil"}),
        (r"kichererbse", {"Chickpea"}),
        (_BEAN, {"Bean"}),
        (r"bockshornklee", {"Fenugreek"}),
    )
]
# The plain name of an allergen ("Milch", "Haselnüssen", "Sojaprodukte"), unlike an ingredient
# made from it ("Milchpulver"): only plain names tell a list of traces from the recipe going on.
# Single pulses are left out: they are common main ingredients, so without a verb they stay
# contained.
_PLAIN = re.compile(
    r"(?:(?:buch)?weizen|dinkel|gr(?:ü|ue)nkern|emmer|einkorn|kamut|roggen|gerste|hafer|gluten"
    r"|glutenhaltig|krebstier|krustentier|schalentier|weichtier|garnele|krabbe|hummer|muschel"
    rf"|(?:h(?:ü|ue)hner|voll)?ei|(?:tinten)?fisch|soja(?:bohne)?|milch|la[kc]tose|\w*{_NUT}"
    r"|mandel|(?:cashew|pinien)kern|cashew|pistazie|schalenfr(?:ü|ue|u)cht|schalenobst|sellerie"
    r"|senf(?:saat|k(?:ö|oe)rner)?|h(?:ü|ue)lsenfr(?:ü|ue)cht|sesam(?:samen|saat)?|sulfit|schwefeldioxid|lupine)"
    r"(?:-|e[nrms]?|ern|n|s)?(?:-?(?:produkt|erzeugnis|bestandteil)\w*)?",
    re.IGNORECASE,
)
# Words of a statement that name no food.
_FILLER = re.compile(
    r"vo[nm]|an|auch|ebenfalls|de[rnm]|die|das|deren|ander\w+|sonstig\w+|weiter\w+|allergen\w*|daraus"
    r"|hergestellt\w*|gewonnen\w*|produkt\w*|erzeugnis\w*|bestandteil\w*|getreide\w*|etc|usw"
    r"|wie|z|b|a|sind|ist",
    re.IGNORECASE,
)
# "Glutenhaltiges Getreide (Roggen, Gerste)": the bracket says which grains are meant.
_GRAIN = rf"(?:{_WHEAT}|{_TRITICALE}|roggen|gerste|hafer)n?"
_SPELLED_OUT = re.compile(
    r"\bgluten(?:haltig\w*)?(?:\s+getreide\w*)?\s*"
    rf"[(\[]\s*({_GRAIN}(?:\s*(?:,|/|&|\bund\b|\boder\b|\bsowie\b)\s*{_GRAIN})*)\s*[)\]]",
    re.IGNORECASE,
)
# Words that leave open which grain is meant ("Roggen und anderes Getreide", "Gluten, z. B. Hafer").
_OPEN_GRAIN = re.compile(
    r"gluten(?!frei)|getreide|\b(?:ander|sonstig|weiter)\w+|\b(?:etc|usw|wie|beispielsweise)\b"
    r"|\bz\.?\s?b\b|\bu\.\s?a\b",
    re.IGNORECASE,
)

_CAN = r"\b(?:kann|k(?:ö|oe)nn(?:en|ten?))\b"
_LEAD = (
    r"(?:\ballerg\w*\s*:\s*)?"
    r"(?:\b(?:(?:dieses|das|der)\s+)?(?:produkt|erzeugnis|artikel)\s+(?=kann|k(?:ö|oe)nn|enth))?"
)
_START = re.compile(
    _LEAD
    + "(?:"
    # "Kann (auch) Spuren von …"; a food between the two words is checked in split_traces
    + rf"(?P<can>{_CAN})(?P<between>(?:\s+[\w-]+\.?){{0,5}}?)\s+spuren\b"
    # "Enthält Spuren von …", "Spuren von …", "Enthält möglicherweise …"
    + r"|(?:\benth(?:ä|ae)lt\s+(?:(?:m(?:ö|oe)glicherweise|eventuell|evtl\.)\s+)?)?\bspuren\b"
    + r"|\benth(?:ä|ae)lt\s+(?:m(?:ö|oe)glicherweise|eventuell|evtl\.)"
    # "Kann … enthalten" without the word "Spuren"
    + rf"|(?P<plain>{_CAN})"
    + ")",
    re.IGNORECASE,
)
_DENIAL = re.compile(r"\b(?:kein\w*|ohne|frei\s+von|nicht)(?:\s+\w+)?\s+spuren$", re.IGNORECASE)
_VERB = re.compile(r"\b(?:enthalten|beinhalten|aufweisen|vorkommen)\b", re.IGNORECASE)
_CLOSING = re.compile(
    rf"(?:(?:{_CAN}|\bsind\b|\bist\b)\s+)?(?:\bnicht\s+(?:\w+\s+)?(?:ausgeschlossen|auszuschlie(?:ß|ss)en)"
    r"|\b(?:enthalten|beinhalten|aufweisen|vorkommen|vorhanden|m(?:ö|oe)glich))\b"
    r"(?:\s+(?:sein|werden|sind|ist)\b)?",
    re.IGNORECASE,
)
# Where one of these stands, the statement is over: another statement, a denial or a sentence
# about something else ("kann abführend wirken") begins.
_FOREIGN = re.compile(
    rf"{_CAN}|\b(?:spuren|enth(?:ä|ae)lt|kein\w*|ohne|nicht|frei|wirken|zutaten)\b", re.IGNORECASE
)
# "Hergestellt in einem Betrieb, der auch Nüsse verarbeitet": the place, then what it handles.
_PLACE = (
    r"(?:[\w-]*(?:betriebe?|werke?|fabrik|anlagen?|linien?|maschinen?|st(?:ä|ae)tten?|r(?:ö|oe)sterei"
    r"|b(?:ä|ae)ckerei|manufaktur|k(?:ü|ue)che|produktion|unternehmen|umgebung|r(?:ä|ae)umen))"
)
_MADE = (
    r"(?:hergestellt|produziert|gefertigt|verarbeitet|verpackt|abgepackt|abgef(?:ü|ue)llt"
    r"|ger(?:ö|oe)stet|gebacken)"
)
_AT_PLACE = rf"\b(?:in|im|auf)\s+(?:[\w-]+\s+){{0,3}}?{_PLACE}\b"
_FACTORY_START = re.compile(
    r"(?:\b(?:da|weil)\s+)?(?:\b(?:(?:dieses|das|der|es)\s+)?(?:(?:produkt|erzeugnis|artikel)\s+)?"
    r"(?:wird|wurde)\s+)?"
    + "(?:"
    # a relative clause: "in einem Betrieb hergestellt, in dem …"
    + rf"(?:\b{_MADE}\s+)?{_AT_PLACE}(?:\s+{_MADE}(?:\s+(?:wird|wurde))?)?\s*,?\s*"
    + r"\b(?:(?:in|auf)\s+)?(?:der|die|das|dem|denen|welche[mnrs]?|wo)\b"
    # or a sentence: "In unserem Betrieb werden …"
    + rf"|{_AT_PLACE}\s+(?:werden|wird|verarbeiten\s+wir)\b"
    + ")",
    re.IGNORECASE,
)
# "hergestellt" alone may already start the next statement, so only "verarbeitet" ends a note
# without its "werden".
_FACTORY_CLOSING = re.compile(
    rf"\b(?:verarbeite[nt]|(?:{_MADE}|verwendet|eingesetzt|gelagert)\s+(?:wird|werden))\b"
    rf"(?:\s+(?:wird|werden)\b)?(?:\s*,?\s*{_MADE}\b(?!\s+(?:in|im|auf|aus|mit)\b))?",
    re.IGNORECASE,
)
_FACTORY_FREE = re.compile(r"\b(?:ausschlie(?:ß|ss)lich|nur)\b|frei(?:e[mnrs]?)?\b", re.IGNORECASE)
_ABBREVIATION = re.compile(r"\b(?:z\.\s?b|u(?:\.\s?a)?|bzw|evtl|ggf|etc|usw)\.", re.IGNORECASE)
_BRACKET = re.compile(r"\([^()]*\)|\[[^\[\]]*\]")
_CHUNK = re.compile(r"(?:\([^()]*\)|\[[^\[\]]*\]|[^,;])+")
_PART_ENDS = re.compile(
    r"[,;/&+()\[\]]|\b(?:und|oder|sowie|bzw)\b\.?|\bu\.(?!\s?a\.)", re.IGNORECASE
)


@dataclass(frozen=True)
class _Body:
    """What a statement lists: ``text[start:end]``; the text goes on at ``after``."""

    start: int
    end: int
    after: int
    #: The word that ends the statement ("enthalten", "möglich"), empty without one.
    closing: str
    #: False when something else begins before the sentence is over.
    clean: bool


def split_traces(text: str) -> tuple[str, set[str]]:
    """The ingredient text without its "may contain" statements, and the traits they name."""
    text, factory = _split_factory_notes(text.replace("_", ""))
    named = set(factory)
    out: list[str] = []
    copied = position = 0
    while start := _START.search(text, position):
        position = start.end()
        between = start["between"] or ""
        if _DENIAL.search(text[: start.end()]) or _named(between):
            continue
        cut = _cut(text, start)
        if cut is None:
            continue
        traits, kept, after = cut
        named |= traits
        # What stood before and after the statement stays two separate lines.
        out += [text[copied : start.start()], ",", "".join(f" {k}," for k in kept)]
        copied = position = after
    if _GRAIN_OPEN in named:
        named -= GLUTEN_GRAINS - {"Rye"}
        if not named & {"Rye", "Wheat"}:
            named.discard(_GRAIN_OPEN)
    return "".join(out) + text[copied:], named


def _split_factory_notes(text: str) -> tuple[str, set[str]]:
    """The text without its notes about what else the factory handles, and the traits they name."""
    named: set[str] = set()
    out: list[str] = []
    copied = position = 0
    while start := _FACTORY_START.search(text, position):
        position = start.end()
        body = _body(text, start.end(), _FACTORY_CLOSING)
        listed = text[body.start : body.end]
        if not body.closing or _FACTORY_FREE.search(listed):
            continue
        parts = _parts(listed)
        traits = {trait for part in parts for trait in _named(part)}
        if not traits:
            continue
        named |= traits | _open_grain(listed)
        out += [
            text[copied : start.start()],
            ",",
            "".join(f" {p}," for p in parts if not _named(p)),
        ]
        copied = position = body.after
    return "".join(out) + text[copied:], named


def _cut(text: str, start: re.Match[str]) -> tuple[set[str], list[str], int] | None:
    """Traits of the statement, its unknown words and where the list goes on; None: leave it."""
    body = _body(text, start.end())
    own_verb = bool((start["can"] or start["plain"]) and _VERB.match(body.closing))
    if own_verb and not text[body.start : body.end].strip(" :"):
        # "Kann enthalten: Nüsse, Ei", "Kann Spuren enthalten von Weizen": the list comes after.
        body, own_verb = _body(text, body.after), False
    elif start["plain"] and not own_verb:
        return None

    chunks = [
        (m.end() + body.start, _parts(m.group()))
        for m in _CHUNK.finditer(text[body.start : body.end])
    ]
    parts = [part for _, chunk in chunks for part in chunk]
    if start["plain"] and own_verb and not all(_named(p) for p in parts):
        return None
    if own_verb or (body.clean and all(_is_plain(p) for p in parts)):
        after = body.after
    elif chunks:
        after, parts = chunks[0]  # where the list of traces ends is unclear
        if len(chunks) == 1:
            after = body.after
    traits = {trait for part in parts for trait in _named(part)}
    if not traits:
        return None
    traits |= _open_grain(text[body.start : body.end])
    return traits, [part for part in parts if not _named(part)], after


def _body(text: str, start: int, closing_words: re.Pattern[str] = _CLOSING) -> _Body:
    position = start
    while position < len(text):
        if closing := closing_words.match(text, position):
            return _Body(start, position, closing.end(), closing.group(), clean=True)
        if _FOREIGN.match(text, position):
            return _Body(start, position, position, "", clean=False)
        if text[position] in "([":
            bracket = _BRACKET.match(text, position)
            if bracket is None or _FOREIGN.search(bracket.group()):
                return _Body(start, position, position, "", clean=False)
            position = bracket.end()
        elif abbreviation := _ABBREVIATION.match(text, position):
            position = abbreviation.end()
        elif text[position] in ".)]":
            break
        else:
            position += 1
    return _Body(start, position, position, "", clean=True)


def _parts(chunk: str) -> list[str]:
    """The foods a chunk names, without the words that name none."""
    parts = (p.strip(" .:*") for p in _PART_ENDS.split(chunk))
    return [p for p in parts if _foods(p)]


def _foods(part: str) -> list[str]:
    return [w for w in re.findall(r"[\w-]+", part) if not _FILLER.fullmatch(w)]


def _open_grain(statement: str) -> set[str]:
    """``_GRAIN_OPEN`` when the statement can mean more grains than the ones it names."""
    return {_GRAIN_OPEN} if _OPEN_GRAIN.search(_SPELLED_OUT.sub(r"\1", statement)) else set()


def _is_plain(part: str) -> bool:
    return all(_PLAIN.fullmatch(word) for word in _foods(_in_one_word(part)))


def _in_one_word(text: str) -> str:
    """The text with the pulses and beans written in two parts put together."""
    text = _CHICKPEA.sub("kichererbse", text)
    return _BEAN_PRODUCT.sub(r"bohne\1\2", _OTHER_BEAN.sub(r"\1bohne", text))


def trace_traits(tags: object, named: Iterable[str] = ()) -> list[str]:
    """Trait names of the trace tags and the statement together, sorted, without duplicates.

    Wheat and rye always bring gluten along: a label that names only wheat concerns both. A grain
    the statement names stays next to a gluten tag, because Open Food Facts files rye, barley and
    oats under that tag as well: the printed word is the more exact one. Rye or wheat
    next to gluten, both from a list of tags, leaves open which other grain is meant.
    """
    known = tags if isinstance(tags, list) else []
    traits = {_TAG_TRAITS[t] for t in known if isinstance(t, str) and t in _TAG_TRAITS}
    printed = set(named)
    if "Gluten" in traits and (traits & {"Rye", "Wheat"}) - printed:
        traits.add(_GRAIN_OPEN)
    traits.update(printed)
    if traits & {"Wheat", "Rye"}:
        traits.add("Gluten")
    return sorted(traits)


def _named(statement: str) -> set[str]:
    statement = _in_one_word(statement)
    return {t for pattern, traits in _WORD_TRAITS if pattern.search(statement) for t in traits}
