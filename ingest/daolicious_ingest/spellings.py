"""Spellings of one food folded onto the form the knowledge base knows."""

import re
from itertools import takewhile

# Every spelling shares its alias and swaps: "Nori-Blätter" and "Nori Blätter" are
# "noriblätter", the cabbage "Pack Choi" is "pak choi". Swiss
# names count as spellings too: "Gschwellti" are potatoes boiled in their skin, "Cervelas" the
# sausage "Cervelat". "Klementinen" only lose their plural: folded onto the C spelling, they
# would no longer match a title ("Klementinenkuchen"); a person's own word meets both spellings
# at runtime (FoodSpelling.cs).
_SPELLINGS: list[tuple[re.Pattern[str], str]] = [
    (re.compile(r"^nori[-\s]*bl(?:ä|ae)tter\b"), "noriblätter"),
    (re.compile(r"^nori[-\s]*blatt\b"), "noriblatt"),
    (re.compile(r"^klementinen$"), "klementine"),
    (re.compile(r"^pa(?:c?ks?)[-\s]*cho[iy]\b"), "pak choi"),
    (re.compile(r"^cervelas?\b"), "cervelat"),
    (re.compile(r"^gschwellti\b"), "kartoffel"),
    (re.compile(r"^vanille[-\s]+extrakt\b"), "vanilleextrakt"),
]

# A colour written after a one-word noun, inflected to fit it: "Pfeffer, weißer". White and
# black pepper are different entries, so the colour moves in front instead of being dropped.
_COLOUR_AFTER_RE = re.compile(
    r"^([^\W\d_][\w-]*)\s*,\s*((?:wei(?:ß|ss)|schwarz|bunt|gr(?:ü|ue)n|rot)er)(?=\s*(?:,|$))",
    re.IGNORECASE,
)


# A preserving method written after a one-word food: "Lachs, geräuchert", "Tomaten, getrocknet".
# Smoked, dried, pickled, salted or cured food is another entry on the histamine list than the
# fresh one, so the line keeps its form instead of losing the comma part. The entry's wording
# depends on the noun's gender and number, so only listed pairs and the meats of _MEAT_RE
# (``_kept_meat``) are rewritten; other foods keep the plain comma rule.
_FORM_AFTER_RE = re.compile(
    r"^([^\W\d_][\w-]*)\s*,\s*(?:"
    # "frisch mariniert" is fresh fish the cook marinates, "frisch gebeizt" is still cured.
    r"(?:(?:kalt|warm|hei(?:ß|ss)|sauer|luft|haus|selbst|frisch|mild|leicht)[-\s]*)*"
    r"(?P<cured>ger(?:ä|ae)uchert|gebeizt|grav[ae]d)"
    r"|(?:(?:kalt|hei(?:ß|ss)|sauer|luft)[-\s]*)?"
    r"(?P<kept>getrocknet|ged(?:ö|oe)rrt|eingelegt|gesalzen|gep(?:ö|oe)kelt|mariniert)"
    r")(?:e|er|es|en)?(?=[\s,;]|$)",
    re.IGNORECASE,
)


# Meat by its animal or cut: "Kokosfleisch" and "Krebsfleisch" end the same way and are none.
_MEAT_RE = re.compile(
    r"(?:bio-?)?(?:(?:jung)?rind(?:er|s)?|kalb|kalbs|schwein(?:e|s)?|(?:milch)?lamm|hammel|schaf|ziegen|zicklein|pferde?"
    r"|wild|hirsch|reh|wildschwein|gefl(?:ü|ue)gel|h(?:ä|ae)hnchen|h(?:ü|ue)hner|huhn|poulet|puten|pute|truthahn|truten"
    r"|enten|g(?:ä|ae)nse|kaninchen|hack|suppen|sied|gulasch|braten|schmor)?-?fleisch"
)

_FISH_CUTS = ("", "filet", "filets", "seite", "seiten", "scheiben", "rücken")


def _fish(names: tuple[str, ...], entry: str) -> dict[str, str]:
    """The fish, its plural and its cuts under one entry."""
    return {f"{name}{cut}": entry for name in names for cut in _FISH_CUTS}


#: Fish as a name ends, with the ending an adjective takes in front of it. "Tintenfisch" is none.
_FISH_ENDINGS: tuple[tuple[str, str], ...] = (
    *((name, "er") for name in (
        "lachs", "saibling", "zander", "heilbutt", "steinbutt", "kabeljau", "dorsch", "barsch",
        "thunfisch", "thon", "schellfisch", "butterfisch", "schwertfisch", "weissfisch",
        "weißfisch", "süsswasserfisch", "süßwasserfisch", "meerfisch",
        "aal", "hering", "stör", "hecht",
        "karpfen", "wels", "waller", "pangasius", "seeteufel", "skrei", "tilapia",
        "pollack", "pollock", "wittling", "steinbeißer", "steinbeisser", "seewolf", "merlan",
        "knurrhahn", "drachenkopf", "snapper", "schnapper", "goldbutt", "glattbutt", "bonito",
        "marlin", "rochen", "leng", "lumb", "hoki", "huchen", "stint", "hai", "döbel", "rapfen",
        "barramundi", "escolar", "kretzer", "fogosch", "sterlet",
    )),
    *((name, "e") for name in (
        "forelle", "makrele", "felchen", "renke", "maräne", "äsche", "sardine", "sardelle",
        "sprotte", "scholle", "seezunge", "dorade", "egli", "flunder", "brasse", "rotzunge",
        "hundszunge", "limande", "kliesche", "meerbarbe", "rotbarbe", "flussbarbe",
        "streifenbarbe", "reinanke", "schleie", "quappe", "aalrutte", "trüsche", "brosme",
        "brachse", "brachsme", "brachme", "plötze", "karausche", "lodde", "rotauge",
    )),
)  # fmt: skip
# "Räucherlachs (geräuchert)" and "Salzhering, gesalzen" say it already.
_KEPT_IN_NAME_RE = re.compile(r"r(?:ä|ae)ucher|rauch|salz|beiz|grav")
_FISH_METHODS = frozenset({"geräuchert", "gebeizt", "gesalzen"})
_KEPT_FISH_WORDS = frozenset(
    f"{method}{ending}" for method in _FISH_METHODS for ending in ("e", "er")
)
# "Soja-Lachs", "Karottenlachs": no fish is smoked there.
_PLANT_FISH_RE = re.compile(
    r"(?:vegan|veggie|soja|tofu|seitan|karotten|m(?:ö|oe)hren|r(?:ü|ue)bli|pflanzen)-?"
)
_FISH_CUT_RE = re.compile(r"(?:-?(?:filets?|seiten?|scheiben?|rücken|steaks?|stücke?|loins?))?$")


def _kept_fish(food: str, method: str) -> str | None:
    """ "Saiblingsfilets" and "gesalzen" as "gesalzener saibling"; None for any other food."""
    if method not in _FISH_METHODS or _KEPT_IN_NAME_RE.match(food) or _PLANT_FISH_RE.match(food):
        return None
    whole = _FISH_CUT_RE.sub("", food, count=1)
    for name in (whole, whole[:-1], whole[:-2]):
        for fish, ending in _FISH_ENDINGS:
            if name.endswith(fish) and whole[len(name) :] in ("", "e", "n", "en", "s"):
                return f"{method}{ending} {name}"
    return None


# With a word in front "Köhler" may be a brand, so the kept fish goes by its trade name.
_COALFISH = ("köhler", "koehler")

#: Preserving method -> food as written (lower case) -> the name the knowledge base lists.
_FORMS: dict[str, dict[str, str]] = {
    "geräuchert": {
        **_fish(("lachs",), "räucherlachs"),
        **_fish(("forelle", "forellen"), "räucherforelle"),
        **_fish(("makrele", "makrelen"), "makrelenfilet geräuchert"),
        **_fish(("fisch",), "räucherfisch"),
        **_fish(_COALFISH, "geräucherter seelachs"),
        "speck": "räucherspeck",
        "fleisch": "räucherfleisch",
    },
    "getrocknet": {
        "tomate": "getrocknete tomate",
        "tomaten": "getrocknete tomaten",
        "feige": "getrocknete feige",
        "feigen": "getrocknete feigen",
        "dattel": "datteln getrocknet",
        "datteln": "datteln getrocknet",
        "pflaume": "dörrpflaume",
        "pflaumen": "dörrpflaumen",
        "zwetschge": "dörrzwetschge",
        "zwetschgen": "dörrzwetschgen",
        "basilikum": "getrocknetes basilikum",
        "fleisch": "getrocknetes fleisch",
        "fisch": "getrocknete fische",
        "schinken": "luftgetrockneter schinken",
    },
    "eingelegt": {
        "gemüse": "eingelegtes gemüse",
        "gurke": "essiggurke",
        "gurken": "essiggurken",
    },
    "gebeizt": {
        **_fish(("fisch",), "gebeizter fisch"),
        **_fish(_COALFISH, "gebeizter seelachs"),
    },
    "gesalzen": {
        **_fish(("fisch",), "gesalzene fische"),
        **_fish(_COALFISH, "gesalzener seelachs"),
    },
    "gepökelt": {"fleisch": "gepökeltes fleisch"},
    "mariniert": {"fisch": "marinierte fische", "fleisch": "mariniertes fleisch"},
}
_FORMS["gedörrt"] = _FORMS["getrocknet"]
_FORM_SPELLINGS = {"geraeuchert": "geräuchert", "gedoerrt": "gedörrt", "gepoekelt": "gepökelt"}
_FORM_SPELLINGS |= {"graved": "gebeizt", "gravad": "gebeizt"}


# What a meat line lists behind the comma, one step at a time: a way of keeping it, or another
# step that keeps the list going ("gepfeffert", "in Streifen geschnitten").
_STEP_SPLIT_RE = re.compile(r"\s*(?:[,;&+]|\bund\b)\s*", re.IGNORECASE)
_KEPT_STEP_RE = re.compile(
    r"(?:(?:kalt|hei(?:ß|ss)|sauer|luft)[-\s]*|(?:fein|grob|frisch)\s+)?"
    r"(ger(?:ä|ae)uchert|getrocknet|ged(?:ö|oe)rrt|eingelegt|gesalzen|gep(?:ö|oe)kelt|mariniert"
    r"|gehackt|gemahlen)(?:\s|(?:e|er|es|en)?$)",
    re.IGNORECASE,
)
_OTHER_STEP_RE = re.compile(
    r"(?:in\s+\S+\s+)?(?:[a-zäöüß]+\s+)*(?:(?:ge|ab|ent|zer)[a-zäöüß]+(?:t|en)|frisch|mager|roh|zart|tk)"
)
_MEAT_LINE_RE = re.compile(r"([^\W\d_][\w-]*)\s*,\s*(.+)", re.DOTALL)
_KEPT_WORDS = frozenset(f"{method}es" for method in (*_FORMS, "gehackt", "gemahlen"))


def _method(word: str) -> str:
    return _FORM_SPELLINGS.get(word.lower(), word.lower())


def _kept_meat(text: str) -> str | None:
    """The meat with every way it is kept in front ("gehacktes mariniertes rindfleisch").

    None when the line is no listed meat or says nothing of the kind. Salt behind a meat is
    seasoning ("Rindfleisch, gesalzen und gepfeffert"), no curing.
    """
    line = _MEAT_LINE_RE.match(text)
    if line is None or not _MEAT_RE.fullmatch(line.group(1).lower()):
        return None
    methods: list[str] = []
    for step in _STEP_SPLIT_RE.split(line.group(2).strip()):
        if kept := _KEPT_STEP_RE.match(step):
            methods.append(_method(kept.group(1)))
        elif not _OTHER_STEP_RE.fullmatch(step):
            break
    methods = [m for m in dict.fromkeys(methods) if m != "gesalzen"]
    if not methods:
        return None
    food = line.group(1).lower()
    # A listed name is the strict entry of its own; a second word in front would hide it.
    if listed := next((_FORMS[m][food] for m in methods if food in _FORMS.get(m, {})), None):
        return listed
    return " ".join([f"{m}es" for m in methods] + [food])


def without_kept_state(name: str) -> str:
    """The meat or fish a line is about, without how it is kept ("mariniertes rindfleisch",
    "gesalzene fische").

    Titles say "Rindsragout" and "Fischcurry", so only the food itself can match them.
    """
    *kept, food = name.split() or [""]
    if _MEAT_RE.fullmatch(food) and _KEPT_WORDS.issuperset(kept):
        return food
    is_fish = food in ("fisch", "fische") or food.endswith(tuple(fish for fish, _ in _FISH_ENDINGS))
    return food if is_fish and _KEPT_FISH_WORDS.issuperset(kept) else name


def form_in_front(text: str) -> str:
    """Name a listed food by its preserved form ("Lachs, geräuchert" -> "räucherlachs").

    Anything after the method ("getrocknet, in Öl") goes, as the comma rule would drop it.
    """
    if meat := _kept_meat(text):
        return meat
    match = _FORM_AFTER_RE.match(text)
    if match is None:
        return text
    method = _method(match["cured"] or match["kept"])
    if method == "gesalzen" and is_seasoned_or_cooked(text[match.end() :]):
        return text
    food = match.group(1).lower()
    return _FORMS[method].get(food) or _kept_fish(food, method) or text


# One step of a note that seasons: "gepfeffert", "kräftig gewürzt", "mit Salz und Pfeffer gewürzt".
# Case tells it from the next food ("Kartoffeln gewürzt").
_SEASONING_STEP_RE = re.compile(
    r"(?:^|[,;/&+]|\bund\b|\bu\.)\s*(?:(?!(?:nicht|mit)\b)[a-zäöüß]+\s+)*(?:mit\s+[^,;]+\s)?"
    r"[Gg]e(?:pfeffer|würz|wuerz)t(?![^\W\d_])"
)
_PEPPER_RE = re.compile(r"\bpfeffer\b", re.IGNORECASE)
_LEFT_OUT_RE = re.compile(r"\b(?:ohne|kein\w*|nicht)\b[^,;]*", re.IGNORECASE)

# The dish goes on after the salt, unless the salt is soaked out first: that is done to salted fish.
_SOAKED_RE = re.compile(r"\b(?:gew(?:ä|ae)ssert|entsalzt|eingeweicht)\b", re.IGNORECASE)
_COOKED_RE = re.compile(
    r"\b(?:(?:an|kurz|scharf)?gebraten|gebacken|(?:ü|ue)berbacken|gegrillt|grilliert|frittiert|gegart"
    r"|ged(?:ü|ue)nstet|ged(?:ä|ae)mpft|pochiert|(?:be)?mehliert|paniert|gewendet|gew(?:ä|ae)lzt"
    r"|betr(?:ä|ae)ufelt|bestreut|best(?:ä|ae)ubt|bestrichen)\b",
    re.IGNORECASE,
)
_IN_CAPITALS_RE = re.compile(r"\b[A-ZÄÖÜ]{2,}\b")


def is_seasoned_or_cooked(note: str) -> bool:
    """Whether a note names pepper, spice or a cooking step: salt next to it is what the cook
    adds, no curing."""
    note = _IN_CAPITALS_RE.sub(lambda word: word[0].lower(), note)
    said = _LEFT_OUT_RE.sub("", note)
    return (
        _SEASONING_STEP_RE.search(note) is not None
        or _PEPPER_RE.search(said) is not None
        or (_COOKED_RE.search(said) is not None and _SOAKED_RE.search(said) is None)
    )


def colour_in_front(text: str) -> str:
    """Move an inflected colour from after the noun in front of it ("weißer Pfeffer")."""
    return _COLOUR_AFTER_RE.sub(r"\2 \1", text)


# Names after normalize(): "Gravlax-Senf-Dill-Sauce", "Graved Lachsgewürz". What goes with cured
# fish holds none of it, the same rule as CuredFishSauces.cs has for the rating.
_CURED_FISH = r"(?:grav(?:ed|ad)? ?(?:lachs|lax)|beizlachs)"
_CURED_FISH_SAUCE = (
    rf"\b{_CURED_FISH}(?: ?(?:honig|senf|dill))* ?"
    r"(?:(?P<sauce>saucen?|sossen?|dressings?)|gewuerz(?:e|mischung(?:en)?|zubereitung)?|beize)\b"
)
_CURED_FISH_SAUCE_RE = re.compile(_CURED_FISH_SAUCE)
# Behind another food neither the fish nor its sauce says what is bought.
_BESIDE_A_FOOD_RE = re.compile(
    rf"(?<=\w) (?:(?:fuer|zum?) (?:(?:den|einen) )?{_CURED_FISH}"
    rf"|(?:mit|in)(?: \w+)? {_CURED_FISH_SAUCE})$"
)


def fold_cured_fish_sauce(name: str) -> str:
    """The sauce or spice mix named after cured fish as "gravlaxsauce" or "gewuerz"; "dill fuer
    gravlax" and "lachs mit gravlaxsauce" keep only the food in front. ``name`` is normalized."""
    food = _BESIDE_A_FOOD_RE.sub("", name)
    return _CURED_FISH_SAUCE_RE.sub(lambda m: "gravlaxsauce" if m["sauce"] else "gewuerz", food)


# "Wiener" and "Frankfurter" are sausages where no noun follows ("Wiener Schnitzel" is none) and
# no food of the city stands in front ("Tortenboden, Wiener"): the rule SausageNames.cs has for
# the rating, on the name as written.
_DESCRIBING = (
    r"(?:extra|vegan|vegetarisch|bio|tk|frisch|fertig|heiß|heiss|warm|kalt|roh|gut|dick|dünn|duenn"
    r"|fein|grob|klein|quer|längs|laengs)"
)
_NO_NOUN = (
    r"(?:und|oder|sowie|bzw|mit|ohne|vom|von|aus|in|im|am|für|fuer|zum|zur|nach|à|je|pro|ca"
    r"|k?g|gramm|stk|stück|stueck|paar|er|packung|pack|dose|glas"
    r"|(?:auf|klein|fein|grob|ab|vor|tief)?(?:ge)?(?:schnitten|würfelt|wuerfelt|viertelt|halbiert"
    r"|räuchert|raeuchert|brüht|brueht|kocht|braten|grillt|kühlt|kuehlt|froren|häutet|haeutet"
    r"|macht|wärmt|waermt|tropft|pellt|waschen|hackt))"
)
_LETTER = r"[^\W\d_]"
_DASH = r"[-\u2010-\u2015]"
_FOOD_OF_THE_CITY_RE = re.compile(
    r"(?:(?:schnitzel|kaffee|boden)[\s,(]+"
    r"|(?:mehl|grie(?:ß|ss)(?:ler)?|kr(?:ä|ae)uter|kranz|melange|gr(?:ü|ue)ne\s+(?:so(?:ß|ss)e|sauce))"
    r"\s*[,(]\s*"
    r"|(?:br(?:ö|oe)tchen|salat)\s*\(\s*)$",
    re.IGNORECASE,
)
_MEANT_FOR_RE = re.compile(
    r"\bf(?:ü|ue)r\s(?:(?:die|den|das|eine?n?|\d+|hei(?:ß|ss)en?|warmen?|kleinen?)\s)*"
    rf"(?:(?:wiener|frankfurter|w(?:ü|ue)rstchen){_LETTER}*\s(?:und|oder)\s)?(?:{_LETTER}|{_DASH})*$",
    re.IGNORECASE,
)
_SKIPPED = r"\s\d½¼¾\"'„“”\u201a\u2018\u2019«»"
_WIENERLI_RE = re.compile(
    rf"(?:wiener|frankfurter)(?:le|l|n|s)?(?!{_LETTER})"
    rf"(?=[{_SKIPPED}]*(?:(?:{_DASH}\s[{_SKIPPED}]*)?{_DESCRIBING}(?!{_DASH}?{_LETTER})[{_SKIPPED}]*)*"
    rf"(?:$|[^{_SKIPPED}\w\u2010-\u2015-]"
    rf"|(?:{_DASH}\s[{_SKIPPED}]*)?{_NO_NOUN}(?!{_DASH}?{_LETTER})))"
    rf"|frankfurterli(?=s?(?!{_LETTER}))",
    re.IGNORECASE,
)
_CERVELAT_RE = re.compile(r"[csz]ervela(?:t|s(?!alat))?", re.IGNORECASE)


def fold_sausage(name: str) -> str:
    """The names of two sausages on one spelling each: "Geflügelwiener" is "Geflügelwienerli",
    "Servelas" is "cervelat"."""

    def fold(pattern: re.Pattern[str], text: str, spelling: str) -> str:
        def one(match: re.Match[str]) -> str:
            front = text[: match.start()]
            is_city_word = pattern is _WIENERLI_RE and not match[0].lower().endswith("li")
            city = is_city_word and _FOOD_OF_THE_CITY_RE.search(front)
            return match[0] if city or _MEANT_FOR_RE.search(front) else spelling

        return pattern.sub(one, text)

    return fold(_CERVELAT_RE, fold(_WIENERLI_RE, name, "wienerli"), "cervelat")


_ICE_FLAVOUR = (
    rf"(?:(?:(?<={_LETTER})beer(?:en)?|beeren|fr(?:u|ü|ue)chte?|kirsch(?:en)?|mango|maracuja"
    r"|passionsfrucht|ananas|bananen|zitronen|limetten|limonen|orangen|mandarinen|clementinen"
    r"|klementinen|grapefruit|pfirsich|aprikosen|marillen|nektarinen|apfel|birnen|quitten|pflaumen"
    r"|zwetschgen|rhabarber|melonen|kiwi|feigen|granatapfel|trauben|holunder|cassis|litschi|guaven"
    r"|papaya|dattel)(?:-|\s)?"
    r"|(?:kaffee|espresso|cappuccino|mokka|tiramisu|karamell?|caramel|toffee|nougat|cookies?"
    r"|pfefferminz|minz|zimt|malaga|amarena|rosinen|honig|ingwer|matcha|lebkuchen|marzipan|krokant"
    r"|eierlikör|eierlikoer|mohn|lavendel)-?"
    r"|(?P<milk>stracciatella|spaghetti)(?:-|\s)?)"
)
_ICE_RE = re.compile(
    rf"(?:{_LETTER}+-?)?{_ICE_FLAVOUR}eis(?:-?s?(?:kugeln?|becher|torten?|sorbet))?(?!-?{_LETTER})",
    re.IGNORECASE,
)
#: A word behind the ice that makes it another thing: "Fruchteis-Tee", "Mango Eis Würfel".
_NO_ICE_CREAM_RE = re.compile(
    rf"({_ICE_FLAVOUR}eis)(?:-(?!(?:s?(?:kugeln?|becher|torten?)|sorbet|wassereis)(?!{_LETTER}))"
    rf"(?={_LETTER})|(?:\s{{1,3}}|\s{{0,3}}\(\s{{0,3}})"
    rf"(?=(?:tee|w(?:ü|ue)rfeln?|pulver)(?!{_LETTER})))",
    re.IGNORECASE,
)
_FRUIT_ICE_RE = re.compile(
    rf"(?:(?!cookies){_LETTER}{{2,30}}es\s+)*"
    r"(?:wild|wald|garten)?(?:erd|him|brom|heidel|blau|johannis|stachel|preisel|moos|cran|holunder"
    rf"|wald|sauer|süß|suess|blut|honig|wasser)?{_ICE_FLAVOUR}eis",
    re.IGNORECASE,
)


def fold_flavoured_ice(name: str) -> str:
    """Ice cream named after its flavour on one spelling: "Zitronen-Eis" is "fruchteis".
    The twin of FlavouredIces.cs, on the name as written; ice cubes, iced tea and "Eis-Pulver"
    are no ice cream from the freezer and are joined, so their last part decides."""
    name = _NO_ICE_CREAM_RE.sub(r"\1", name)
    return _ICE_RE.sub(lambda m: f"{m['milk'].lower()}eis" if m["milk"] else "fruchteis", name)


def is_fruit_ice(name: str) -> bool:
    """Whether the whole name is one ice of a flavour without milk of its own, with nothing but
    adjectives in front ("gemischtes fruchteis"). Any other word there may be a second flavour
    that brings milk ("vanille erdbeer eis"). The twin of IceThatIsSorbet in FlavouredIces.cs."""
    match = _FRUIT_ICE_RE.fullmatch(name)
    return match is not None and not match["milk"]


_FISH_SPICE_RE = re.compile(
    r"\b(?:(?:fish|salmon|trout|cod) (?:seasonings?|spices?|rubs?)"
    r"|seasonings? for fish|(?:epices|assaisonnement) (?:a|pour) poissons?)\b"
    r"(?! (?:(?:rub|mix|blend|spice|seasoning)s? )*(?:[a-z]{3,}ed|crusts?|roasts?)\b)"
)


def fold_fish_spice(name: str) -> str:
    """ "Fish seasoning" is a spice, like "Fischgewürz"; "salmon spice crusted" is the fish.
    The twin of ForeignFishSpices.cs; ``name`` is normalized."""
    return _FISH_SPICE_RE.sub("gewuerz", name)


_JOINING = re.compile(
    r"and|with|or|on|for|in|to|from|plus|et|avec|ou|sur|pour|en|a|aux?"
    r"|und|mit|oder|auf|fuer|zu|zum|zur|aus|dazu|without|sans|ohne"
)
_OF = re.compile(r"of|du|des?|d|vo[nm]")
_ROE_WORDS = re.compile(
    r"(?:fish|fisch|poissons?|salmon|saumon|lachs|trout|truites?|forellen?|sturgeon|esturgeon|stoer"
    r"|lump|lumpfish|lompe|capelin|herring|hareng|herings?|cod|cabillaud|carp|carpe|pike|brochet"
    r"|whitefish|roe|rogen|oeufs?|ufs?|keta|ikura|tobiko|masago|beluga|os+[ei]tra|oscietra|oscietre"
    r"|sevruga|baeri|baerii|kaluga|amur|malossol|imperial|royal|black|red|golden|noirs?|rouges?"
    r"|schwarze?r?|roter?|deutscher?|echter?|german|danish|russian|iranian|french|italian|aquitaine"
    r"|cans?|tins?|canned|tinned|pickled|salted|smoked"
    r"|g|kg|ml|el|tl|tsp|tbsp|jar|glas|dose|the|fresh|frisch(?:e[rsn]?)?|frais|small|large)"
)
_CAVIAR_CARRIERS = re.compile(
    r"butter|sauces?|cream|creme|dip|spread|dressing|mayo|mayonnaise|pasta|spaghetti|linguine"
    r"|tagliatelle|tagliolini|noodles?|risotto|toasts?|canapes?|blinis?|sandwich(?:es)?|eggs?"
    r"|omelettes?|potato(?:es)?|pizza|tartlets?|tartelettes?"
)


_LISTED_CAVIAR = re.compile(r"\b(?:(?:aubergines?|eggplant) caviar|caviar d aubergine)")


def fold_other_caviar(name: str) -> str:
    """ "Caviar de legumes" and "balsamic caviar" are no roe: the word becomes one no stem knows.
    The twin of OtherCaviars.cs; ``name`` is normalized."""
    if _LISTED_CAVIAR.search(name):
        return name
    words = name.split(" ")
    for at, word in enumerate(words):
        if "caviar" not in word:
            continue
        before = list(
            takewhile(
                lambda w: not (_JOINING.fullmatch(w) or _OF.fullmatch(w)), reversed(words[:at])
            )
        )
        behind = list(takewhile(lambda w: not _JOINING.fullmatch(w), words[at + 1 :]))
        behind = [w for w in behind if not _CAVIAR_CARRIERS.fullmatch(w)]
        rest = [part for part in re.split("caviars?", word) if part]
        if not all(_ROE_WORDS.fullmatch(w) or _OF.fullmatch(w) for w in (*before, *rest, *behind)):
            words[at] = word.replace("caviar", "kawiar")
    return " ".join(words)


def fold_spelling(name: str) -> str:
    """Fold a known spelling at the start of ``name``; the rest of the name stays.

    Prefix folds, so "nori blätter geröstet" keeps its tail and still meets the alias.
    """
    for pattern, canonical in _SPELLINGS:
        if pattern.match(name):
            return pattern.sub(canonical, name, count=1)
    return name
