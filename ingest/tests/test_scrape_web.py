"""Tests for scrape_web.py: URL rules, stable IDs and schema.org scraping (no network)."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

import pytest

import daolicious_ingest.recipe_images as ir
import daolicious_ingest.scrape_web as sw
from daolicious_ingest.import_recipes import error_code, is_refreshable_url
from daolicious_ingest.scrape_chefkoch import RobotsBlockedError
from daolicious_ingest.scrape_web import (
    RecipeNotFoundError,
    UnsafeUrlError,
    canonical_url,
    ensure_public_host,
    is_social_url,
    recipe_id_for_url,
    scrape_web_recipe,
    validate_recipe_url,
)

URL = "https://www.example.com/rezept/linsensuppe/"


class FakeScraper:
    def __init__(self, **values: Any) -> None:
        self._values = values

    def __getattr__(self, name: str) -> Any:
        if name.startswith("_") or name not in self._values:
            raise AttributeError(name)
        value = self._values[name]
        if isinstance(value, Exception):

            def fail() -> Any:
                raise value

            return fail
        return lambda: value


def _scrape(scraper: Any, url: str = URL) -> dict[str, Any]:
    return scrape_web_recipe(
        url,
        fetch=lambda _u: "<html></html>",
        robots_allows=lambda _u: True,
        parse=lambda _h, _u: scraper,
    )


class TestValidateRecipeUrl:
    @pytest.mark.parametrize(
        "url",
        [
            "https://www.example.com/rezept",
            "http://blog.example.org/2024/05/suppe",
            "https://www.chefkoch.de/rezepte/123/x.html",
        ],
    )
    def test_accepts_public_web_urls(self, url: str) -> None:
        assert validate_recipe_url(f"  {url} ") == url

    @pytest.mark.parametrize(
        "url",
        [
            "",
            "javascript:alert(1)",
            "file:///etc/passwd",
            "ftp://example.com/x",
            "https://localhost/x",
            "https://user:pw@example.com/x",
            "https://example.com:8080/x",
            "http://127.0.0.1/x",
            "http://10.0.0.5/x",
            "http://[::1]/x",
            "http://169.254.169.254/latest/meta-data",
        ],
    )
    def test_rejects_unsafe_urls(self, url: str) -> None:
        with pytest.raises(UnsafeUrlError):
            validate_recipe_url(url)

    def test_private_resolution_is_rejected(self) -> None:
        with pytest.raises(UnsafeUrlError):
            ensure_public_host("https://intern.example.com/x", resolve=lambda _h: ["10.1.2.3"])

    def test_public_resolution_passes(self) -> None:
        ensure_public_host("https://example.com/x", resolve=lambda _h: ["93.184.216.34"])


class TestIds:
    def test_chefkoch_keeps_its_id(self) -> None:
        url = "https://www.chefkoch.de/rezepte/4432551781096876/Marmelade.html"
        assert recipe_id_for_url(url) == "chefkoch-4432551781096876"

    def test_other_sites_get_stable_web_id(self) -> None:
        a = recipe_id_for_url("https://www.example.com/rezept/suppe/?utm_source=x#steps")
        b = recipe_id_for_url("https://example.com/rezept/suppe")
        assert a == b
        assert a.startswith("web-")
        assert len(a) == len("web-") + 16

    def test_different_pages_differ(self) -> None:
        assert recipe_id_for_url("https://example.com/a") != recipe_id_for_url(
            "https://example.com/b"
        )

    def test_canonical_url_keeps_meaningful_query(self) -> None:
        assert canonical_url("https://Example.com/r?id=5&fbclid=x") == "https://example.com/r?id=5"

    def test_shared_fixture_matches(self) -> None:
        # The C# WebRecipeId reads the same file; the Verdict API relies on both agreeing.
        fixture = Path(__file__).parent / "fixtures" / "web_recipe_ids.json"
        for case in json.loads(fixture.read_text(encoding="utf-8"))["cases"]:
            assert canonical_url(case["url"].strip()) == case["canonical"], case["url"]
            assert recipe_id_for_url(case["url"]) == case["id"], case["url"]

    def test_social_hosts(self) -> None:
        assert is_social_url("https://www.instagram.com/p/abc/")
        assert is_social_url("https://vm.tiktok.com/ZM123/")
        assert not is_social_url(URL)


class TestScrapeWebRecipe:
    def test_reads_schema_org_fields(self) -> None:
        raw = _scrape(
            FakeScraper(
                title=" Linsensuppe ",
                ingredients=["200 g Linsen", " ", "1 Karotte"],
                instructions_list=["Zubereitung", "Linsen kochen.", ""],
                image="https://img.example.com/a.jpg",
                prep_time=15,
                cook_time=30,
                total_time=45,
            )
        )
        assert raw["title"] == "Linsensuppe"
        assert raw["ingredients"] == ["200 g Linsen", "1 Karotte"]
        assert raw["instructions"] == ["Linsen kochen."]
        assert raw["image_url"] == "https://img.example.com/a.jpg"
        assert (raw["prep_time_minutes"], raw["cook_time_minutes"]) == (15, 30)
        assert raw["total_time_minutes"] == 45
        assert raw["source_url"] == URL

    def test_missing_optional_fields_degrade_to_none(self) -> None:
        raw = _scrape(
            FakeScraper(
                title="Suppe",
                ingredients=["Wasser"],
                image=ValueError("no image"),
                total_time=ValueError("no time"),
            )
        )
        assert raw["image_url"] is None
        assert raw["total_time_minutes"] is None
        assert raw["instructions"] == []

    def test_page_without_recipe_raises(self) -> None:
        def parse(_h: str, _u: str) -> Any:
            raise ValueError("no schema")

        with pytest.raises(RecipeNotFoundError):
            scrape_web_recipe(URL, fetch=lambda _u: "", robots_allows=lambda _u: True, parse=parse)

    def test_recipe_without_ingredients_raises(self) -> None:
        with pytest.raises(RecipeNotFoundError):
            _scrape(FakeScraper(title="Nur Text", ingredients=[]))

    def test_robots_txt_is_respected(self) -> None:
        with pytest.raises(RobotsBlockedError):
            scrape_web_recipe(URL, robots_allows=lambda _u: False, fetch=lambda _u: "")


class TestImportHelpers:
    def test_error_codes(self) -> None:
        assert error_code(RobotsBlockedError("x")) == "robots"
        assert error_code(RecipeNotFoundError("x")) == "no_recipe"
        assert error_code(UnsafeUrlError("x")) == "invalid_url"
        assert error_code(TimeoutError("x")) == "unreachable"
        assert error_code(RuntimeError("x")) == "failed"

    def test_refreshable_urls(self) -> None:
        assert is_refreshable_url(URL)
        assert is_refreshable_url("https://www.chefkoch.de/rezepte/1/x.html")
        assert not is_refreshable_url("manual")
        assert not is_refreshable_url("https://www.tiktok.com/@a/video/1")


JSON_LD_PAGE = """<html><head><title>x</title>
<script type="application/ld+json">
{"@context": "https://schema.org", "@type": "Recipe", "name": "Linsensuppe",
 "image": "https://img.example.com/suppe.jpg",
 "recipeIngredient": ["200 g rote Linsen", "1 Zwiebel", "1 l Gemüsebrühe"],
 "recipeInstructions": [{"@type": "HowToStep", "text": "Zwiebel andünsten."},
                        {"@type": "HowToStep", "text": "Linsen und Brühe dazu, 20 Min. kochen."}],
 "prepTime": "PT10M", "cookTime": "PT20M", "totalTime": "PT30M"}
</script></head><body></body></html>"""


def test_real_parser_reads_json_ld_of_an_unsupported_site() -> None:
    raw = scrape_web_recipe(
        "https://kochblog.example.net/linsensuppe",
        fetch=lambda _u: JSON_LD_PAGE,
        robots_allows=lambda _u: True,
    )
    assert raw["title"] == "Linsensuppe"
    assert raw["ingredients"] == ["200 g rote Linsen", "1 Zwiebel", "1 l Gemüsebrühe"]
    assert raw["instructions"] == ["Zwiebel andünsten.", "Linsen und Brühe dazu, 20 Min. kochen."]
    assert raw["total_time_minutes"] == 30
    assert raw["image_url"] == "https://img.example.com/suppe.jpg"


def test_real_parser_page_without_recipe() -> None:
    with pytest.raises(RecipeNotFoundError):
        scrape_web_recipe(
            "https://kochblog.example.net/about",
            fetch=lambda _u: "<html><body>Hallo</body></html>",
            robots_allows=lambda _u: True,
        )


class TestSafeFetching:
    @pytest.mark.parametrize(
        "address",
        ["10.0.0.1", "100.64.0.1", "127.0.0.1", "169.254.169.254", "fdaa::3", "::ffff:10.0.0.1",
         "192.0.2.10", "fe80::1%eth0", "0.0.0.0"],
    )  # fmt: skip
    def test_non_global_addresses_are_blocked(self, address: str) -> None:
        with pytest.raises(UnsafeUrlError):
            ensure_public_host("https://example.com/x", resolve=lambda _h: [address])

    def test_one_private_address_among_public_blocks(self) -> None:
        with pytest.raises(UnsafeUrlError):
            ensure_public_host("https://example.com/x", resolve=lambda _h: ["8.8.8.8", "10.0.0.1"])

    def test_the_connection_goes_to_the_address_that_was_checked(
        self, monkeypatch: pytest.MonkeyPatch
    ) -> None:
        answers = iter([["93.184.216.34"], ["93.184.216.35"]])
        asked: list[tuple[str, int]] = []

        def refuse(address: tuple[str, int], *_: Any) -> None:
            asked.append(address)
            raise OSError("no network in tests")

        monkeypatch.setattr(sw, "_resolve", lambda _h: next(answers))
        monkeypatch.setattr(sw.urllib.request, "getproxies", dict)
        monkeypatch.setattr(sw.socket, "create_connection", refuse)
        with pytest.raises(OSError, match="no network"):
            sw.fetch_bytes("https://example.com/x", 10)
        assert asked == [("93.184.216.35", 443)]

    @pytest.mark.parametrize("scheme", ["http", "https"])
    def test_a_name_that_changes_before_the_connection_is_refused(
        self, monkeypatch: pytest.MonkeyPatch, scheme: str
    ) -> None:
        answers = iter([["93.184.216.34"], ["10.0.0.1"]])
        monkeypatch.setattr(sw, "_resolve", lambda _h: next(answers))
        monkeypatch.setattr(sw.urllib.request, "getproxies", dict)
        with pytest.raises(UnsafeUrlError):
            sw.fetch_bytes(f"{scheme}://example.com/x", 10)

    def test_image_download_uses_the_safe_fetch(self, monkeypatch: pytest.MonkeyPatch) -> None:
        seen: list[tuple[str, int]] = []

        def fake_fetch(url: str, max_bytes: int, accept: str = "*/*") -> tuple[bytes, None]:
            seen.append((url, max_bytes))
            return b"img", None

        monkeypatch.setattr(ir, "fetch_bytes", fake_fetch)
        assert ir._default_image_fetch("https://img.example.com/a.jpg") == b"img"
        assert seen == [("https://img.example.com/a.jpg", 10 * 1024 * 1024)]

    def test_image_download_refuses_private_hosts(self) -> None:
        with pytest.raises(UnsafeUrlError):
            ir._default_image_fetch("http://169.254.169.254/latest/meta-data")

    def test_robots_is_read_over_the_safe_fetch(self, monkeypatch: pytest.MonkeyPatch) -> None:
        calls: list[str] = []

        def fake_fetch(url: str, max_bytes: int, accept: str = "*/*") -> tuple[bytes, None]:
            calls.append(url)
            return b"User-agent: *\nDisallow: /privat/\n", None

        monkeypatch.setattr(sw, "fetch_bytes", fake_fetch)
        assert sw._robots_allows("https://example.com/rezept")
        assert not sw._robots_allows("https://example.com/privat/x")
        assert calls[0] == "https://example.com/robots.txt"

    def test_robots_unreachable_means_allowed(self, monkeypatch: pytest.MonkeyPatch) -> None:
        def boom(url: str, max_bytes: int, accept: str = "*/*") -> tuple[bytes, None]:
            raise UnsafeUrlError("private")

        monkeypatch.setattr(sw, "fetch_bytes", boom)
        assert sw._robots_allows("https://example.com/rezept")


class _LangScraper:
    def __init__(self, schema: dict[str, Any] | None, lang: str | None) -> None:
        self.schema = type("S", (), {"data": schema})()
        self._lang = lang

    def language(self) -> str | None:
        if self._lang is None:
            raise ValueError("no lang")
        return self._lang


@pytest.mark.parametrize(
    ("schema", "lang", "expected"),
    [
        ({"inLanguage": "de-DE"}, "en-US", "de-DE"),  # theme default lang, recipe says German
        ({"inLanguage": ["de-DE"]}, "en-US", "de-DE"),
        ({"inLanguage": {"@type": "Language", "name": "German"}}, "en-US", "German"),
        ({}, "en-US", "en-US"),
        (None, None, None),
    ],
)
def test_page_language_prefers_the_recipe_schema(
    schema: dict[str, Any] | None, lang: str | None, expected: str | None
) -> None:
    assert sw.page_language(_LangScraper(schema, lang)) == expected
