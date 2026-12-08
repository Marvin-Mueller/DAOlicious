"""Every demo recipe needs a photo for the README screenshots (scripts/screenshots.sh).

Without one, the recipe list in the README and the GitHub social preview shows the drawn
placeholder instead of a dish.
"""

from __future__ import annotations

import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SAMPLES = ROOT / "ingest" / "sample_recipes"
PHOTOS = ROOT / "docs" / "assets" / "demo-photos"


def test_every_demo_recipe_has_a_screenshot_photo() -> None:
    ids = {json.loads(f.read_text(encoding="utf-8"))["id"] for f in SAMPLES.glob("*.json")}
    missing = sorted(i for i in ids if not (PHOTOS / f"{i}.jpg").is_file())
    assert ids
    assert not missing, (
        f"Demo recipes without a photo in docs/assets/demo-photos/: {missing}. "
        "Add a CC0 photo named <recipe id>.jpg and list it in docs/assets/README.md."
    )
