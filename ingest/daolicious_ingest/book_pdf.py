"""book_pdf.py -- Lay out the household's cookbook as a PDF that a book printer takes.

The web app (``Cookbooks/CookbookSheets.cs``) writes the sheets of ``/cookbook`` into a draft
folder; this module sets them on A4 with 3 mm bleed, fills in page numbers and pads the book to
what a binding needs (docs/features/printed-cookbook.md, ADR 0100).

Design constraints (CLAUDE.md, ADR 0001, ADR 0003):
  - Runs as a background job in a draft folder, never in a request.
  - Only files named in ``files`` are read. Nothing is fetched from the network: the markup holds
    text that came from recipe pages.
  - The machine is small: photos go through one at a time and end up on disk, not in memory.

Contract v1::

    sheets.json   {"v": 1, "lang": "de", "title": "...", "look": "menu-look--gold",
                 "notes": "Notizen", "sheets": ["<section ...", ...],
                 "files": {"/recipes/photo/x.jpg": "/data/recipe-photos/x.jpg"}}
    book.pdf    the book
    pages.json  {"v": 1, "pages": 24, "skipped": 0}, written last; "skipped" counts the photos
                that could not be printed and left their place empty

The first sheet is the title page. ``files`` also names the three fonts (``fonts/...``).
"""

from __future__ import annotations

import argparse
import html
import json
import logging
import re
import shutil
import sys
import tempfile
from collections.abc import Mapping, Sequence
from pathlib import Path
from typing import Any

from PIL import Image, ImageFile, ImageOps
from weasyprint import CSS, HTML
from weasyprint.document import Document
from weasyprint.text.fonts import FontConfiguration
from weasyprint.urls import URLFetcher, URLFetcherResponse

CONTRACT_VERSION = 1

# WeasyPrint turns this on for the whole process, and a photo cut off halfway would print grey.
ImageFile.LOAD_TRUNCATED_IMAGES = False

# A hardcover takes at least 16 pages. Some printers bind in fours and would add blank pages.
MIN_PAGES = 16
PAGES_STEP = 4

# Height of the picture (mm) and size of the text (pt) by kind of sheet, best first.
FITS: dict[str, tuple[tuple[int, float], ...]] = {
    "photo": ((142, 12.5), (160, 10.5), (142, 10.5), (124, 10.5), (106, 10.5), (88, 10.5)),
    "art": ((78, 12.5), (78, 10.5), (60, 10.5)),
    "plain": ((56, 12.5), (56, 10.5), (30, 10.5), (8, 10.5)),
    "small": ((0, 12.5), (0, 10.5)),
}

# The page with its bleed is 216 mm wide: 2,560 pixels are 300 dpi, more is only weight.
MAX_PIXELS = 2560
# Up to three more photos stand below a recipe, 54 mm wide each.
SMALL_PIXELS = 700
# Below this a photo over the whole width would look soft (165 dpi); it is printed smaller.
MIN_WIDE_PIXELS = 1400

# What decoding a photo may take. The machine has 512 MB in all, and the layout needs its part.
MAX_DECODED_BYTES = 80_000_000
# Pillow keeps four bytes a pixel. Its WebP decoder holds the picture four times while it reads it;
# a progressive JPEG is held at full size as coefficients, however small it is wanted.
_BYTES_PER_PIXEL = {"WEBP": 16}
_BYTES_PER_PROGRESSIVE_PIXEL = 6

NOTE_LINES = 20

# Never asked for: urljoin only needs a scheme it knows, and BookFiles answers everything itself.
_BASE = "http://book.invalid/"
_SMALL = "?small"
_MORE_PHOTOS = re.compile(r'(?<=class="cookbook-photos">).*?(?=</div>)', re.DOTALL)
_PHOTO = re.compile(r'class="menu-paper__photo"[^>]*><img src="([^"]+)"')

_log = logging.getLogger(__name__)


class BookFiles(URLFetcher):  # type: ignore[misc]
    """Serves the files the book names, photos upright and no larger than paper can show."""

    def __init__(self, files: Mapping[str, str], work: Path) -> None:
        super().__init__()
        self._files = {self._key(name): Path(path) for name, path in files.items()}
        self._work = work
        self._ready: dict[str, Path | None] = {}
        self._widths: dict[str, int] = {}
        self._skipped: set[str] = set()

    @property
    def skipped(self) -> int:
        """Number of photos asked for so far that cannot be printed."""
        return len(self._skipped)

    @staticmethod
    def _key(name: str) -> str:
        return html.unescape(name).lstrip("/")

    def fetch(self, url: str, headers: object = None) -> URLFetcherResponse:
        """Answers a file of the book; everything else fails, so nothing leaves the machine."""
        path = self._prepared(self._key(url.removeprefix(_BASE))) if url.startswith(_BASE) else None
        if path is None:
            raise ValueError(f"Not a file of the book: {url[:80]}")
        return URLFetcherResponse(url, body=path.read_bytes())

    def width(self, name: str) -> int:
        """Width of a photo in pixels, upright; 0 when it cannot be read."""
        key = self._key(name)
        return self._widths.get(key, 0) if self._prepared(key) else 0

    def _prepared(self, key: str) -> Path | None:
        if key in self._ready:
            return self._ready[key]
        path = self._files.get(key.removesuffix(_SMALL))
        if path is None or not path.is_file():
            return None
        if path.suffix.lower() in {".jpg", ".jpeg", ".png", ".webp", ".gif"}:
            path = self._photo(key, path)
        self._ready[key] = path
        return path

    def _photo(self, key: str, path: Path) -> Path | None:
        most = SMALL_PIXELS if key.endswith(_SMALL) else MAX_PIXELS
        try:
            with Image.open(path) as photo:
                turned = photo.getexif().get(0x0112, 1) != 1
                if photo.format == "JPEG" and not turned and max(photo.size) <= most:
                    # Opening reads the header only: a file cut off behind it would pass.
                    _draft(photo, most)
                    photo.load()
                    self._widths[key] = photo.width
                    return path
                _draft(photo, most)
                photo.thumbnail((most, most))
                upright = ImageOps.exif_transpose(photo)
                target = self._work / f"{len(self._ready)}.jpg"
                _on_paper(upright).save(
                    target, quality=88, icc_profile=photo.info.get("icc_profile")
                )
                self._widths[key] = upright.width
                return target
        except Exception as exc:
            # A broken or gigantic photo leaves its place empty, not the household without a book.
            # Damaged files make Pillow raise all sorts: SyntaxError, TypeError, struct.error.
            _log.warning("Photo skipped: %s", type(exc).__name__)
            self._skipped.add(key.removesuffix(_SMALL))
            return None


def _draft(photo: Image.Image, most: int) -> None:
    """Decodes a JPEG at a fraction of its size; refuses what still takes too much memory."""
    full = photo.width * photo.height
    shrink = min(1.0, most / max(photo.size))
    photo.draft("RGB", (int(photo.width * shrink), int(photo.height * shrink)))
    needed = photo.width * photo.height * _BYTES_PER_PIXEL.get(photo.format or "", 4)
    if photo.info.get("progressive"):
        needed += full * _BYTES_PER_PROGRESSIVE_PIXEL
    if needed > MAX_DECODED_BYTES:
        raise Image.DecompressionBombError(f"{needed} bytes")


def _on_paper(photo: Image.Image) -> Image.Image:
    """The photo without transparency: JPEG has none, and would turn it black instead of white."""
    if not photo.has_transparency_data:
        return photo.convert("RGB")
    see_through = photo.convert("RGBA")
    paper = Image.new("RGBA", see_through.size, "white")
    return Image.alpha_composite(paper, see_through).convert("RGB")


def _pages_missing(pages: int) -> int:
    return max(MIN_PAGES - pages, -pages % PAGES_STEP)


class Binder:
    """Sets sheets and joins them into one book."""

    def __init__(self, book: Mapping[str, Any], files: BookFiles, work: Path) -> None:
        self._book = book
        self._work = work
        self._files = files
        self._fonts = FontConfiguration()
        self._css = CSS(
            string=Path(__file__).with_name("book.css").read_text(encoding="utf-8"),
            base_url=_BASE,
            url_fetcher=files,
            font_config=self._fonts,
        )

    def bind(self) -> Document:
        """The whole book, at least ``MIN_PAGES`` long and a multiple of ``PAGES_STEP``."""
        title, contents, *recipes = map(self._with_small_photos, self._book["sheets"])
        fitted = [self._counted(self._boxed(s)) for s in (title, contents)]
        fitted += map(self._fitted, recipes)
        # Counted sheet by sheet: a second go at the whole book would need twice the time.
        pages = sum(count for _, count in fitted)
        missing = _pages_missing(pages)
        document = self._bound(fitted, missing)
        # Alone, the contents have no page numbers yet: with them a title can need another line,
        # and the contents another page.
        real = len(document.pages) - missing
        if _pages_missing(real) != missing:
            del document
            document = self._bound(fitted, _pages_missing(real))
        return document

    def _bound(self, fitted: Sequence[tuple[str, int]], notes: int) -> Document:
        return self._set([*(sheet for sheet, _ in fitted), *[self._notes()] * notes], whole=True)

    @staticmethod
    def _with_small_photos(sheet: str) -> str:
        return _MORE_PHOTOS.sub(
            lambda more: re.sub(r'(src="[^"]+)', rf"\1{_SMALL}", more[0]), sheet
        )

    def _kind(self, sheet: str) -> str:
        photo = _PHOTO.search(sheet)
        if photo:
            wide = self._files.width(photo.group(1)) >= MIN_WIDE_PIXELS
            return "photo" if wide else "small"
        return "art" if "menu-paper__art" in sheet else "plain"

    def _boxed(self, sheet: str, fit: tuple[int, float] = (0, 10.5)) -> str:
        room, text = fit
        return self._page(
            f"sheet--{self._kind(sheet)}", sheet, f"--room: {room}mm; --text: {text}pt"
        )

    def _page(self, kind: str, content: str, style: str = "") -> str:
        book = html.escape(self._book["title"], quote=True)
        return f'<div class="sheet {kind}" style="{style}" data-book="{book}">{content}</div>'

    def _counted(self, sheet: str) -> tuple[str, int]:
        return sheet, len(self._set([sheet]).pages)

    def _fitted(self, sheet: str) -> tuple[str, int]:
        """The sheet with the largest picture and text that cost no extra page, and its pages."""
        *larger, smallest = (self._boxed(sheet, fit) for fit in FITS[self._kind(sheet)])
        last = self._counted(smallest)
        return next((c for c in map(self._counted, larger) if c[1] <= last[1]), last)

    def _notes(self) -> str:
        heading = html.escape(self._book["notes"])
        return self._page("notes", f"<h2>{heading}</h2>{'<p></p>' * NOTE_LINES}")

    def _set(self, sheets: Sequence[str], *, whole: bool = False) -> Document:
        lang, look = (html.escape(self._book[k], quote=True) for k in ("lang", "look"))
        title = html.escape(self._book["title"])
        page = (
            f'<html lang="{lang}"><head><title>{title}</title></head><body class="{look}">'
            f"{''.join(sheets)}</body></html>"
        )
        source = HTML(string=page, base_url=_BASE, url_fetcher=self._files)
        # With a folder to cache in, WeasyPrint keeps the pictures of the book on disk. It empties
        # the folder whenever the document is collected, so no two documents may share one.
        cache = tempfile.mkdtemp(prefix="images-", dir=self._work) if whole else None
        return source.render(
            stylesheets=[self._css],
            font_config=self._fonts,
            cache=cache,
        )


def make_book(folder: Path) -> int:
    """Writes ``book.pdf`` and ``pages.json`` for ``sheets.json``; returns the number of pages."""
    book = json.loads((folder / "sheets.json").read_text(encoding="utf-8"))
    if book.get("v") != CONTRACT_VERSION:
        raise ValueError("Unknown version of sheets.json")
    work = folder / "photos"
    work.mkdir(exist_ok=True)
    files = BookFiles(book["files"], work)
    document = Binder(book, files, work).bind()
    document.write_pdf(folder / "book.pdf")
    shutil.rmtree(work, ignore_errors=True)
    pages = len(document.pages)
    (folder / "pages.json").write_text(
        json.dumps({"v": CONTRACT_VERSION, "pages": pages, "skipped": files.skipped}),
        encoding="utf-8",
    )
    return pages


def main(argv: Sequence[str] | None = None) -> int:
    """CLI entry point; returns the exit code."""
    parser = argparse.ArgumentParser(prog="python -m daolicious_ingest.book_pdf")
    parser.add_argument("--dir", required=True, type=Path, help="Draft folder with sheets.json")
    pages = make_book(parser.parse_args(argv).dir)
    print(f"Book: {pages} pages", flush=True)
    return 0


if __name__ == "__main__":
    logging.basicConfig(level=logging.WARNING, stream=sys.stderr)
    sys.exit(main())
