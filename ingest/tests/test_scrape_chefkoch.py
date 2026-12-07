"""Tests for scrape_chefkoch.py.

Written first (TDD). All tests here were red before the implementation module existed.

IMPORTANT: No real network calls are made in any test.
The ChefkochScraper accepts an injectable scraper factory so tests can
inject a mock that returns pre-built data from our fixture.
"""

import pathlib
from unittest.mock import MagicMock

import pytest
from bs4 import BeautifulSoup

from daolicious_ingest.scrape_chefkoch import (
    ChefkochScraper,
    RobotsBlockedError,
    extract_preparation_times,
    normalise_instruction_steps,
    parse_duration_minutes,
    scrape_recipe,
    strip_author_suffix,
)


class TestNormaliseInstructionSteps:
    """normalise_instruction_steps trims, drops empties, removes leading heading."""

    def test_strips_leading_heading_line(self) -> None:
        steps = ["Zubereitung", "Wasser erhitzen.", "Erdbeeren pürieren."]
        assert normalise_instruction_steps(steps) == [
            "Wasser erhitzen.",
            "Erdbeeren pürieren.",
        ]

    def test_strips_heading_with_trailing_colon_case_insensitive(self) -> None:
        assert normalise_instruction_steps(["ANLEITUNG:", "Schritt eins."]) == ["Schritt eins."]

    def test_keeps_real_first_step(self) -> None:
        steps = ["Wasser erhitzen.", "Erdbeeren pürieren."]
        assert normalise_instruction_steps(steps) == steps

    def test_drops_empty_and_whitespace_steps(self) -> None:
        assert normalise_instruction_steps(["  ", "Schritt.", ""]) == ["Schritt."]

    def test_empty_list_returns_empty(self) -> None:
        assert normalise_instruction_steps([]) == []


class TestStripAuthorSuffix:
    """strip_author_suffix removes the ' von <author>' that Chefkoch appends."""

    def test_strips_trailing_author(self) -> None:
        assert (
            strip_author_suffix("Erdbeer-Marmelade von koch_beispiel_1", "koch_beispiel_1")
            == "Erdbeer-Marmelade"
        )

    def test_keeps_title_when_author_absent(self) -> None:
        assert strip_author_suffix("Schokoladenkuchen à la Italia", None) == (
            "Schokoladenkuchen à la Italia"
        )

    def test_keeps_word_von_inside_title(self) -> None:
        # "von" belongs to the recipe name, not the author suffix.
        assert strip_author_suffix("Rouladen von der Oma", "kofuma") == "Rouladen von der Oma"

    def test_only_strips_the_author_suffix_not_other_von(self) -> None:
        assert (
            strip_author_suffix("Hähnchen von Hand gerollt von kofuma", "kofuma")
            == "Hähnchen von Hand gerollt"
        )

    def test_empty_author_string_keeps_title(self) -> None:
        assert strip_author_suffix("Pasta von chefkoch", "") == "Pasta von chefkoch"


FIXTURES_DIR = pathlib.Path(__file__).parent / "fixtures"
FIXTURE_URL = "https://www.chefkoch.de/rezepte/123456/Shakshuka.html"

SHAKSHUKA_INGREDIENTS = [
    "800 g Tomaten",
    "2 Zwiebeln",
    "3 Knoblauchzehen",
    "4 Eier",
    "2 EL Olivenöl",
    "1 TL Kreuzkümmel",
    "1 Prise Petersilie",
]

SHAKSHUKA_STEPS = [
    "Tomaten würfeln, Zwiebeln und Knoblauch fein hacken.",
    "Olivenöl in einer Pfanne erhitzen. Zwiebeln und Knoblauch darin anschwitzen.",
    "Tomaten und Kreuzkümmel hinzufügen. 15 Minuten köcheln lassen.",
    "Mulden in die Tomatensauce drücken und Eier hineinschlagen. Stocken lassen.",
    "Mit Petersilie garnieren.",
]


def _make_mock_scraper_class(title, ingredients, instructions, author=None):
    """Build a fake scraper class whose instances behave like recipe-scrapers objects."""
    mock_instance = MagicMock()
    mock_instance.title.return_value = title
    mock_instance.ingredients.return_value = ingredients
    mock_instance.instructions_list.return_value = instructions
    mock_instance.author.return_value = author

    mock_class = MagicMock(return_value=mock_instance)
    return mock_class


def _make_permissive_robots():
    """Return a robots-parser mock that always allows fetching."""
    rp = MagicMock()
    rp.can_fetch.return_value = True
    return rp


# --- ChefkochScraper tests --------------------------------------------------


class TestChefkochScraperHappyPath:
    """scrape_recipe returns the normalised dict when robots allows."""

    def test_returns_dict_with_required_keys(self):
        mock_class = _make_mock_scraper_class("Shakshuka", SHAKSHUKA_INGREDIENTS, SHAKSHUKA_STEPS)
        scraper = ChefkochScraper(
            scraper_class=mock_class,
            robots_parser=_make_permissive_robots(),
            rate_limit_seconds=0,
        )
        result = scraper.scrape(FIXTURE_URL)
        assert set(result.keys()) >= {"title", "source_url", "ingredients", "instructions"}

    def test_title_correct(self):
        mock_class = _make_mock_scraper_class("Shakshuka", SHAKSHUKA_INGREDIENTS, SHAKSHUKA_STEPS)
        scraper = ChefkochScraper(
            scraper_class=mock_class,
            robots_parser=_make_permissive_robots(),
            rate_limit_seconds=0,
        )
        result = scraper.scrape(FIXTURE_URL)
        assert result["title"] == "Shakshuka"

    def test_title_strips_chefkoch_author_suffix(self):
        mock_class = _make_mock_scraper_class(
            "Shakshuka von koch_beispiel_1",
            SHAKSHUKA_INGREDIENTS,
            SHAKSHUKA_STEPS,
            author="koch_beispiel_1",
        )
        scraper = ChefkochScraper(
            scraper_class=mock_class,
            robots_parser=_make_permissive_robots(),
            rate_limit_seconds=0,
        )
        result = scraper.scrape(FIXTURE_URL)
        assert result["title"] == "Shakshuka"

    def test_source_url_preserved(self):
        mock_class = _make_mock_scraper_class("Shakshuka", SHAKSHUKA_INGREDIENTS, SHAKSHUKA_STEPS)
        scraper = ChefkochScraper(
            scraper_class=mock_class,
            robots_parser=_make_permissive_robots(),
            rate_limit_seconds=0,
        )
        result = scraper.scrape(FIXTURE_URL)
        assert result["source_url"] == FIXTURE_URL

    def test_ingredients_list(self):
        mock_class = _make_mock_scraper_class("Shakshuka", SHAKSHUKA_INGREDIENTS, SHAKSHUKA_STEPS)
        scraper = ChefkochScraper(
            scraper_class=mock_class,
            robots_parser=_make_permissive_robots(),
            rate_limit_seconds=0,
        )
        result = scraper.scrape(FIXTURE_URL)
        assert isinstance(result["ingredients"], list)
        assert len(result["ingredients"]) == len(SHAKSHUKA_INGREDIENTS)

    def test_instructions_list(self):
        mock_class = _make_mock_scraper_class("Shakshuka", SHAKSHUKA_INGREDIENTS, SHAKSHUKA_STEPS)
        scraper = ChefkochScraper(
            scraper_class=mock_class,
            robots_parser=_make_permissive_robots(),
            rate_limit_seconds=0,
        )
        result = scraper.scrape(FIXTURE_URL)
        assert isinstance(result["instructions"], list)
        assert len(result["instructions"]) == len(SHAKSHUKA_STEPS)

    def test_ingredients_are_strings(self):
        mock_class = _make_mock_scraper_class("Shakshuka", SHAKSHUKA_INGREDIENTS, SHAKSHUKA_STEPS)
        scraper = ChefkochScraper(
            scraper_class=mock_class,
            robots_parser=_make_permissive_robots(),
            rate_limit_seconds=0,
        )
        result = scraper.scrape(FIXTURE_URL)
        for ing in result["ingredients"]:
            assert isinstance(ing, str)


class TestChefkochScraperRobots:
    """Robots.txt enforcement."""

    def test_raises_robots_blocked_when_disallowed(self):
        blocking_robots = MagicMock()
        blocking_robots.can_fetch.return_value = False

        mock_class = _make_mock_scraper_class("Shakshuka", SHAKSHUKA_INGREDIENTS, SHAKSHUKA_STEPS)
        scraper = ChefkochScraper(
            scraper_class=mock_class,
            robots_parser=blocking_robots,
            rate_limit_seconds=0,
        )
        with pytest.raises(RobotsBlockedError):
            scraper.scrape(FIXTURE_URL)

    def test_robots_can_fetch_called_with_url(self):
        permissive = _make_permissive_robots()
        mock_class = _make_mock_scraper_class("Shakshuka", SHAKSHUKA_INGREDIENTS, SHAKSHUKA_STEPS)
        scraper = ChefkochScraper(
            scraper_class=mock_class,
            robots_parser=permissive,
            rate_limit_seconds=0,
        )
        scraper.scrape(FIXTURE_URL)
        permissive.can_fetch.assert_called_once()


class TestScrapeRecipeModuleLevelFunction:
    """Module-level scrape_recipe() convenience function."""

    def test_scrape_recipe_returns_dict(self):
        """scrape_recipe is a convenience wrapper; test it with a mocked scraper."""
        mock_class = _make_mock_scraper_class("Shakshuka", SHAKSHUKA_INGREDIENTS, SHAKSHUKA_STEPS)
        result = scrape_recipe(
            FIXTURE_URL,
            scraper_class=mock_class,
            robots_parser=_make_permissive_robots(),
            rate_limit_seconds=0,
        )
        assert result["title"] == "Shakshuka"
        assert len(result["ingredients"]) == 7


class TestUserAgent:
    """The scraper should use a non-default tool-character user agent."""

    def test_scraper_has_user_agent_attribute(self):
        scraper = ChefkochScraper(
            scraper_class=MagicMock(),
            robots_parser=_make_permissive_robots(),
            rate_limit_seconds=0,
        )
        assert hasattr(scraper, "user_agent")
        ua = scraper.user_agent
        assert isinstance(ua, str)
        assert len(ua) > 0

    def test_user_agent_mentions_daolicious(self):
        scraper = ChefkochScraper(
            scraper_class=MagicMock(),
            robots_parser=_make_permissive_robots(),
            rate_limit_seconds=0,
        )
        assert "daolicious" in scraper.user_agent.lower()


class TestRateLimitAttribute:
    """The scraper exposes rate_limit_seconds."""

    def test_default_rate_limit_at_least_2s(self):
        scraper = ChefkochScraper(
            scraper_class=MagicMock(),
            robots_parser=_make_permissive_robots(),
        )
        assert scraper.rate_limit_seconds >= 2.0

    def test_custom_rate_limit_stored(self):
        scraper = ChefkochScraper(
            scraper_class=MagicMock(),
            robots_parser=_make_permissive_robots(),
            rate_limit_seconds=5,
        )
        assert scraper.rate_limit_seconds == 5


class TestScrapeImage:
    """scrape() exposes the recipe's main image URL via scraper.image()."""

    def test_image_url_extracted(self):
        mock_class = _make_mock_scraper_class("Shakshuka", SHAKSHUKA_INGREDIENTS, SHAKSHUKA_STEPS)
        mock_class.return_value.image.return_value = (
            "https://img.chefkoch-cdn.de/rezepte/123/bilder/x/crop-960x540/foo.jpg"
        )
        result = ChefkochScraper(
            scraper_class=mock_class,
            robots_parser=_make_permissive_robots(),
            rate_limit_seconds=0,
        ).scrape(FIXTURE_URL)
        assert result["image_url"] == (
            "https://img.chefkoch-cdn.de/rezepte/123/bilder/x/crop-960x540/foo.jpg"
        )

    def test_image_url_none_when_unavailable(self):
        # Default mock returns a MagicMock from image(), which is not a str -> None.
        mock_class = _make_mock_scraper_class("Shakshuka", SHAKSHUKA_INGREDIENTS, SHAKSHUKA_STEPS)
        mock_class.return_value.image.return_value = None
        result = ChefkochScraper(
            scraper_class=mock_class,
            robots_parser=_make_permissive_robots(),
            rate_limit_seconds=0,
        ).scrape(FIXTURE_URL)
        assert result["image_url"] is None


class TestParseDurationMinutes:
    """parse_duration_minutes turns Chefkoch duration labels into minutes."""

    def test_minutes_only(self):
        assert parse_duration_minutes("20 Min.") == 20

    def test_hours_only(self):
        assert parse_duration_minutes("1 Std.") == 60

    def test_hours_and_minutes(self):
        assert parse_duration_minutes("9 Std. 10 Min.") == 550

    def test_empty_returns_none(self):
        assert parse_duration_minutes("") is None

    def test_none_returns_none(self):
        assert parse_duration_minutes(None) is None

    def test_unparseable_returns_none(self):
        assert parse_duration_minutes("k. A.") is None


class TestExtractPreparationTimes:
    """extract_preparation_times reads the four times from the HTML block.

    Regression guard: the JSON-LD totalTime omits the Ruhezeit, so these values
    must come from the .ds-preparation-times block, not from recipe-scrapers.
    """

    @staticmethod
    def _soup_from_fixture():
        html = (FIXTURES_DIR / "chefkoch_preparation_times.html").read_text(encoding="utf-8")
        return BeautifulSoup(html, "html.parser")

    def test_extracts_all_four_times(self):
        times = extract_preparation_times(self._soup_from_fixture())
        assert times == {
            "prep_time_minutes": 20,
            "cook_time_minutes": 50,
            "rest_time_minutes": 480,
            "total_time_minutes": 550,  # 9 Std. 10 Min., incl. the 8 h Ruhezeit
        }

    def test_total_includes_resting_time(self):
        times = extract_preparation_times(self._soup_from_fixture())
        # The whole point: total != prep + cook; the Ruhezeit must be counted.
        assert times["total_time_minutes"] == (
            times["prep_time_minutes"] + times["cook_time_minutes"] + times["rest_time_minutes"]
        )

    def test_none_soup_returns_all_none(self):
        assert extract_preparation_times(None) == {
            "prep_time_minutes": None,
            "cook_time_minutes": None,
            "rest_time_minutes": None,
            "total_time_minutes": None,
        }

    def test_mock_soup_degrades_to_all_none(self):
        # A non-BeautifulSoup object (e.g. a test mock) must not raise.
        assert extract_preparation_times(MagicMock()) == {
            "prep_time_minutes": None,
            "cook_time_minutes": None,
            "rest_time_minutes": None,
            "total_time_minutes": None,
        }

    def test_block_without_times_returns_all_none(self):
        soup = BeautifulSoup("<div>no time block</div>", "html.parser")
        assert all(v is None for v in extract_preparation_times(soup).values())
