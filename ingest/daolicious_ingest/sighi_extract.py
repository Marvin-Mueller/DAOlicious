"""sighi_extract.py — Load and validate the SIGHI ingredient cache.

This module is a THIN WRAPPER around a pre-built JSON cache file.
It does NOT make live LLM calls. The cache was extracted once from the SIGHI
Merkblatt PDF (4 pages) using an LLM (Claude), and the result is stored in
data/sighi-cache.json. This module only loads and validates that file.

Re-extraction is triggered manually when the PDF changes (hash comparison),
not from this module. See docs/archive/iteration-1.md §6 step 1 for details.

Schema of each entry in the JSON array:
    {
      "name": str,               # Display name (e.g. "Tomate")
      "canonical_name": str,     # Lowercase key for lookups (e.g. "tomate")
      "category": str,           # SIGHI category (e.g. "Gemüse")
      "class": str,              # "Avoid" | "Uncertain" | "WellTolerated"
      "mechanisms": [str],       # subset of VALID_MECHANISMS
      "freshness_dependent": bool
    }

License note: The SIGHI list is NOT public domain. The cache is for private use
only. Clarify license before any public release (see CLAUDE.md).
"""

from __future__ import annotations

import json
import pathlib
from dataclasses import dataclass, field

# ─── Constants ───────────────────────────────────────────────────────────────

VALID_CLASSES = frozenset({"Avoid", "Uncertain", "WellTolerated"})

VALID_MECHANISMS = frozenset(
    {
        "HighHistamineContent",
        "OtherBiogenicAmines",
        "HistamineLiberator",
        "DaoInhibitor",
        "GutPermeability",
    }
)

_REQUIRED_FIELDS = frozenset(
    {
        "name",
        "canonical_name",
        "category",
        "class",
        "mechanisms",
        "freshness_dependent",
    }
)


# ─── Domain types ─────────────────────────────────────────────────────────────


@dataclass(frozen=True)
class SighiEntry:
    """One ingredient row from the SIGHI cache.

    Attributes
    ----------
    name:               Original display name from the PDF (e.g. "Tomate").
    canonical_name:     Lowercase lookup key (e.g. "tomate").
    category:           SIGHI category string (e.g. "Gemüse", "Fleisch").
    tolerance_class:    One of "Avoid", "Uncertain", "WellTolerated".
    mechanisms:         List of mechanism flags (subset of VALID_MECHANISMS).
    freshness_dependent: True if tolerability depends on freshness/ripeness.
    """

    name: str
    canonical_name: str
    category: str
    tolerance_class: str
    mechanisms: list[str] = field(default_factory=list)
    freshness_dependent: bool = False


class SighiCacheError(Exception):
    """Raised when the SIGHI cache file cannot be loaded or fails validation."""


# ─── Public API ───────────────────────────────────────────────────────────────


def load_sighi_cache(path: str | pathlib.Path) -> list[SighiEntry]:
    """Load and validate the SIGHI cache JSON file.

    Parameters
    ----------
    path:
        Path to ``sighi-cache.json`` (accepts both ``str`` and ``pathlib.Path``).

    Returns
    -------
    list[SighiEntry]
        Validated list of SIGHI entries ready for lookup.

    Raises
    ------
    SighiCacheError
        If the file is not found, cannot be parsed, or fails schema validation.
    """
    p = pathlib.Path(path)

    if not p.exists():
        raise SighiCacheError(f"SIGHI cache file not found: {p}")

    try:
        raw = p.read_text(encoding="utf-8")
    except OSError as exc:
        raise SighiCacheError(f"Cannot read SIGHI cache file: {exc}") from exc

    try:
        data = json.loads(raw)
    except json.JSONDecodeError as exc:
        raise SighiCacheError(f"SIGHI cache contains invalid JSON ({exc})") from exc

    if not isinstance(data, list):
        raise SighiCacheError(f"SIGHI cache must be a JSON list, got {type(data).__name__}")

    entries: list[SighiEntry] = []
    for i, item in enumerate(data):
        if not isinstance(item, dict):
            raise SighiCacheError(f"Entry {i} is not a JSON object: {item!r}")

        missing = _REQUIRED_FIELDS - item.keys()
        if missing:
            raise SighiCacheError(
                f"Entry {i} ({item.get('name', '?')!r}) missing required fields: {sorted(missing)}"
            )

        tolerance_class = item["class"]
        if tolerance_class not in VALID_CLASSES:
            raise SighiCacheError(
                f"Entry {i} ({item['name']!r}) has invalid class {tolerance_class!r}. "
                f"Expected one of: {sorted(VALID_CLASSES)}"
            )

        mechanisms = item["mechanisms"]
        if not isinstance(mechanisms, list):
            raise SighiCacheError(f"Entry {i} ({item['name']!r}) 'mechanisms' must be a list")
        for mech in mechanisms:
            if mech not in VALID_MECHANISMS:
                raise SighiCacheError(
                    f"Entry {i} ({item['name']!r}) has unknown mechanism {mech!r}. "
                    f"Expected one of: {sorted(VALID_MECHANISMS)}"
                )

        entries.append(
            SighiEntry(
                name=str(item["name"]),
                canonical_name=str(item["canonical_name"]).lower(),
                category=str(item["category"]),
                tolerance_class=tolerance_class,
                mechanisms=list(mechanisms),
                freshness_dependent=bool(item["freshness_dependent"]),
            )
        )

    return entries
