"""The nightly search for new recipes (ADR 0094): no network, no scorer process."""

from __future__ import annotations

import gzip
import io
import sqlite3
from email.message import Message
from typing import Any
from urllib.error import HTTPError

import pytest

from daolicious_ingest import discover as module
from daolicious_ingest import scrape_web, web_recipes
from daolicious_ingest.discover import (
    PAGES_PER_NIGHT,
    PORTALS,
    Net,
    discover,
    pick,
    recipe_addresses,
)
from daolicious_ingest.scrape_web import recipe_id_for_url
from daolicious_ingest.write_db import create_schema

DAY = "2026-12-24"
ROBOTS = "User-agent: *\nCrawl-delay: 10\nDisallow: /*.rss\n"


def _url(number: int) -> str:
    return f"https://fooby.ch/de/rezepte/{number}/gericht-{number}"


def _sitemap(*numbers: int) -> str:
    other = "<url><loc>https://fooby.ch/fr/recettes/1/plat</loc></url>"
    return other + "".join(f"<url><loc>{_url(n)}</loc></url>" for n in numbers)


class Web:
    """A portal that notes what was asked of it."""

    def __init__(self, *numbers: int, robots: str = ROBOTS) -> None:
        self.robots = robots
        self.sitemap = _sitemap(*numbers)
        self.scraped: list[str] = []
        self.waits: list[float] = []
        self.broken: dict[str, Exception] = {}

    def fetch(self, url: str, _max_bytes: int) -> str:
        return self.robots if url.endswith("robots.txt") else self.sitemap

    def scrape(self, url: str, allowed: Any) -> dict[str, Any]:
        assert allowed(url)
        self.scraped.append(url)
        if url in self.broken:
            raise self.broken[url]
        return {
            "title": "Kartoffelsuppe",
            "source_url": url,
            "ingredients": ["500 g Kartoffeln", "1 Zwiebel"],
            "instructions": "Kartoffeln kochen.",
        }


def _score(recipes: list[dict[str, Any]]) -> list[dict[str, Any]]:
    return [
        {**r, "flags": [{"display_name": "Zwiebel"}], "flags_version": 11, "total_time_minutes": 30}
        for r in recipes
    ]


def _run(conn: sqlite3.Connection, web: Web, day: str = DAY, also: tuple[str, ...] = ()) -> int:
    net = Net(web.fetch, web.scrape, web.waits.append)
    return discover(conn, day, also=also, net=net, score_many=_score)


@pytest.fixture
def conn():
    connection = sqlite3.connect(":memory:")
    create_schema(connection)
    connection.commit()
    yield connection
    connection.close()


def test_a_night_stores_rated_finds_without_the_recipe_text(conn):
    web = Web(1, 2)

    assert _run(conn, web) == 2

    rows = conn.execute("SELECT * FROM discoveries").fetchall()
    assert {row[1] for row in rows} == {_url(1), _url(2)}
    assert "500 g" not in str(rows)
    assert "kochen" not in str(rows)
    assert conn.execute("SELECT COUNT(*) FROM recipes").fetchone() == (0,)


def test_a_night_reads_few_pages_and_waits_before_each(conn):
    web = Web(*range(1, 50))

    _run(conn, web)

    assert len(web.scraped) == PAGES_PER_NIGHT
    assert web.waits == [10.0] * (PAGES_PER_NIGHT + 1)


def test_a_longer_crawl_delay_is_obeyed(conn):
    web = Web(1, robots="User-agent: *\nCrawl-delay: 25\n")

    _run(conn, web)

    assert set(web.waits) == {25.0}


def test_the_same_day_runs_once(conn):
    _run(conn, Web(1))
    again = Web(2)

    assert _run(conn, again) == 0
    assert again.scraped == []


def test_a_page_is_never_read_twice(conn):
    _run(conn, Web(1, 2))
    later = Web(1, 2, 3)

    _run(conn, later, "2026-12-25")

    assert later.scraped == [_url(3)]


def test_a_stopped_night_keeps_its_finds_and_goes_on_where_it_was(conn):
    numbers = range(1, 50)
    web = Web(*numbers)

    class Stopped(BaseException):
        """What ends the process: no handler for a broken page may catch it."""

    def sleep(_seconds: float) -> None:
        if len(web.scraped) == 2:
            raise Stopped

    with pytest.raises(Stopped):
        discover(conn, DAY, net=Net(web.fetch, web.scrape, sleep), score_many=_score)
    assert conn.execute("SELECT COUNT(*) FROM discoveries").fetchone() == (2,)
    again = Web(*numbers)

    assert _run(conn, again) == PAGES_PER_NIGHT - 2
    assert not set(again.scraped) & set(web.scraped)


def test_a_page_that_cannot_be_rated_stays_alone(conn):
    web = Web(1, 2)

    def score(recipes: list[dict[str, Any]]) -> list[dict[str, Any]]:
        if recipes[0]["source_url"] == _url(1):
            raise RuntimeError("scorer")
        return _score(recipes)

    net = Net(web.fetch, web.scrape, web.waits.append)

    assert discover(conn, DAY, net=net, score_many=score) == 1


def test_a_recipe_somebody_has_is_not_read(conn):
    conn.execute(
        "INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, flags_json,"
        " ingredients_json, ingested_at) VALUES (?, 't', ?, 0, 0, '[]', '[]', 'x')",
        (recipe_id_for_url(_url(1)), _url(1)),
    )
    web = Web(1)

    assert _run(conn, web) == 0
    assert web.scraped == []


def test_a_page_without_a_recipe_is_done_but_a_busy_server_is_asked_again(conn):
    web = Web(1, 2)
    web.broken = {
        _url(1): ValueError("no recipe"),
        _url(2): HTTPError(_url(2), 503, "busy", None, None),  # type: ignore[arg-type]
    }
    assert _run(conn, web) == 0
    later = Web(1, 2)

    _run(conn, later, "2026-12-25")

    assert later.scraped == [_url(2)]


def test_a_portal_out_of_reach_leaves_the_day_open(conn):
    web = Web(1)

    def offline(_url: str, _max_bytes: int) -> str:
        raise OSError("offline")

    with pytest.raises(module.PortalError, match="offline"):
        discover(conn, DAY, net=Net(offline, web.scrape, web.waits.append), score_many=_score)

    assert _run(conn, web) == 1


def test_a_dropped_connection_is_tried_again(conn):
    web = Web(1)
    drops = [OSError("reset"), OSError("reset")]

    def flaky(url: str, max_bytes: int) -> str:
        if drops:
            raise drops.pop()
        return web.fetch(url, max_bytes)

    stored = discover(conn, DAY, net=Net(flaky, web.scrape, web.waits.append), score_many=_score)

    assert stored == 1
    assert web.waits == [10.0] * 4


def test_the_program_says_what_it_did_or_what_failed(monkeypatch, tmp_path, capsys):
    monkeypatch.setattr(
        "sys.argv", ["discover", "--db", str(tmp_path / "recipes.db"), "--day", DAY]
    )
    monkeypatch.setattr(module, "discover", lambda _conn, _day, **_: 0)
    module.main()
    assert capsys.readouterr().out == "Discovered: 0, pages read today: Fooby 0 of 6\n"

    def fails(_conn: sqlite3.Connection, _day: str, **_: Any) -> int:
        raise module.PortalError("Fooby: nothing")

    monkeypatch.setattr(module, "discover", fails)
    with pytest.raises(SystemExit) as stopped:
        module.main()
    assert stopped.value.code == "The search ended early: Fooby: nothing"


@pytest.mark.parametrize(
    "error",
    [
        EOFError("cut off"),
        LookupError("unknown encoding"),
        scrape_web.UnsafeUrlError("not found"),
        scrape_web.RecipeNotFoundError("larger"),
    ],
)
def test_whatever_one_portal_answers_the_other_is_read(conn, error):
    web = TwoPortals([1], [2])

    def fetch(url: str, max_bytes: int) -> str:
        if url == PORTALS[0].sitemap:
            raise error
        return web.fetch(url, max_bytes)

    net = Net(fetch, web.scrape, web.waits.append)
    with pytest.raises(module.PortalError, match=f"^Fooby: .*{error}"):
        discover(conn, DAY, also=("Migusto",), net=net, score_many=_score)

    assert web.scraped == [_migusto(2)]


def test_a_forbidden_sitemap_is_not_read(conn):
    web = Web(1, robots="User-agent: *\nDisallow: /\n")

    with pytest.raises(module.PortalError, match=r"robots\.txt"):
        _run(conn, web)
    assert web.scraped == []


def test_a_sitemap_without_recipes_is_no_quiet_night(conn):
    with pytest.raises(module.PortalError, match="no recipe"):
        _run(conn, Web())


def test_a_night_without_any_answer_leaves_the_day_open(conn):
    web = Web(1, 2)
    web.broken = {_url(n): TimeoutError("slow") for n in (1, 2)}
    with pytest.raises(module.PortalError, match="slow"):
        _run(conn, web)

    assert _run(conn, Web(1, 2)) == 2


def _refuse(web: Web, *numbers: int) -> Web:
    web.broken = {
        _url(n): HTTPError(_url(n), 403, "Forbidden", None, None)  # type: ignore[arg-type]
        for n in numbers
    }
    return web


def test_a_portal_that_refuses_is_not_asked_more_often_over_the_tries_of_a_day(conn):
    web = _refuse(Web(*range(1, 50)), *range(1, 50))

    for asked in (2, 4, 6, 6):
        with pytest.raises(module.PortalError, match=r"403|refused"):
            _run(conn, web)
        assert len(web.scraped) == asked

    assert len(set(web.scraped)) == PAGES_PER_NIGHT


def test_refused_new_pages_do_not_block_the_nights_after(conn):
    old = range(1, 20)
    new = range(20, 26)
    _run(conn, Web(*old))

    for _ in range(3):
        with pytest.raises(module.PortalError, match="403"):
            _run(conn, _refuse(Web(*old, *new), *new), "2026-12-25")
    next_night = _refuse(Web(*old, *new), *new)

    assert _run(conn, next_night, "2026-12-26") == PAGES_PER_NIGHT
    assert not set(next_night.scraped) & {_url(n) for n in new}


def test_a_single_refused_page_does_not_end_the_night(conn):
    web = _refuse(Web(1, 2, 3), 2)

    assert _run(conn, web) == 2
    assert len(web.scraped) == 3


def test_finds_leave_after_a_week(conn):
    _run(conn, Web(1))

    _run(conn, Web(1), "2026-12-30")
    assert conn.execute("SELECT COUNT(*) FROM discoveries").fetchone() == (1,)

    _run(conn, Web(1), "2026-12-31")
    assert conn.execute("SELECT COUNT(*) FROM discoveries").fetchone() == (0,)


def test_the_database_is_free_while_the_network_is_asked(conn):
    web = Web(1, 2, 3)

    def sleep(_seconds: float) -> None:
        assert not conn.in_transaction

    discover(conn, DAY, net=Net(web.fetch, web.scrape, sleep), score_many=_score)


def test_new_recipes_come_first_then_a_draw_that_the_day_decides():
    addresses = recipe_addresses(PORTALS[0], _sitemap(*range(1, 40)))

    chosen = pick(addresses, 37, lambda _: False, DAY, 6)

    assert chosen[:2] == [_url(39), _url(38)]
    assert chosen == pick(addresses, 37, lambda _: False, DAY, 6)
    assert chosen != pick(addresses, 37, lambda _: False, "2026-12-25", 6)


def test_the_first_night_draws_from_everything():
    addresses = recipe_addresses(PORTALS[0], _sitemap(*range(1, 400)))

    assert pick(addresses, 0, lambda _: False, DAY, 6) != [_url(n) for n in range(399, 393, -1)]


def test_only_addresses_of_german_recipes_are_taken():
    assert recipe_addresses(module.PORTALS[0], _sitemap(7)) == {7: _url(7)}


@pytest.mark.parametrize("packed", [True, False])
def test_the_sitemap_is_asked_for_packed_and_read_either_way(monkeypatch, packed):
    asked = []

    class Opener:
        def open(self, request, timeout):
            asked.append(request.get_header("Accept-encoding"))
            answer = io.BytesIO(gzip.compress(b"<urlset/>") if packed else b"<urlset/>")
            answer.headers = Message()  # type: ignore[attr-defined]
            if packed:
                answer.headers["Content-Encoding"] = "gzip"  # type: ignore[attr-defined]
            return answer

    monkeypatch.setattr(scrape_web, "ensure_public_host", lambda _url: None)
    monkeypatch.setattr(scrape_web.urllib.request, "build_opener", lambda *_: Opener())

    assert module.fetch_text("https://fooby.ch/sitemap.xml", 100) == "<urlset/>"
    assert asked == ["gzip"]
    with pytest.raises(scrape_web.RecipeNotFoundError, match="larger"):
        module.fetch_text("https://fooby.ch/sitemap.xml", 5)


def _names(conn: sqlite3.Connection) -> list[tuple[str, str]]:
    return conn.execute("SELECT source_url, title FROM web_recipes ORDER BY source_url").fetchall()


def test_the_sitemap_also_gives_the_names_for_the_search(conn):
    _run(conn, Web(1, 2))
    assert _names(conn) == [(_url(1), "Gericht 1"), (_url(2), "Gericht 2")]

    _run(conn, Web(2, 3), "2026-12-25")
    assert [url for url, _ in _names(conn)] == [_url(2), _url(3)]


def test_an_empty_sitemap_keeps_the_names(conn):
    _run(conn, Web(1))
    with pytest.raises(module.PortalError, match="no recipe"):
        _run(conn, Web(), "2026-12-25")

    assert [url for url, _ in _names(conn)] == [_url(1)]


def test_the_names_of_a_portal_no_longer_read_are_dropped(conn):
    web_recipes.store(conn, "Gone", ["https://gone.example/rezepte/lasagne"])

    _run(conn, Web(1))

    assert _names(conn) == [(_url(1), "Gericht 1")]


def test_a_day_already_done_still_fetches_missing_names_without_reading_more_pages(conn):
    numbers = range(1, 50)
    _run(conn, Web(*numbers))
    conn.execute("DELETE FROM web_recipes")
    again = Web(*numbers)

    _run(conn, again)

    assert again.scraped == []
    assert len(_names(conn)) == len(numbers)


def test_a_portal_for_private_use_gives_no_names(conn):
    web_recipes.store(conn, "Migusto", ["https://migusto.migros.ch/de/rezepte/lasagne"])

    _run(conn, TwoPortals([1], [2]), also=("Migusto",))

    assert conn.execute("SELECT portal FROM discoveries ORDER BY portal").fetchall() == [
        ("Fooby",),
        ("Migusto",),
    ]
    assert _names(conn) == [(_url(1), "Gericht 1")]


def test_missing_names_do_not_open_the_day_of_another_portal(conn):
    _run(conn, TwoPortals([1], [2]), also=("Migusto",))
    conn.execute("DELETE FROM web_recipes")
    again = TwoPortals([1], [2, 3])

    _run(conn, again, also=("Migusto",))

    assert again.scraped == []
    assert _names(conn) == [(_url(1), "Gericht 1")]


def test_a_second_run_of_the_day_says_that_it_is_one(monkeypatch, tmp_path, capsys):
    db = tmp_path / "recipes.db"
    monkeypatch.setattr("sys.argv", ["discover", "--db", str(db), "--day", DAY])
    connection = sqlite3.connect(db)
    create_schema(connection)
    _run(connection, Web(1))
    connection.close()

    module.main()

    assert capsys.readouterr().out.splitlines()[0] == "Already searched today"


def test_the_second_try_with_nothing_left_after_refusals_fails_too(conn):
    web = _refuse(Web(1, 2), 1, 2)

    for _ in range(2):
        with pytest.raises(module.PortalError, match="no recipe page"):
            _run(conn, web)

    assert len(web.scraped) == 2


def test_new_recipes_not_asked_for_after_refusals_stay_first(conn):
    _run(conn, Web(*range(1, 40)))
    everything = range(1, 47)
    _run(conn, _refuse(Web(*everything), 45, 44), "2026-12-25")

    later = Web(*everything)
    _run(conn, later, "2026-12-26")

    assert later.scraped[:4] == [_url(n) for n in (43, 42, 41, 40)]


def _migusto(number: int) -> str:
    return f"https://migusto.migros.ch/de/rezepte/gericht-{number}/{number}"


class TwoPortals(Web):
    """Both portals; each answers with its own sitemap."""

    def __init__(self, fooby: list[int], migusto: list[int]) -> None:
        super().__init__(*fooby)
        self.migusto = "".join(f"<url><loc>{_migusto(n)}</loc></url>" for n in migusto)
        self.offline = ""

    def fetch(self, url: str, max_bytes: int) -> str:
        if self.offline and self.offline in url:
            raise OSError("offline")
        if url == "https://migusto.migros.ch/de/sitemap.xml":
            return self.migusto
        return super().fetch(url, max_bytes)


def test_a_portal_for_private_use_is_read_only_when_named(conn):
    assert _run(conn, TwoPortals([1], [2])) == 1
    assert _run(conn, TwoPortals([1], [2]), also=("Migusto",)) == 1

    found = {row[0] for row in conn.execute("SELECT portal FROM discoveries")}
    assert found == {"Fooby", "Migusto"}


def test_finds_of_a_portal_no_longer_named_go_at_once(conn):
    _run(conn, TwoPortals([1], [2]), also=("Migusto",))

    _run(conn, TwoPortals([1], [2]))

    assert conn.execute("SELECT portal FROM discoveries").fetchall() == [("Fooby",)]


def test_every_portal_has_its_own_pages_for_the_night(conn):
    web = TwoPortals(list(range(1, 20)), list(range(1, 20)))

    assert _run(conn, web, also=("Migusto",)) == 2 * PAGES_PER_NIGHT


@pytest.mark.parametrize("gone", ["fooby", "migusto"])
def test_a_portal_out_of_reach_does_not_stop_the_other(conn, gone):
    web = TwoPortals([1], [2])
    web.offline = gone

    with pytest.raises(module.PortalError, match=f"(?i){gone}.*offline"):
        _run(conn, web, also=("Migusto",))
    assert len(web.scraped) == 1

    web.offline = ""
    assert _run(conn, web, also=("Migusto",)) == 1
    assert len(web.scraped) == 2


def test_a_portal_without_running_numbers_is_a_draw_every_night():
    swissmilk = next(p for p in PORTALS if p.name == "Swissmilk")
    base = "https://www.swissmilk.ch/de/rezepte-kochideen"
    sitemap = f"<loc>{base}/saisonkalender/</loc>" + "".join(
        f"<loc>{base}/rezepte/LM2010{n:02}_64_B/gericht-{n}/</loc>" for n in range(30)
    )

    addresses = recipe_addresses(swissmilk, sitemap)

    assert len(addresses) == 30
    assert recipe_addresses(swissmilk, sitemap * 2) == addresses
    assert max(addresses) < 0
    assert len(pick(addresses, 0, lambda _: False, DAY, 6)) == 6


def test_a_misspelt_portal_shows_in_the_result_and_stops_nothing(monkeypatch, tmp_path, capsys):
    db = str(tmp_path / "recipes.db")
    monkeypatch.setattr("sys.argv", ["discover", "--db", db, "--day", DAY, "--also", "migusto"])
    monkeypatch.setattr(module, "discover", lambda _conn, _day, **_: 0)

    module.main()

    line = "Discovered: 0, pages read today: Fooby 0 of 6; unknown portal: migusto\n"
    assert capsys.readouterr().out == line

    def down(_conn, _day, **_):
        raise module.PortalError("Fooby: down")

    monkeypatch.setattr(module, "discover", down)
    with pytest.raises(SystemExit, match="Fooby: down; unknown portal: migusto"):
        module.main()
