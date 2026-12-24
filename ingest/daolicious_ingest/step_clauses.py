"""Clauses of a cooking step, so a heating verb only counts for the food of its own clause."""

from __future__ import annotations

import re

# Heat verbs as whole words, with any prefix ("an-", "auf-", "mit-", "weich-"): the infinitive,
# the participle and the forms recipes use in steps.
HEAT_VERB = re.compile(
    r"(?<!\w)(?!un)\w*?(?:backen|gebacken|bäckt|kochen|gekocht|kocht|köcheln|köchelt|dünsten|gedünstet|"
    r"braten|gebraten|brät|schmoren|geschmort|schmort|rösten|geröstet|röstet|ablöschen|"
    r"garen|gegart|gart|dämpfen|gedämpft|blanchieren|blanchiert|pochieren|pochiert|frittieren|"
    r"frittiert|karamellisieren|karamellisiert)(?!\w)"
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


def clauses_of(sentence: str, patterns: list[re.Pattern[str]]) -> list[str]:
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
                and (not _goes_on(piece) or names_food(patterns, piece))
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
        if names_food(patterns, part):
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
    for raw in _CLAUSE_SPLIT.split(main_clause(sentence)):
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
    return bool(_CLAUSE_END.fullmatch(word) or HEAT_VERB.fullmatch(word))


def main_clause(sentence: str) -> str:
    """The sentence without side clauses about something else ("während der Reis kocht,")."""
    return _SIDE_CLAUSE.sub(" ", sentence)


def names_food(patterns: list[re.Pattern[str]], sentence: str) -> bool:
    return any(p.search(sentence) for p in patterns)
