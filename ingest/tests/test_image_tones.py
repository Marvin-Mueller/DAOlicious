"""One colour per recipe photo (image_tones.py, schema 15). Temporary files only."""

from __future__ import annotations

import sqlite3
from pathlib import Path

from PIL import Image

from daolicious_ingest import image_tones
from daolicious_ingest.write_db import create_schema

_ROW = (
    "INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, "
    "flags_json, ingested_at, image_path) VALUES (?, 'T', 'u', 0, 0, '[]', '[]', 'now', ?)"
)


def _photo(folder: Path, name: str, colour: tuple[int, int, int]) -> Path:
    folder.mkdir(parents=True, exist_ok=True)
    path = folder / name
    Image.new("RGB", (64, 48), colour).save(path)
    return path


def _db(tmp_path: Path) -> sqlite3.Connection:
    conn = sqlite3.connect(str(tmp_path / "recipes.db"))
    create_schema(conn)
    return conn


def _tones(conn: sqlite3.Connection) -> dict[str, str | None]:
    return dict(conn.execute("SELECT image_path, tone FROM recipe_image_tones").fetchall())


def test_tone_is_the_average_colour_as_hex(tmp_path: Path) -> None:
    image = Image.new("RGB", (10, 10), (200, 100, 0))
    image.paste((0, 100, 200), (0, 0, 5, 10))
    image.save(tmp_path / "half.png")

    assert image_tones.tone_of(_photo(tmp_path, "red.png", (180, 40, 20))) == "#b42814"
    assert image_tones.tone_of(tmp_path / "half.png") == "#646464"


def test_unreadable_or_missing_files_have_no_tone(tmp_path: Path) -> None:
    (tmp_path / "broken.jpg").write_bytes(b"not an image")

    assert image_tones.tone_of(tmp_path / "broken.jpg") is None
    assert image_tones.tone_of(tmp_path / "missing.jpg") is None


def test_backfill_colours_every_photo_once_and_marks_unreadable_ones(tmp_path: Path) -> None:
    images = tmp_path / "recipe-images"
    _photo(images, "a.jpg", (250, 250, 250))
    conn = _db(tmp_path)
    conn.execute(_ROW, ("a", "/recipe-images/a.jpg"))
    conn.execute(_ROW, ("b", "/recipe-images/gone.jpg"))
    conn.execute(_ROW, ("c", None))

    assert image_tones.backfill(conn, images) == 2
    tones = _tones(conn)
    assert tones["/recipe-images/gone.jpg"] is None
    assert tones["/recipe-images/a.jpg"] is not None
    assert tones["/recipe-images/a.jpg"].startswith("#f")
    assert image_tones.backfill(conn, images) == 0


def test_store_replaces_the_colour_when_the_import_stores_a_new_photo(tmp_path: Path) -> None:
    images = tmp_path / "recipe-images"
    conn = _db(tmp_path)
    _photo(images, "a.jpg", (0, 0, 0))
    image_tones.store(conn, "/recipe-images/a.jpg", images)
    _photo(images, "a.png", (255, 255, 255)).replace(images / "a.jpg")
    image_tones.store(conn, "/recipe-images/a.jpg", images)
    image_tones.store(conn, None, images)

    assert _tones(conn) == {"/recipe-images/a.jpg": "#ffffff"}


def test_paths_outside_the_photo_folder_are_never_opened(tmp_path: Path) -> None:
    images = tmp_path / "recipe-images"
    _photo(tmp_path, "secret.png", (1, 2, 3))
    conn = _db(tmp_path)

    for path in ("/recipe-images/../secret.png", "/elsewhere/secret.png", "/recipe-images/"):
        image_tones.store(conn, path, images)

    assert set(_tones(conn).values()) == {None}
