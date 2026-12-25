"""Tests for the cookbook as a PDF for a book printer (no network)."""

from __future__ import annotations

import json
import re
from pathlib import Path

import pytest
from PIL import Image
from pypdf import PageObject, PdfReader
from pypdf.generic import IndirectObject

from daolicious_ingest import book_pdf
from daolicious_ingest.book_pdf import MIN_PAGES, BookFiles, main

WWWROOT = Path(__file__).parents[2] / "src" / "DAOlicious.Web" / "wwwroot"
FONTS = {f"fonts/{f.name}": str(f) for f in (WWWROOT / "fonts").glob("*.woff2")}
COVER = (
    '<section class="menu-paper cookbook-cover"><h2 class="menu-cover__title">Buch</h2></section>'
)
MM = 72 / 25.4


def _recipe(number: int, *, steps: int = 3, photo: str | None = None) -> str:
    picture = f'<div class="menu-paper__photo"><img src="{photo}" alt="" /></div>' if photo else ""
    lines = "".join(f"<li><div>Schritt {n} {'rühren ' * 12}</div></li>" for n in range(steps))
    return (
        f'<article class="menu-paper menu-recipe">{picture}<div class="menu-paper__main">'
        f'<h2 id="menu-recipe-{number}" class="menu-recipe__title">Gericht {number}</h2>'
        f'<div class="menu-recipe__body"><section class="menu-recipe__steps"><ol>{lines}</ol>'
        "</section></div></div></article>"
    )


def _contents(count: int, title: str = "Nr", *, two: bool = False) -> str:
    lines = "".join(
        f'<li><span>{title} {n}</span> <a class="menu-item__no" href="#menu-recipe-{n}"></a></li>'
        for n in range(1, count + 1)
    )
    columns = " cookbook-contents__chapters--two" if two else ""
    chapters = f'<div class="cookbook-contents__chapters{columns}"><section class="cookbook-contents__chapter"><ul>{lines}</ul></section></div>'  # noqa: E501
    return f'<section class="menu-paper cookbook-contents">{chapters}</section>'


def _folder(tmp_path: Path, recipes: list[str], files: dict[str, str] | None = None) -> Path:
    folder = tmp_path / "d1"
    folder.mkdir()
    book = {
        "v": 1,
        "lang": "de",
        "title": 'Omas "Beste" & mehr',
        "look": "menu-look--gold",
        "notes": "Notizen",
        "sheets": [COVER, _contents(len(recipes)), *recipes],
        "files": {**FONTS, **(files or {})},
    }
    (folder / "sheets.json").write_text(json.dumps(book), encoding="utf-8")
    return folder


def _bound(folder: Path, skipped: int = 0) -> PdfReader:
    assert main(["--dir", str(folder)]) == 0
    book = PdfReader(folder / "book.pdf")
    pages = json.loads((folder / "pages.json").read_text(encoding="utf-8"))
    assert pages == {"v": 1, "pages": len(book.pages), "skipped": skipped}
    return book


def _pictures(page: PageObject) -> list[IndirectObject]:
    # All pages of a book share one table of pictures.
    found = page["/Resources"].get("/XObject", {})
    return [p for p in map(found.raw_get, found) if p.get_object()["/Subtype"] == "/Image"]


def _photo(path: Path, width: int, height: int, orientation: int | None = None) -> str:
    exif = Image.Exif()
    if orientation:
        exif[0x0112] = orientation
    Image.new("RGB", (width, height), "teal").save(path, exif=exif)
    return str(path)


def test_pages_are_a4_with_bleed_and_embedded_fonts(tmp_path: Path) -> None:
    page = _bound(_folder(tmp_path, [_recipe(1)])).pages[2]
    assert [round(float(v) / MM) for v in (page.trimbox.width, page.trimbox.height)] == [210, 297]
    assert [round(float(v) / MM) for v in (page.mediabox.width, page.mediabox.height)] == [216, 303]
    fonts = [f.get_object() for f in page["/Resources"]["/Font"].values()]
    assert {re.sub(r"^.*\+", "", f["/BaseFont"]).split("-")[0] for f in fonts} == {
        "Fraunces",
        "Hanken",
    }


def test_contents_name_the_page_of_each_recipe(tmp_path: Path) -> None:
    # The second recipe needs more than a page, so number and page part ways after it.
    book = _bound(_folder(tmp_path, [_recipe(1), _recipe(2, steps=40), _recipe(3)]))
    named = re.findall(r"Nr (\d)\s+(\d+)", book.pages[1].extract_text())
    assert len(named) == 3
    for recipe, page in named:
        assert f"Gericht {recipe}" in book.pages[int(page) - 1].extract_text()
    assert int(named[2][1]) > 5


@pytest.mark.parametrize(("recipes", "expected"), [(1, MIN_PAGES), (15, 20), (18, 20)])
def test_note_pages_fill_the_book_to_what_a_binding_needs(
    tmp_path: Path, recipes: int, expected: int
) -> None:
    book = _bound(_folder(tmp_path, [_recipe(n) for n in range(1, recipes + 1)]))
    assert len(book.pages) == expected
    notes = sum("Notizen" in p.extract_text() for p in book.pages)
    assert notes == expected - recipes - 2


def test_photo_shrinks_before_the_text_needs_another_page(tmp_path: Path) -> None:
    files = {"/p/a.jpg": _photo(tmp_path / "a.jpg", 2000, 1400)}
    recipes = [_recipe(1, steps=2, photo="/p/a.jpg"), _recipe(2, steps=12, photo="/p/a.jpg")]
    folder = _folder(tmp_path, recipes, files)
    binder = book_pdf.Binder(
        json.loads((folder / "sheets.json").read_text(encoding="utf-8")),
        BookFiles({**FONTS, **files}, tmp_path),
        tmp_path,
    )
    short, long = (binder._fitted(r) for r in recipes)
    room = [int(re.search(r"--room: (\d+)mm", sheet)[1]) for sheet, _ in (short, long)]
    assert room[0] > room[1]
    assert [pages for _, pages in (short, long)] == [1, 1]


def test_small_photos_are_not_stretched_over_the_page(tmp_path: Path) -> None:
    files = {"/p/a.jpg": _photo(tmp_path / "a.jpg", 960, 640)}
    folder = _folder(tmp_path, [_recipe(1, photo="/p/a.jpg")], files)
    book = json.loads((folder / "sheets.json").read_text(encoding="utf-8"))
    binder = book_pdf.Binder(book, BookFiles({**FONTS, **files}, tmp_path), tmp_path)
    assert "sheet--small" in binder._fitted(book["sheets"][2])[0]


def test_photos_are_upright_and_no_larger_than_paper_shows(tmp_path: Path) -> None:
    files = BookFiles(
        {
            "/p/turned.jpg": _photo(tmp_path / "turned.jpg", 800, 600, orientation=6),
            "/p/huge.png": _photo(tmp_path / "huge.png", 4000, 3000),
        },
        tmp_path,
    )
    assert files.width("/p/turned.jpg") == 600
    assert files.width("/p/huge.png") == book_pdf.MAX_PIXELS
    assert files.width("/p/huge.png?small") == book_pdf.SMALL_PIXELS
    assert files.width("/p/unknown.jpg") == 0


@pytest.mark.parametrize(
    "src", ["https://example.org/a.jpg", "file:///etc/hostname", "/etc/passwd"]
)
def test_only_files_of_the_book_are_read(tmp_path: Path, src: str) -> None:
    with pytest.raises(ValueError, match="Not a file of the book"):
        BookFiles(FONTS, tmp_path).fetch(src if "://" in src else f"http://book.invalid{src}")
    # The recipe prints all the same.
    assert "Gericht 1" in _bound(_folder(tmp_path, [_recipe(1, photo=src)])).pages[2].extract_text()


def test_transparent_picture_stands_on_white_paper(tmp_path: Path) -> None:
    Image.new("RGBA", (40, 30), (0, 0, 0, 0)).save(tmp_path / "clear.png")
    files = BookFiles({"/p/clear.png": str(tmp_path / "clear.png")}, tmp_path)
    assert files.width("/p/clear.png") == 40
    with Image.open(tmp_path / "0.jpg") as printed:
        assert min(low for low, _ in printed.getextrema()) > 250


@pytest.mark.parametrize("name", ["Weihnachtskochbuch", "Familienrezeptesammlung", "W" * 60])
def test_long_words_stay_inside_the_margins(tmp_path: Path, name: str) -> None:
    word = "Quellwasserkartoffelstärkemehlersatz" * 3
    address = "https://example.org/" + "a1b2c3d4" * 16
    recipe = (
        '<article class="menu-paper menu-recipe"><div class="menu-paper__main">'
        f'<h2 class="menu-recipe__title">{word}</h2><div class="menu-recipe__body">'
        '<section class="menu-recipe__ingredients"><ul><li><span class="amount-line">'
        f'<span class="amount-line__qty">200 g</span><span class="amount-line__name">{word}</span>'
        f'</span><small class="menu-recipe__note">{word}</small></li></ul></section>'
        f'<section class="menu-recipe__steps"><ol><li>{address}</li></ol>'
        f'</section></div><section class="cookbook-note"><p>{word}</p></section></div></article>'
    )
    dedication = f'<p class="cookbook-cover__dedication">{address}</p>'
    cover = COVER.replace("Buch", name).replace("</section>", f"{dedication}</section>")
    book = json.loads((_folder(tmp_path, []) / "sheets.json").read_text(encoding="utf-8"))
    binder = book_pdf.Binder(book, BookFiles(FONTS, tmp_path), tmp_path)
    for sheet in (cover, recipe):
        for page in binder._set([binder._boxed(sheet)]).pages:
            box = page._page_box
            edge = box.content_box_x() + box.width
            texts = [b for b in box.children[0].descendants() if hasattr(b, "text")]
            assert texts
            assert max(b.position_x + b.width for b in texts) <= edge + 1


@pytest.mark.parametrize(
    ("name", "size", "options", "shown"),
    [
        ("a.png", (5000, 4000), {}, True),
        ("a.png", (5100, 4000), {}, False),
        ("a.webp", (2500, 2000), {}, True),
        ("a.webp", (2550, 2000), {}, False),
        ("a.jpg", (6000, 4000), {}, True),
        ("a.jpg", (6000, 4000), {"progressive": True}, False),
    ],
)
def test_only_photos_the_machine_can_decode_are_printed(
    tmp_path: Path, name: str, size: tuple[int, int], options: dict[str, bool], shown: bool
) -> None:
    Image.new("RGB", size, "teal").save(tmp_path / name, **options)
    files = BookFiles({f"/p/{name}": str(tmp_path / name)}, tmp_path)
    assert files.width(f"/p/{name}") == (min(size[0], book_pdf.MAX_PIXELS) if shown else 0)


def test_note_pages_follow_the_finished_book_not_the_estimate(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    counted = book_pdf.Binder._counted
    # As if the contents had grown by a page once their page numbers were in.
    monkeypatch.setattr(
        book_pdf.Binder, "_counted", lambda b, s: (s, counted(b, s)[1] - ("contents" in s))
    )
    # Photos of their own: the second layout must not lose them to the clean-up of the first.
    files = {f"/p/{n}.jpg": _photo(tmp_path / f"{n}.jpg", 1500 + n, 1000) for n in range(1, 16)}
    recipes = [_recipe(n, photo=f"/p/{n}.jpg") for n in range(1, 16)]
    book = _bound(_folder(tmp_path, recipes, files))
    assert len(book.pages) == 20
    recipe_pages = book.pages[2:17]
    assert [page.get_contents().get_data().count(b" Do") for page in recipe_pages] == [1] * 15
    printed = {p.idnum for page in recipe_pages for p in _pictures(page)}
    assert len(printed) == 15


def test_page_numbers_in_narrow_contents_stay_in_one_piece(tmp_path: Path) -> None:
    folder = _folder(tmp_path, [_recipe(n) for n in range(1, 21)])
    book = json.loads((folder / "sheets.json").read_text(encoding="utf-8"))
    title = "Ofenkartoffeln mit Kräuterquark und Gurkensalat nach Grossmutters Art"
    book["sheets"][1] = _contents(20, title, two=True)
    (folder / "sheets.json").write_text(json.dumps(book), encoding="utf-8")
    text = _bound(folder).pages[1].extract_text().split()
    assert {str(page) for page in range(3, 23)} <= set(text)


def test_gigantic_photo_does_not_cost_the_book(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    files = {"/p/huge.png": _photo(tmp_path / "huge.png", 200, 200)}
    monkeypatch.setattr(Image, "MAX_IMAGE_PIXELS", 10_000)
    folder = _folder(tmp_path, [_recipe(1, photo="/p/huge.png")], files)
    assert "Gericht 1" in _bound(folder, skipped=1).pages[2].extract_text()


def test_unreadable_photo_does_not_cost_the_book(tmp_path: Path) -> None:
    (tmp_path / "broken.jpg").write_bytes(b"\xff\xd8\xff nonsense")
    files = {"/p/broken.jpg": str(tmp_path / "broken.jpg")}
    # Twice in the book, once missing.
    recipes = [_recipe(n, photo="/p/broken.jpg") for n in (1, 2)]
    folder = _folder(tmp_path, recipes, files)
    assert "Gericht 1" in _bound(folder, skipped=1).pages[2].extract_text()
    assert not (folder / "photos").exists()


@pytest.mark.parametrize("kept", [0.02, 0.5])
def test_photo_cut_off_halfway_is_counted(tmp_path: Path, kept: float) -> None:
    whole = tmp_path / "whole.jpg"
    Image.effect_noise((1500, 1000), 80).convert("RGB").save(whole)
    data = whole.read_bytes()
    cut = tmp_path / "cut.jpg"
    cut.write_bytes(data[: int(len(data) * kept)])
    folder = _folder(tmp_path, [_recipe(1, photo="/p/cut.jpg")], {"/p/cut.jpg": str(cut)})
    page = _bound(folder, skipped=1).pages[2]
    assert "Gericht 1" in page.extract_text()
    assert not _pictures(page)


@pytest.mark.parametrize("name", ["a.png", "a.webp"])
def test_photo_with_a_broken_exif_block_does_not_cost_the_book(tmp_path: Path, name: str) -> None:
    Image.new("RGB", (60, 40), "teal").save(tmp_path / name, exif=b"Exif\0\0no tiff header")
    files = {f"/p/{name}": str(tmp_path / name)}
    folder = _folder(tmp_path, [_recipe(1, photo=f"/p/{name}")], files)
    assert "Gericht 1" in _bound(folder, skipped=1).pages[2].extract_text()


def test_colours_are_those_of_the_app() -> None:
    tokens = (WWWROOT / "css" / "tokens.css").read_text(encoding="utf-8")
    styles = Path(book_pdf.__file__).with_name("book.css").read_text(encoding="utf-8")
    looks = dict(re.findall(r"\.menu-look--(\w+) \{ --accent: (#\w+); \}", styles))
    assert looks == dict(re.findall(r"--paper-(\w+):\s*(#\w+);", tokens))
    accent = re.search(r"--accent-blueberry:\s*light-dark\((#\w+)", tokens)
    assert accent
    assert f"body {{\n    --accent: {accent[1]};" in styles
