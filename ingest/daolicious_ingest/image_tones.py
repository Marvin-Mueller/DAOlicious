"""image_tones.py -- One calm colour per recipe photo, for the place it fills.

The recipe page tints the photo's place with this colour before the image is painted, so
the page does not flash an empty box (docs/plans/look-and-feel.md, stage 49c). Ingest
only: the runtime reads the stored hex string and never opens an image.

Stored in ``recipe_image_tones`` keyed by the web path (``/recipe-images/<file>``), not as a
column of ``recipes``: a re-rating rewrites recipe rows (INSERT OR REPLACE) and would drop
it, while the photo and its colour stay the same. ``tone`` NULL = the file could not be read;
it is not tried again until the import stores the photo anew.
"""

from __future__ import annotations

import argparse
import sqlite3
from collections.abc import Sequence
from pathlib import Path

from PIL import Image, ImageStat, UnidentifiedImageError

#: Web path prefix of the downloaded photos (recipe_images._IMAGE_WEB_PREFIX).
_WEB_PREFIX = "/recipe-images/"

#: Side of the thumbnail the colour is taken from: enough to average out detail and noise.
_SAMPLE_SIDE = 24

#: Pixels larger than this many megapixels are not decoded (decompression bombs).
_MAX_PIXELS = 50_000_000


def create_table(conn: sqlite3.Connection) -> None:
    """The table, idempotent (called from write_db.create_schema)."""
    conn.execute(
        "CREATE TABLE IF NOT EXISTS recipe_image_tones (image_path TEXT PRIMARY KEY, tone TEXT)"
    )


def tone_of(path: Path) -> str | None:
    """The photo's average colour as ``#rrggbb``, or None when it cannot be read.

    The average of a small thumbnail, not the most frequent colour: it is what the eye sees
    from a distance, and it never picks a loud accent (a tomato) for a mostly pale dish.
    """
    try:
        with Image.open(path) as image:
            if image.width * image.height > _MAX_PIXELS:
                return None
            image.draft("RGB", (_SAMPLE_SIDE * 4, _SAMPLE_SIDE * 4))
            small = image.convert("RGB")
            small.thumbnail((_SAMPLE_SIDE, _SAMPLE_SIDE), Image.Resampling.BOX)
    except (OSError, UnidentifiedImageError, ValueError, Image.DecompressionBombError):
        return None
    red, green, blue = (round(c) for c in ImageStat.Stat(small).mean[:3])
    return f"#{red:02x}{green:02x}{blue:02x}"


def _file_for(image_path: str, image_dir: Path) -> Path | None:
    """The file behind a stored web path; None for anything outside the photo folder."""
    if not image_path.startswith(_WEB_PREFIX):
        return None
    name = image_path[len(_WEB_PREFIX) :]
    if not name or "/" in name or "\\" in name or name.startswith("."):
        return None
    return image_dir / name


def store(conn: sqlite3.Connection, image_path: str | None, image_dir: Path) -> None:
    """(Re)compute the colour of one stored photo: the import may have replaced the file."""
    if not image_path:
        return
    file = _file_for(image_path, image_dir)
    tone = tone_of(file) if file is not None else None
    conn.execute(
        "INSERT OR REPLACE INTO recipe_image_tones (image_path, tone) VALUES (?, ?)",
        (image_path, tone),
    )


def backfill(conn: sqlite3.Connection, image_dir: Path) -> int:
    """Colours for photos that have none yet (older rows, photos set outside the import)."""
    create_table(conn)
    paths = [
        row[0]
        for row in conn.execute(
            "SELECT DISTINCT image_path FROM recipes WHERE image_path IS NOT NULL "
            "AND image_path <> '' AND image_path NOT IN (SELECT image_path FROM recipe_image_tones)"
        )
    ]
    for image_path in paths:
        store(conn, image_path, image_dir)
    return len(paths)


def main(argv: Sequence[str] | None = None) -> None:
    """CLI: fill in missing colours, e.g. after a script set photos by hand."""
    parser = argparse.ArgumentParser(description=__doc__.split("\n", 1)[0])
    parser.add_argument("--db", default="data/recipes.db", help="Path to recipes.db")
    args = parser.parse_args(argv)
    conn = sqlite3.connect(args.db)
    try:
        count = backfill(conn, Path(args.db).parent / "recipe-images")
        conn.commit()
    finally:
        conn.close()
    print(f"Photo colours: {count} added.")


if __name__ == "__main__":
    main()
