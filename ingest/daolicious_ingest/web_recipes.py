"""web_recipes.py -- The ``web_recipes`` table: names of the recipes Fooby has (ADR 0094).

Whoever searches a dish by its name finds these below the household's own recipes; a tap
imports one like a pasted link. The nightly search fills the table from the sitemap it reads
anyway, so nothing more is asked of the portal, neither at night nor while somebody types.

A sitemap holds addresses, not names, so the name is read back from the address:
``kuerbis-cr-me-br-l-e`` becomes "Kürbis Crème Brûlée". It is only a label for the tap: the
import takes the real title from the page.
"""

from __future__ import annotations

import re
import sqlite3
import unicodedata
from collections.abc import Iterable

from daolicious_ingest.scrape_web import recipe_id_for_url

#: Fooby's addresses lose every accented letter and apostrophe ("cr-me-br-l-e", "shepherd-s"): the
#: words that come back.
_ACCENTED = (
    ("cr-me-fra-che", "crème fraîche"),
    ("br-l-e", "brûlée"),
    ("brul-e", "brûlée"),
    ("cr-me", "crème"),
    ("cr-pe", "crêpe"),
    ("cr-pes", "crêpes"),
    ("entrec-te", "entrecôte"),
    ("chicor-e", "chicorée"),
    ("chicor-es", "chicorées"),
    ("chicor-esalat", "chicoréesalat"),
    ("ap-ro", "apéro"),
    ("ap-rokranz", "apérokranz"),
    ("ap-ritif", "apéritif"),
    ("gruy-re", "gruyère"),
    ("jalape-o", "jalapeño"),
    ("b-arnaise", "béarnaise"),
    ("b-chamelsauce", "béchamelsauce"),
    ("b-nh-m", "bánh mì"),
    ("l-ngos", "lángos"),
    ("t-te-de-moine", "tête de moine"),
    ("meuni-re", "meunière"),
    ("ch-teaubriand", "châteaubriand"),
    ("salade-ni-oise", "salade niçoise"),
    ("past-is-de-nata", "pastéis de nata"),
    ("pi-a-colada", "piña colada"),
    ("za-atar", "za'atar"),
    ("a-ai", "açaí"),
    ("arr-z", "arroz"),
    ("pissaladi-re", "pissaladière"),
    ("fris-e", "frisée"),
    ("g-teau", "gâteau"),
    ("sabl", "sablé"),
    ("sabl-s", "sablés"),
    ("souffl-s", "soufflés"),
    ("pralin-s", "pralinés"),
    ("canap-s", "canapés"),
    ("crudit-s", "crudités"),
    ("pur-e", "purée"),
    ("entr-e", "entrée"),
    ("pur-es", "purées"),
    ("entr-es", "entrées"),
    ("souffl", "soufflé"),
    ("pralin", "praliné"),
    ("canap", "canapé"),
    ("frapp", "frappé"),
    ("carr", "carré"),
    ("carr-s", "carrés"),
    ("feuillet-s", "feuilletés"),
    ("caf", "café"),
    ("caff", "caffè"),
    ("rag", "ragù"),
    ("ros", "rosé"),
    ("pok", "poké"),
    ("cro-tons", "croûtons"),
    ("cr-perollen", "crêperollen"),
    ("entrec-tes", "entrecôtes"),
    ("supr-me", "suprême"),
    ("ch-vre", "chèvre"),
    ("goug-res", "gougères"),
    ("fl-tes", "flûtes"),
    ("g-teaux", "gâteaux"),
    ("l-man", "léman"),
    ("b-che-de-no-l", "bûche de noël"),
    ("coupe-p-tillant", "coupe pétillant"),
    ("a-oli", "aïoli"),
    ("lime-a", "limeña"),
    ("b-n-thit", "bún thit"),
    ("chorip-n", "choripán"),
    ("padr-n", "padrón"),
    ("sm-rrebr-d", "smørrebrød"),
    ("skolebr-d", "skolebrød"),
    ("r-dgr-d-med-fl-de", "rødgrød med fløde"),
    ("dr-mmekage", "drømmekage"),
    ("kalbsmedaillons-l-orange", "kalbsmedaillons à l'orange"),
    ("lillet-j-adore", "lillet j'adore"),
    ("pain-d-pi", "pain d'épi"),
    ("d-arancia", "d'arancia"),
    ("d-espelette", "d'espelette"),
    ("d-europe", "d'europe"),
    ("andermatt-s", "andermatt's"),
    ("beaver-s", "beaver's"),
    ("bee-s", "bee's"),
    ("captain-s", "captain's"),
    ("king-s", "king's"),
    ("mary-s", "mary's"),
    ("omi-s", "omi's"),
    ("pimm-s", "pimm's"),
    ("shepherd-s", "shepherd's"),
    ("sheperd-s", "shepherd's"),
    ("tommy-s", "tommy's"),
    ("vanillacrunnch-s", "vanillacrunnch's"),
)
_ACCENTED_WORDS = dict(_ACCENTED)


#: Three letters also end other words ("rag", "ros").
_SHORT = 3


def _starts(plain: str) -> str:
    """ "most|cr-me" ends in one, but what is short stands alone ("bianc|a-ai", "ganz|caf")."""
    alone = plain[1] == "-" or len(plain) <= _SHORT
    return ("(?<![a-z])" if alone else "") + re.escape(plain)


_ACCENTED_PATTERN = re.compile(
    "("
    + "|".join(_starts(plain) for plain in sorted(_ACCENTED_WORDS, key=len, reverse=True))
    + ")(?![a-z])"
)

#: "ae", "oe" and "ue" that are no umlaut. After a, e and q a "ue" never is one (sauer, neu), nor is
#: an "ae" or "oe" before an i (Mango|eis, Schoko|eier), except in "europäisch".
_NO_UMLAUT = re.compile(
    r"[ao]ei(?!sch)|abuela|\baero|aktuell|\baloe|baguette|barbecue|\bblue(?:s|berr\w*)?\b|\bbuen[ao]s?\b|caesar"
    r"|cazuela|[cs]oeur|duell|duett|figues|fondue|fuego|genues|goes|guetzli|huevos|huguette|\bindividuell"
    r"|israel|\bjoel?\b|lingue|maestr|manuel|merguez|meringue|michael|moelleux|\bnoel|\bnuev|oeuf|paella"
    r"|\bpoes|potatoe|pueblo|puert|raffael|raphael|revuelt|samuel|suey|tomatoe|\btrue\b|(?<=[aeq])ue"
)
_UMLAUTS = {"ae": "ä", "oe": "ö", "ue": "ü"}

#: Stay small inside a name.
_SMALL_WORDS = frozenset(
    re.split(
        " ",
        "à ai al alla alle an au auf aus avec con d da dal de del dem den der di die du e et für im"
        " in la le mit nach oder ohne on the to und vom von with zu zum zur",
    )
)
#: One letter alone although none was lost: the Italian "and" between two words that both can stand
#: next to it ("aglio e olio"; "pur e" lost an accent), and a few fixed names.
_LONE_LETTER = re.compile(
    r"(?<=[aeio] )e(?= [a-z]{4})|\bà\b"
    r"|\b(?:beeren|crush|mac|surf|sweet) n\b|\bt(?= bone\b)|\bx(?= mas\b)|\w'\w"
)


def _restore_umlauts(words: str) -> str:
    kept = [match.span() for match in _NO_UMLAUT.finditer(words)]

    def umlaut(match: re.Match[str]) -> str:
        inside = any(start <= match.start() < end for start, end in kept)
        return match.group() if inside else _UMLAUTS[match.group()]

    return re.sub("ae|oe|ue", umlaut, words)


def _capital(word: str) -> str:
    """ "l'orange" keeps its article small."""
    article = 2 if re.match(r"[dlj]'", word) else 0
    return word[:article] + word[article].upper() + word[article + 1 :]


def name_of(url: str) -> str | None:
    """The dish as its address names it; None when letters are missing that nobody can guess."""
    slug = url.rstrip("/").rsplit("/", 1)[-1]
    accented = _ACCENTED_PATTERN.sub(lambda m: _ACCENTED_WORDS[m.group()].replace(" ", "-"), slug)
    words = _restore_umlauts(accented.replace("-", " "))
    if not words.split() or re.search(r"\b[^\W\d]\b", _LONE_LETTER.sub("", words)):
        return None
    name = " ".join(w if w in _SMALL_WORDS else _capital(w) for w in words.split())
    return name[0].upper() + name[1:]


def words_of(name: str) -> str:
    """*name* as the app's search folds it (``RecipeSearch.Normalize``), so SQL can preselect."""
    lower = name.lower().replace("ß", "ss")
    for letters, one in (("ae", "a"), ("oe", "o"), ("ue", "u")):
        lower = lower.replace(letters, one)
    plain = "".join(
        c for c in unicodedata.normalize("NFD", lower) if unicodedata.category(c) != "Mn"
    )
    return " ".join("".join(c if c.isalnum() else " " for c in plain).split())


def create(conn: sqlite3.Connection) -> None:
    """Create the table (schema 21)."""
    conn.execute("""
        CREATE TABLE IF NOT EXISTS web_recipes (
            id          TEXT PRIMARY KEY,
            source_url  TEXT NOT NULL,
            portal      TEXT NOT NULL,
            title       TEXT NOT NULL,
            words       TEXT NOT NULL
        )
    """)


def is_empty(conn: sqlite3.Connection, portal: str) -> bool:
    """No name of *portal* is stored yet."""
    row = conn.execute("SELECT 1 FROM web_recipes WHERE portal = ? LIMIT 1", (portal,)).fetchone()
    return row is None


def forget_other_portals(conn: sqlite3.Connection, portals: Iterable[str]) -> None:
    """Drop the names of every portal that is not one of *portals*."""
    kept = list(portals)
    marks = ", ".join("?" * len(kept))
    conn.execute(f"DELETE FROM web_recipes WHERE portal NOT IN ({marks})", kept)


def store(conn: sqlite3.Connection, portal: str, urls: Iterable[str]) -> None:
    """Make the names of *portal* those of *urls*; only what changed is written."""
    current = {
        recipe_id_for_url(url): (url, title, words_of(title))
        for url in urls
        if (title := name_of(url)) is not None
    }
    stored = {
        row[0]: (row[1], row[2], row[3])
        for row in conn.execute(
            "SELECT id, source_url, title, words FROM web_recipes WHERE portal = ?", (portal,)
        )
    }
    conn.executemany(
        "DELETE FROM web_recipes WHERE id = ?", [(key,) for key in stored.keys() - current.keys()]
    )
    conn.executemany(
        "INSERT OR REPLACE INTO web_recipes (id, source_url, portal, title, words)"
        " VALUES (?, ?, ?, ?, ?)",
        [
            (key, url, portal, title, words)
            for key, (url, title, words) in current.items()
            if stored.get(key) != (url, title, words)
        ],
    )
