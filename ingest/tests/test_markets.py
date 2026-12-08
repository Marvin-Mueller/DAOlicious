"""Tests for markets.py (Overpass query, parsing, privacy rounding)."""

from __future__ import annotations

import json

import pytest

from daolicious_ingest import markets

PAYLOAD = {
    "elements": [
        {
            "type": "node",
            "id": 1,
            "lat": 47.371,
            "lon": 8.541,
            "tags": {
                "shop": "supermarket",
                "brand": "Migros",
                "name": "Migros Limmatplatz",
                "addr:street": "Limmatstrasse",
                "addr:housenumber": "152",
                "addr:postcode": "8005",
                "addr:city": "Zürich",
                "opening_hours": "Mo-Sa 08:00-20:00",
            },
        },
        {
            "type": "way",
            "id": 2,
            "center": {"lat": 47.38, "lon": 8.54},
            "tags": {"shop": "supermarket", "name": "Coop City"},
        },
        {
            "type": "node",
            "id": 1,
            "lat": 47.371,
            "lon": 8.541,
            "tags": {"shop": "supermarket", "brand": "Migros"},
        },
        {
            "type": "node",
            "id": 3,
            "lat": 47.37,
            "lon": 8.54,
            "tags": {"shop": "supermarket", "name": "Quartierladen"},
        },
        {"type": "way", "id": 4, "tags": {"shop": "supermarket", "brand": "Lidl"}},
    ]
}


def test_round_location_keeps_two_decimals_and_rejects_nonsense():
    assert markets.round_location(47.376887, 8.541694) == (47.38, 8.54)
    with pytest.raises(ValueError):
        markets.round_location(123.0, 8.0)


def test_query_asks_for_known_chains_around_point():
    q = markets.build_query(47.38, 8.54, 3000)
    assert "around:3000,47.38,8.54" in q
    assert "migros" in q and "coop" in q and "out center tags" in q


def test_parse_keeps_chains_dedups_and_sorts_by_distance():
    result = markets.parse_markets(PAYLOAD, 47.37, 8.54)

    assert [m["chain"] for m in result] == ["migros", "coop"]
    first = result[0]
    assert first["id"] == "node/1"
    assert first["address"] == "Limmatstrasse 152, 8005 Zürich"
    assert first["openingHours"] == "Mo-Sa 08:00-20:00"
    assert first["hoursComplete"] is True
    assert {"day": 5, "from": "08:00", "to": "20:00"} in first["hours"]
    assert result[1]["hours"] == []
    assert result[1]["hoursComplete"] is False
    assert first["distanceM"] < result[1]["distanceM"]
    assert result[1]["address"] == ""


def test_chain_of_reads_brand_then_name():
    assert markets.chain_of({"brand": "ALDI SUISSE"}) == "aldi"
    assert markets.chain_of({"name": "Migrolino Bahnhof"}) == "migros"
    assert markets.chain_of({"name": "Bäckerei"}) is None


def test_main_writes_file_with_rounded_location(tmp_path, monkeypatch):
    seen = {}

    def fake_fetch(query, endpoints, **_kwargs):
        seen["query"] = query
        seen["endpoints"] = endpoints
        return PAYLOAD

    monkeypatch.setattr(markets, "fetch", fake_fetch)
    out = tmp_path / "markets.json"

    assert (
        markets.main(
            ["--lat", "47.376887", "--lon", "8.541694", "--radius", "99999", "--out", str(out)]
        )
        == 0
    )

    data = json.loads(out.read_text(encoding="utf-8"))
    assert data["radiusM"] == markets.MAX_RADIUS_M
    assert len(data["markets"]) == 2
    assert "47.376887" not in seen["query"]
    assert "47.38,8.54" in seen["query"]
    assert seen["endpoints"][0] == markets.OVERPASS_CH_URL


def test_main_reports_network_error(tmp_path, monkeypatch):
    def down(_url, _query, _timeout):
        raise markets.urllib.error.URLError("down")

    monkeypatch.setattr(markets, "fetch_one", down)
    out = tmp_path / "markets.json"

    assert markets.main(["--lat", "47.3", "--lon", "8.5", "--out", str(out)]) == 3
    assert not out.exists()


@pytest.mark.parametrize(
    "answer",
    [
        {"remark": "runtime error: Query timed out", "elements": []},
        {"version": 0.6},
        {"elements": "kaputt"},
    ],
)
def test_main_keeps_old_file_on_incomplete_answer(tmp_path, monkeypatch, answer):
    out = tmp_path / "markets.json"
    out.write_text('{"markets": [{"id": "node/1"}]}', encoding="utf-8")
    monkeypatch.setattr(markets, "fetch_one", lambda _u, _q, _t: answer)

    assert markets.main(["--lat", "47.3", "--lon", "8.5", "--out", str(out)]) == 3
    assert "node/1" in out.read_text(encoding="utf-8")


def _http_error(code):
    return markets.urllib.error.HTTPError("u", code, "busy", {}, None)  # type: ignore[arg-type]


def test_fetch_falls_back_to_next_instance_until_one_answers():
    calls = []
    answers = {
        "a": _http_error(502),
        "b": ValueError("error page instead of JSON"),
        "c": {"remark": "runtime error: Query timed out", "elements": []},
        "d": {"elements": [{"type": "node", "id": 1}]},
    }

    def fake_one(url, _query, timeout):
        calls.append((url, timeout))
        answer = answers[url]
        if isinstance(answer, Exception):
            raise answer
        return answer

    assert markets.fetch("q", ["a", "b", "c", "d", "e"], fake_one) == answers["d"]
    assert [u for u, _ in calls] == ["a", "b", "c", "d"]
    assert all(t <= markets.TIMEOUT_S for _, t in calls)


def test_fetch_reports_every_failure_and_respects_the_deadline():
    now = [0.0]

    def slow(url, _query, timeout):
        now[0] += timeout
        raise TimeoutError

    with pytest.raises(markets.OverpassError) as err:
        markets.fetch(
            "q",
            [
                "https://a.example/x",
                "https://b.example/x",
                "https://c.example/x",
                "https://d.example/x",
            ],
            slow,
            lambda: now[0],
        )
    message = str(err.value)
    assert "a.example TimeoutError" in message
    assert "deadline" in message
    assert now[0] <= markets.DEADLINE_S


def test_endpoints_put_the_swiss_instance_first_only_in_switzerland():
    assert markets.endpoints_for(47.38, 8.54)[0] == markets.OVERPASS_CH_URL
    assert markets.endpoints_for(52.52, 13.40) == list(markets.OVERPASS_URLS)


def test_shipped_hints_are_valid_and_reach_the_markets():
    hints = markets.load_hints()
    assert hints["migros"] == [{"line": "aha!", "kinds": ["lactose", "gluten"]}]
    assert set(hints) <= set(markets.CHAINS)

    parsed = markets.parse_markets(PAYLOAD, 47.37, 8.54, hints)
    by_chain = {m["chain"]: m for m in parsed}
    assert by_chain["migros"]["hints"][0]["line"] == "aha!"
    assert by_chain["coop"]["hints"][0]["line"] == "Free From"


def test_load_hints_skips_unknown_chains_kinds_and_broken_files(tmp_path):
    path = tmp_path / "hints.json"
    path.write_text(
        json.dumps(
            {
                "_comment": "x",
                "migros": [{"line": "aha!", "kinds": ["lactose", "histamine"]}, {"line": ""}],
                "tante-emma": [{"line": "X", "kinds": ["lactose"]}],
                "coop": [{"line": "Y", "kinds": []}],
            }
        ),
        encoding="utf-8",
    )
    assert markets.load_hints(path) == {"migros": [{"line": "aha!", "kinds": ["lactose"]}]}

    path.write_text("{kaputt", encoding="utf-8")
    assert markets.load_hints(path) == {}
    assert markets.load_hints(tmp_path / "missing.json") == {}


def test_more_chains_are_recognised():
    assert markets.chain_of({"brand": "Kaufland"}) == "kaufland"
    assert markets.chain_of({"name": "PENNY Markt"}) == "penny"
    assert markets.chain_of({"brand": "Netto Marken-Discount"}) == "netto"
    assert "kaufland" in markets.build_query(47.38, 8.54, 3000)
    assert markets.chain_of({"shop": "supermarket", "name": "denn's Biomarkt"}) == "denns"
    assert markets.chain_of({"shop": "supermarket", "brand": "Bio Company"}) == "biocompany"


def test_drugstores_are_recognised_only_as_drugstores():
    assert markets.chain_of({"shop": "chemist", "name": "dm-drogerie markt"}) == "dm"
    assert markets.chain_of({"shop": "chemist", "brand": "Müller"}) == "mueller"
    assert markets.chain_of({"shop": "chemist", "brand": "Rossmann"}) == "rossmann"
    assert markets.chain_of({"shop": "chemist", "brand": "BUDNI"}) == "budni"
    # A supermarket or bakery named like a drugstore chain is not one.
    assert markets.chain_of({"shop": "supermarket", "name": "Müller Frischmarkt"}) is None
    assert markets.chain_of({"shop": "chemist", "name": "Coop Vitality"}) is None
    query = markets.build_query(47.38, 8.54, 3000)
    assert '["shop"="chemist"]' in query and "rossmann" in query
    # Drugstore names are not matched against supermarkets.
    grocery_part = query.split('["shop"="chemist"]')[0]
    assert "rossmann" not in grocery_part and "müller" not in grocery_part


def test_every_market_carries_the_kind_of_its_chain():
    assert markets.kind_of("migros") == "supermarket"
    assert markets.kind_of("dm") == "drugstore"
    assert markets.kind_of("rossmann") == "drugstore"
    assert markets.kind_of("alnatura") == "organic"
    assert markets.kind_of("denns") == "organic"
    assert set(markets.CHAINS) >= markets.ORGANIC
    payload = {
        "elements": [
            {
                "type": "node",
                "id": 7,
                "lat": 47.37,
                "lon": 8.54,
                "tags": {"shop": "chemist", "brand": "dm"},
            },
            {
                "type": "node",
                "id": 8,
                "lat": 47.37,
                "lon": 8.54,
                "tags": {"shop": "supermarket", "brand": "Migros"},
            },
        ]
    }
    kinds = {m["chain"]: m["kind"] for m in markets.parse_markets(payload, 47.37, 8.54)}
    assert kinds == {"dm": "drugstore", "migros": "supermarket"}


def test_map_search_leaves_out_distances_and_marks_truncation(tmp_path, monkeypatch):
    many = {
        "elements": [
            {
                "type": "node",
                "id": i,
                "lat": 47.0 + i / 10000,
                "lon": 8.0,
                "tags": {"brand": "Coop"},
            }
            for i in range(markets.MAX_MARKETS + 5)
        ]
    }
    seen = {}

    def fake_fetch(query, _endpoints, attempt_s):
        seen["query"], seen["attempt_s"] = query, attempt_s
        return many

    monkeypatch.setattr(markets, "fetch", fake_fetch)
    out = tmp_path / "markets.json"
    args = ["--lat", "47", "--lon", "8", "--radius", "25000", "--origin", "map", "--out", str(out)]

    assert markets.main(args) == 0

    data = json.loads(out.read_text(encoding="utf-8"))
    assert data["origin"] == "map"
    assert data["truncated"] is True
    assert len(data["markets"]) == markets.MAX_MARKETS
    assert all(m["distanceM"] is None for m in data["markets"])
    assert "[timeout:45]" in seen["query"]
    assert seen["attempt_s"] == 50


def test_location_search_keeps_distances(tmp_path, monkeypatch):
    monkeypatch.setattr(markets, "fetch", lambda _q, _e, **_k: PAYLOAD)
    out = tmp_path / "markets.json"

    assert markets.main(["--lat", "47.37", "--lon", "8.54", "--out", str(out)]) == 0

    data = json.loads(out.read_text(encoding="utf-8"))
    assert data["origin"] == "location"
    assert data["truncated"] is False
    assert all(isinstance(m["distanceM"], int) for m in data["markets"])
    assert "[timeout:25]" in markets.build_query(47.37, 8.54, 3000)
