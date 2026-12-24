#!/usr/bin/env python3
"""seed_demo.py -- Populate data/recipes.db with demo recipes.

Reads all JSON files from ingest/sample_recipes/, sends them through
DAOlicious.Ingest.Cli (score_bridge), and writes the results to data/recipes.db.

Usage:
    cd <repo-root>
    python ingest/seed_demo.py
    # or with a custom DB path:
    python ingest/seed_demo.py --db data/my_test.db

Design principle (CLAUDE.md):
  - Ingest is expensive/offline -- this script runs once.
  - Runtime is read-only -- seed_demo writes; the web app never writes.
  - ingested_at is passed as a fixed value (deterministic).
"""

from __future__ import annotations

import argparse
import json
import shutil
import sqlite3
import sys
from pathlib import Path
from typing import Any, cast

# ---------------------------------------------------------------------------
# Paths
# ---------------------------------------------------------------------------
REPO_ROOT = Path(__file__).resolve().parent.parent
SAMPLE_DIR = Path(__file__).resolve().parent / "sample_recipes"
SAMPLE_PRODUCTS = Path(__file__).resolve().parent / "sample_products" / "demo-products.json"
DEFAULT_DB = REPO_ROOT / "data" / "recipes.db"
# Full SIGHI list (private data repo) when present, else the small demo excerpt.
SIGHI_CACHE = REPO_ROOT / "data" / "sighi-cache.json"
SIGHI_DEMO = REPO_ROOT / "data" / "sighi-demo.json"
# CC0 dish photos (docs/assets/README.md); one is also a step picture (features/step-media.md).
DEMO_PHOTOS = REPO_ROOT / "docs" / "assets" / "demo-photos"
INGESTED_AT = "2026-06-10T10:00:00Z"  # fixed value -> deterministic

# ---------------------------------------------------------------------------
# score_bridge import (from the same package)
# ---------------------------------------------------------------------------
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "ingest"))
from daolicious_ingest import journey  # noqa: E402
from daolicious_ingest.llm_variant import Change, WrittenVariant  # noqa: E402
from daolicious_ingest.product_import import rate_payload, upsert_product  # noqa: E402
from daolicious_ingest.score_bridge import score_recipe  # noqa: E402
from daolicious_ingest.translate_recipes import (  # noqa: E402
    Translation,
    translate_recipe,
)
from daolicious_ingest.write_db import create_schema, upsert_recipe  # noqa: E402
from daolicious_ingest.write_variant import write_variant  # noqa: E402

# Hand-written translations of the demo recipes (en/es), so the demo shows translated
# recipes without an API key. Real imports are translated by Claude (translate_recipes).
SAMPLE_TRANSLATIONS = Path(__file__).resolve().parent / "sample_translations.json"


class _StaticTranslator:
    """Serves the stored demo translations through the normal translate_recipe path."""

    def __init__(self, by_language: dict[str, dict]) -> None:
        self._by_language = by_language

    def translate(self, source: object, languages: list[str]) -> dict[str, Translation]:
        return {
            lang: Translation(
                title=data["title"],
                ingredients=tuple((i["text"], i["item"]) for i in data["ingredients"]),
                instructions=tuple(data["instructions"]),
            )
            for lang, data in self._by_language.items()
            if lang in languages
        }


def _score_all(many: list[dict[str, Any]], sighi: str) -> list[dict[str, Any]]:
    """One CLI start for all of them: the CLI answers an array with an array."""
    scored = score_recipe(cast("dict[str, Any]", many), sighi_cache_path=sighi)
    return cast("list[dict[str, Any]]", scored)


# ---------------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------------


def main() -> None:
    """Entry point: write demo recipes to SQLite."""
    parser = argparse.ArgumentParser(description="Write demo recipes to SQLite.")
    parser.add_argument("--db", default=str(DEFAULT_DB), help="Path to the SQLite database")
    parser.add_argument(
        "--journey", action="store_true", help="Also store the culinary journey's recipes"
    )
    args = parser.parse_args()

    db_path = Path(args.db)
    db_path.parent.mkdir(parents=True, exist_ok=True)

    sample_files = sorted(SAMPLE_DIR.glob("*.json"))
    if not sample_files:
        print(f"No sample files found in {SAMPLE_DIR}.", file=sys.stderr)
        sys.exit(1)

    sighi_arg = str(SIGHI_CACHE if SIGHI_CACHE.exists() else SIGHI_DEMO)
    translations = json.loads(SAMPLE_TRANSLATIONS.read_text(encoding="utf-8"))

    print(f"Writing demo data to {db_path} ...")
    with sqlite3.connect(str(db_path)) as conn:
        create_schema(conn)

        for sample_file in sample_files:
            with sample_file.open(encoding="utf-8") as f:
                recipe_input = json.load(f)

            recipe_id = recipe_input.get("id", sample_file.stem)
            step_photo = recipe_input.pop("demo_step_photo", None)
            print(f"  Scoring: {recipe_id} ...", end=" ", flush=True)

            enriched = score_recipe(
                recipe_input,
                sighi_cache_path=sighi_arg,
            )
            # Portions are not part of the scorer contract: carried like the import does.
            enriched.setdefault("servings", recipe_input.get("servings"))
            enriched["step_media"] = _demo_step_media(recipe_input, step_photo, db_path.parent)
            upsert_recipe(conn, enriched, ingested_at=INGESTED_AT)
            if recipe_id in translations:
                translate_recipe(conn, recipe_id, _StaticTranslator(translations[recipe_id]))

            verdict_name = enriched.get("verdict_name", str(enriched.get("verdict")))
            flag_count = len(enriched.get("flags", []))
            print(f"-> {verdict_name} ({flag_count} flag(s))")

        _seed_products(conn, sighi_arg)
        if args.journey:
            journey.sync(conn, now=INGESTED_AT, score_many=lambda many: _score_all(many, sighi_arg))
        conn.commit()

    _seed_variant(str(db_path), sighi_arg)

    print(f"\nDone. {len(sample_files)} recipe(s) written to {db_path}.")


# A written adapted version of the demo mash, so the recipe page shows the
# one-time review without an API key. Written as Claude would, rated by the real pipeline.
DEMO_VARIANT = WrittenVariant(
    ingredients=(("1 kg Kartoffeln", 0), ("150 ml Laktosefreie Sahne", 1), ("2 EL Butter", 2)),
    instructions=(
        "Kartoffeln schälen, in gleich grosse Stücke schneiden und in Salzwasser "
        "etwa 20 Minuten weich kochen.",
        "Laktosefreie Sahne in einer kleinen Pfanne nur lauwarm werden lassen, nicht kochen.",
        "Kartoffeln abgiessen, kurz ausdampfen lassen und durch die Presse drücken.",
        "Warme Sahne und Butter unterrühren, bis der Stock luftig ist. Mit Salz abschmecken.",
    ),
    times=(None, None, None, None),
    changes=(
        Change("ingredient", 1, "Laktosefreie Sahne statt Sahne, gleiche Menge."),
        Change(
            "step", 1, "Laktosefreie Sahne flockt bei starker Hitze leichter aus, also nur lauwarm."
        ),
    ),
)


class _StaticVariantWriter:
    """Serves the demo variant through the normal write_variant path."""

    def write(self, source: object) -> WrittenVariant:
        return DEMO_VARIANT


def _seed_variant(db_path: str, sighi_arg: str) -> None:
    result = write_variant(
        db_path,
        "yellow-kartoffelstock",
        {1: "Laktosefreie Sahne"},
        writer=_StaticVariantWriter(),
        score_fn=lambda recipe: score_recipe(recipe, sighi_cache_path=sighi_arg),
        now_fn=lambda: INGESTED_AT,
    )
    print(f"  Variant: yellow-kartoffelstock -> {result}")


def _demo_step_media(recipe: dict, step: object, data_dir: Path) -> list[dict] | None:
    """The recipe's demo photo as the picture of one step, so the cooking mode shows one."""
    photo = DEMO_PHOTOS / f"{recipe['id']}.jpg"
    if not isinstance(step, int) or not photo.is_file():
        return None
    name = f"{recipe['id']}-s{step}.jpg"
    (data_dir / "recipe-images").mkdir(parents=True, exist_ok=True)
    shutil.copyfile(photo, data_dir / "recipe-images" / name)
    return [
        {"image": f"/recipe-images/{name}" if n == step else None, "video": None}
        for n in range(1, len(recipe["instructions"]) + 1)
    ]


def _seed_products(conn: sqlite3.Connection, sighi_arg: str) -> None:
    """Demo products for the scan sheet: answers without Open Food Facts."""
    payloads = json.loads(SAMPLE_PRODUCTS.read_text(encoding="utf-8"))["products"]
    for payload in payloads:
        row = rate_payload(
            payload["code"],
            {"status": 1, "product": payload["product"]},
            score=lambda r: score_recipe(r, sighi_cache_path=sighi_arg),
        )
        upsert_product(conn, row, fetched_at=INGESTED_AT)
        print(f"  Product: {row['barcode']} -> {row['state']}, unknown={row['unknown']}")


if __name__ == "__main__":
    main()
