"""Tests for sighi_extract.py.

Written FIRST (TDD). All tests here were red before the implementation module existed.

The sighi_extract module loads and validates a pre-built sighi-cache.json file.
It does NOT make live LLM calls — those happen offline once and produce the cache.
Tests use the sample fixture at tests/fixtures/sighi_cache_sample.json.
"""

import json
import pathlib

import pytest

from daolicious_ingest.sighi_extract import SighiCacheError, SighiEntry, load_sighi_cache

FIXTURES_DIR = pathlib.Path(__file__).parent / "fixtures"
SAMPLE_CACHE = FIXTURES_DIR / "sighi_cache_sample.json"

VALID_MECHANISMS = {
    "HighHistamineContent",
    "OtherBiogenicAmines",
    "HistamineLiberator",
    "DaoInhibitor",
    "GutPermeability",
}

VALID_CLASSES = {"Avoid", "Uncertain", "WellTolerated"}


class TestLoadSighiCacheHappyPath:
    """load_sighi_cache returns a list of SighiEntry objects from valid JSON."""

    def test_returns_list(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        assert isinstance(entries, list)
        assert len(entries) > 0

    def test_all_entries_are_sighi_entry(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        for e in entries:
            assert isinstance(e, SighiEntry)

    def test_tomato_entry_present(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        names = [e.canonical_name for e in entries]
        assert "tomate" in names

    def test_tomato_class_avoid(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        tomate = next(e for e in entries if e.canonical_name == "tomate")
        assert tomate.tolerance_class == "Avoid"

    def test_tomato_mechanisms(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        tomate = next(e for e in entries if e.canonical_name == "tomate")
        assert "HighHistamineContent" in tomate.mechanisms
        assert "HistamineLiberator" in tomate.mechanisms

    def test_pollock_freshness_dependent(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        seelachs = next(e for e in entries if e.canonical_name == "seelachs")
        assert seelachs.freshness_dependent is True

    def test_pollock_well_tolerated(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        seelachs = next(e for e in entries if e.canonical_name == "seelachs")
        assert seelachs.tolerance_class == "WellTolerated"

    def test_salami_avoid(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        salami = next(e for e in entries if e.canonical_name == "salami")
        assert salami.tolerance_class == "Avoid"

    def test_all_classes_valid(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        for e in entries:
            assert e.tolerance_class in VALID_CLASSES, (
                f"Unexpected class '{e.tolerance_class}' for {e.canonical_name}"
            )

    def test_all_mechanisms_valid(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        for e in entries:
            for m in e.mechanisms:
                assert m in VALID_MECHANISMS, f"Unknown mechanism '{m}' for {e.canonical_name}"

    def test_canonical_name_lowercase(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        for e in entries:
            assert e.canonical_name == e.canonical_name.lower(), (
                f"canonical_name '{e.canonical_name}' should be lowercase"
            )

    def test_freshness_dependent_is_bool(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        for e in entries:
            assert isinstance(e.freshness_dependent, bool)


class TestSighiEntryFields:
    """SighiEntry exposes the expected fields."""

    def test_all_fields_present(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        e = entries[0]
        assert hasattr(e, "name")
        assert hasattr(e, "canonical_name")
        assert hasattr(e, "category")
        assert hasattr(e, "tolerance_class")
        assert hasattr(e, "mechanisms")
        assert hasattr(e, "freshness_dependent")

    def test_mechanisms_is_list(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        for e in entries:
            assert isinstance(e.mechanisms, list)


class TestLoadSighiCacheErrorHandling:
    """load_sighi_cache raises SighiCacheError on bad input."""

    def test_missing_file_raises(self, tmp_path):
        missing = tmp_path / "does_not_exist.json"
        with pytest.raises(SighiCacheError, match="not found"):
            load_sighi_cache(missing)

    def test_invalid_json_raises(self, tmp_path):
        bad_json = tmp_path / "bad.json"
        bad_json.write_text("this is not json")
        with pytest.raises(SighiCacheError, match="JSON"):
            load_sighi_cache(bad_json)

    def test_not_a_list_raises(self, tmp_path):
        not_a_list = tmp_path / "object.json"
        not_a_list.write_text(json.dumps({"name": "Tomate"}))
        with pytest.raises(SighiCacheError, match="list"):
            load_sighi_cache(not_a_list)

    def test_missing_required_field_raises(self, tmp_path):
        incomplete = tmp_path / "incomplete.json"
        incomplete.write_text(json.dumps([{"name": "Tomate"}]))  # missing other fields
        with pytest.raises(SighiCacheError, match="missing"):
            load_sighi_cache(incomplete)

    def test_invalid_class_raises(self, tmp_path):
        bad_class = tmp_path / "bad_class.json"
        entry = {
            "name": "Tomate",
            "canonical_name": "tomate",
            "category": "Gemüse",
            "class": "INVALID_CLASS",
            "mechanisms": [],
            "freshness_dependent": False,
        }
        bad_class.write_text(json.dumps([entry]))
        with pytest.raises(SighiCacheError, match="class"):
            load_sighi_cache(bad_class)

    def test_invalid_mechanism_raises(self, tmp_path):
        bad_mech = tmp_path / "bad_mech.json"
        entry = {
            "name": "Tomate",
            "canonical_name": "tomate",
            "category": "Gemüse",
            "class": "Avoid",
            "mechanisms": ["UnknownMechanism"],
            "freshness_dependent": False,
        }
        bad_mech.write_text(json.dumps([entry]))
        with pytest.raises(SighiCacheError, match="mechanism"):
            load_sighi_cache(bad_mech)


class TestLoadSighiCachePathTypes:
    """load_sighi_cache accepts both str and pathlib.Path."""

    def test_accepts_path_object(self):
        entries = load_sighi_cache(SAMPLE_CACHE)
        assert len(entries) > 0

    def test_accepts_string_path(self):
        entries = load_sighi_cache(str(SAMPLE_CACHE))
        assert len(entries) > 0
