"""Tests for step_media.py: pictures and videos per step (docs/features/step-media.md, wish 41b). No
network."""

from __future__ import annotations

import json
import sqlite3
from pathlib import Path
from typing import Any

from daolicious_ingest import step_media
from daolicious_ingest.import_recipes import import_url
from daolicious_ingest.scrape_web import scrape_web_recipe

PAGE = "https://www.example.com/rezept/brot/"
URL = "https://www.chefkoch.de/rezepte/4432551781096876/Test.html"
NOW = "2026-12-08T12:00:00+00:00"


def _step(text: str, **extra: Any) -> dict[str, Any]:
    return {"@type": "HowToStep", "text": text, **extra}


class TestExtract:
    def test_picture_and_video_per_step(self) -> None:
        steps = [
            _step("Teig kneten.", image="https://img.example.com/s1.jpg"),
            _step("Gehen lassen."),
            _step(
                "Backen.",
                image={"@type": "ImageObject", "url": "/bilder/s3.webp"},
                video={"@type": "VideoObject", "contentUrl": "https://video.example.com/s3.mp4"},
            ),
        ]

        media = step_media.extract(steps, PAGE, 3)

        assert media == [
            {"image_url": "https://img.example.com/s1.jpg", "video_url": None},
            {"image_url": None, "video_url": None},
            {
                "image_url": "https://www.example.com/bilder/s3.webp",
                "video_url": "https://video.example.com/s3.mp4",
            },
        ]

    def test_sections_are_flattened(self) -> None:
        steps = [
            {
                "@type": "HowToSection",
                "name": "Teig",
                "itemListElement": [_step("Mischen.", image=["https://x.org/a.jpg"])],
            },
            {"@type": "HowToSection", "name": "Belag", "itemListElement": [_step("Belegen.")]},
        ]

        media = step_media.extract(steps, PAGE, 2)

        assert media is not None
        assert media[0]["image_url"] == "https://x.org/a.jpg"

    def test_count_mismatch_drops_everything(self) -> None:
        steps = [_step("Eins.", image="https://x.org/1.jpg"), _step("Zwei.")]

        assert step_media.extract(steps, PAGE, 3) is None

    def test_no_media_at_all_is_none(self) -> None:
        assert step_media.extract([_step("Eins."), "Zwei."], PAGE, 2) is None

    def test_only_http_links_are_kept(self) -> None:
        steps = [
            _step("Eins.", image="data:image/png;base64,AAAA", video="javascript:alert(1)"),
            _step("Zwei.", video={"embedUrl": "https://www.youtube.com/embed/abc"}),
        ]

        media = step_media.extract(steps, PAGE, 2)

        assert media == [
            {"image_url": None, "video_url": None},
            {"image_url": None, "video_url": "https://www.youtube.com/embed/abc"},
        ]

    def test_plain_text_instructions_have_none(self) -> None:
        assert step_media.extract("Alles verrühren.", PAGE, 1) is None
        assert step_media.extract(None, PAGE, 0) is None


_MEDIA: list[dict[str, str | None]] = [
    {"image_url": "https://x.org/1.png", "video_url": None},
    {"image_url": None, "video_url": "https://x.org/v"},
]


class TestDownload:
    def test_pictures_are_stored_per_step(self, tmp_path: Path) -> None:
        stored = step_media.download(
            _MEDIA, str(tmp_path), "web-1", fetch_fn=lambda _u: b"png", disk_use=lambda _d: 0.1
        )

        assert stored == [
            {"image": "/recipe-images/web-1-s1.png", "video": None},
            {"image": None, "video": "https://x.org/v"},
        ]
        assert (tmp_path / "web-1-s1.png").read_bytes() == b"png"

    def test_failed_download_keeps_the_video(self, tmp_path: Path) -> None:
        def fail(_url: str) -> bytes:
            raise OSError("offline")

        stored = step_media.download(
            _MEDIA, str(tmp_path), "web-1", fetch_fn=fail, disk_use=lambda _d: 0.1
        )

        assert stored == [
            {"image": None, "video": None},
            {"image": None, "video": "https://x.org/v"},
        ]

    def test_nothing_stored_is_none(self, tmp_path: Path) -> None:
        media = [{"image_url": "https://x.org/1.png", "video_url": None}]

        assert step_media.download(media, str(tmp_path), "web-1", fetch_fn=lambda _u: b"") is None
        assert step_media.download(None, str(tmp_path), "web-1") is None

    def test_at_most_twenty_pictures(self, tmp_path: Path) -> None:
        media = [{"image_url": f"https://x.org/{n}.jpg", "video_url": None} for n in range(25)]
        calls: list[str] = []

        def fetch(url: str) -> bytes:
            calls.append(url)
            return b"jpg"

        stored = step_media.download(
            media, str(tmp_path), "web-1", fetch_fn=fetch, disk_use=lambda _d: 0.1
        )

        assert stored is not None
        assert len(calls) == step_media.MAX_IMAGES
        assert stored[step_media.MAX_IMAGES]["image"] is None

    def test_full_volume_skips_pictures(self, tmp_path: Path) -> None:
        stored = step_media.download(
            _MEDIA,
            str(tmp_path),
            "web-1",
            fetch_fn=lambda _u: b"png",
            disk_use=lambda _d: 0.95,
        )

        assert stored == [
            {"image": None, "video": None},
            {"image": None, "video": "https://x.org/v"},
        ]


class _Schema:
    def __init__(self, data: dict[str, Any]) -> None:
        self.data = data


class _Scraper:
    def __init__(self, instructions: list[Any]) -> None:
        self.schema = _Schema({"recipeInstructions": instructions})
        self._steps = [s["text"] for s in instructions]

    def title(self) -> str:
        return "Brot"

    def ingredients(self) -> list[str]:
        return ["500 g Mehl"]

    def instructions_list(self) -> list[str]:
        return self._steps


def test_scrape_web_reads_step_media() -> None:
    scraper = _Scraper([_step("Kneten.", image="https://x.org/1.jpg"), _step("Backen.")])

    raw = scrape_web_recipe(
        PAGE, fetch=lambda _u: "", robots_allows=lambda _u: True, parse=lambda _h, _u: scraper
    )

    assert raw["step_media"] == [
        {"image_url": "https://x.org/1.jpg", "video_url": None},
        {"image_url": None, "video_url": None},
    ]


def _score(recipe: dict[str, Any]) -> dict[str, Any]:
    return {**recipe, "verdict": 0, "has_unfixable_core": False, "flags": []}


def test_import_stores_step_media(tmp_path: Path) -> None:
    db = str(tmp_path / "recipes.db")

    def scrape(url: str) -> dict[str, Any]:
        return {
            "title": "Brot",
            "source_url": url,
            "ingredients": ["500 g Mehl"],
            "instructions": ["Kneten.", "Backen."],
            "step_media": [
                {"image_url": None, "video_url": None},
                {"image_url": "https://x.org/2.jpg", "video_url": "https://x.org/v"},
            ],
        }

    import_url(
        URL,
        db_path=db,
        ingested_at=NOW,
        image_dir=str(tmp_path / "imgs"),
        household=None,
        scrape_fn=scrape,
        score_fn=_score,
        image_fetch_fn=lambda _u: b"jpg",
        translator=None,
    )

    conn = sqlite3.connect(db)
    stored = conn.execute("SELECT step_media_json FROM recipes").fetchone()[0]
    conn.close()
    assert json.loads(stored) == [
        {"image": None, "video": None},
        {"image": "/recipe-images/chefkoch-4432551781096876-s2.jpg", "video": "https://x.org/v"},
    ]
    assert (tmp_path / "imgs" / "chefkoch-4432551781096876-s2.jpg").exists()
