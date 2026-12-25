"""web_recipes.py -- The ``web_recipes`` table: names of the recipes a portal has (ADR 0094).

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

#: Fooby's addresses lose every accented letter ("cr-me-br-l-e"): the words that come back.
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
)
_ACCENTED_WORDS = dict(_ACCENTED)


def _starts(plain: str) -> str:
    """ "most|cr-me" ends in one, but a single letter in front stands alone ("bianc|a-ai")."""
    return ("(?<![a-z])" if plain[1] == "-" else "") + re.escape(plain)


_ACCENTED_PATTERN = re.compile(
    "("
    + "|".join(_starts(plain) for plain in sorted(_ACCENTED_WORDS, key=len, reverse=True))
    + ")(?![a-z])"
)

#: "ae", "oe" and "ue" that are no umlaut. After a, e and q a "ue" never is one (sauer, neu).
_NO_UMLAUT = re.compile(
    r"\baero|aktuell|\baloe|baguette|\bblue(?:s|berr\w*)?\b|boeuf|\bbuen[ao]s?\b|caesar|coeur|duell|duett"
    r"|figues|fondue|fuego|goes|guetzli|huevos|huguette|\bindividuell|israel|\bjoel?\b|lingue|manuel"
    r"|merguez|meringue|michael|\bnoel|\bnuev|paella|\bpoes|potatoe|pueblo|puert|raphael|samuel|suey"
    r"|\btrue\b|(?<=[aeq])ue"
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
#: One letter alone although no accent was lost ("aglio e olio", "mac n cheese", "t-bone").
_LONE_LETTER = re.compile(r"\b(?:[densx]|t(?= bone))\b")


def _restore_umlauts(words: str) -> str:
    kept = [match.span() for match in _NO_UMLAUT.finditer(words)]

    def umlaut(match: re.Match[str]) -> str:
        inside = any(start <= match.start() < end for start, end in kept)
        return match.group() if inside else _UMLAUTS[match.group()]

    return re.sub("ae|oe|ue", umlaut, words)


def name_of(url: str) -> str | None:
    """The dish as its address names it; None when letters are missing that nobody can guess."""
    slug = url.rstrip("/").rsplit("/", 1)[-1]
    accented = _ACCENTED_PATTERN.sub(lambda m: _ACCENTED_WORDS[m.group()].replace(" ", "-"), slug)
    words = _restore_umlauts(accented.replace("-", " "))
    if not words.split() or re.search(r"\b[^\W\d]\b", _LONE_LETTER.sub("", words)):
        return None
    name = " ".join(w if w in _SMALL_WORDS else w[0].upper() + w[1:] for w in words.split())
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


def is_empty(conn: sqlite3.Connection) -> bool:
    """No portal's names are stored yet."""
    return conn.execute("SELECT 1 FROM web_recipes LIMIT 1").fetchone() is None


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
