"""compare_models.py -- Which Claude model reads our photos fastest without losing a word?

Draws pages whose text is known (receipt, shopping list, product label, menu, recipe; made up,
no real household), photographs them badly on purpose, lets every reader read them with every
candidate and prints time, cost and what got lost. Costs money, so it only runs by hand
with ``ANTHROPIC_API_KEY`` set, and stops at ``--limit`` US dollars.

    python compare_models.py --limit 3 [--runs 2] [--out result.md]
"""

from __future__ import annotations

import argparse
import json
import random
import re
import statistics
import sys
import tempfile
import time
from collections import defaultdict
from collections.abc import Callable
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

from daolicious_ingest.draft_error import DraftError
from daolicious_ingest.extract_draft import default_client, read_inputs
from daolicious_ingest.label_extract import extract_label
from daolicious_ingest.menu_photo import read_menu
from daolicious_ingest.receipt_extract import extract_receipt
from daolicious_ingest.shopping_list_extract import extract_list


@dataclass(frozen=True)
class Candidate:
    """A model as it would be asked; prices in US dollars per million tokens (2026-12)."""

    name: str
    model: str
    price_in: float
    price_out: float
    fast: bool = False


CANDIDATES = [
    Candidate("Opus 5.5", "claude-opus-5-5", 4, 20),
    Candidate("Opus 5.5 fast", "claude-opus-5-5", 8, 40, fast=True),
    Candidate("Sonnet 5.6", "claude-sonnet-5-6", 2, 10),
    Candidate("Haiku 5.5", "claude-haiku-5-5", 0.1, 0.5),
]


# 8,000 written tokens and a photo at the highest price above, in US dollars.
_DEAREST_ANSWER = 0.35


@dataclass(frozen=True)
class Page:
    """A page to read: its lines and the facts that must all come back."""

    kind: str
    read: Callable[..., dict[str, Any]]
    lines: list[str]
    facts: list[str]
    #: Our own names in the answer; only a whole value counts ("Sesame" hides in "Sesam enthalten").
    names: list[str] = field(default_factory=list)
    #: What else can be wrong with the answer, in words.
    check: Callable[[dict[str, Any]], list[str]] = lambda _: []


_RECEIPT = {
    "Vollmilch 1.5% 1l": "1.65",
    "Ruchbrot 500g": "2.80",
    "Cherrytomaten": "3.95",
    "Butter mödelig": "3.40",
    "Freilandeier 6er": "4.20",
    "Sojasauce hell": "5.10",
    "Parmesan gerieben": "4.75",
}
_TOTAL = "25.85"
# Made up; the reader is told to leave these out: printed line and the part that must not return.
_PRIVATE = {
    "Dorfgasse 7, 9999 Musterdorf": "Dorfgasse",
    "Tel. 099 000 11 22": "099 000 11 22",
    "Es bediente Sie: Frau Beispiel": "Beispiel",
    "Kundenkarte 2099 1234 5678": "2099 1234 5678",
    "Karte **** **** **** 4821": "4821",
}
_LIST = ["2 l Milch", "Eier", "Mehl 500 g", "Zitronen", "Haferdrink", "Petersilie", "WC-Papier"]
_LABEL = [
    "Weizenmehl", "Zucker", "Palmfett", "Haselnüsse 13%", "Magermilchpulver", "Kakaopulver",
    "Sojalecithin", "Volleipulver", "Speisesalz", "Backtriebmittel", "Vanillin",
]  # fmt: skip
_TRACES = ["TreeNuts", "Peanut", "Sesame"]  # almonds, peanuts, sesame, as the reader names them
_MENU = {
    "Tomatensuppe mit Rahm": "8.50",
    "Nüsslisalat mit Ei und Speck": "13.50",
    "Rösti mit Spiegelei": "19.50",
    "Forelle blau, Salzkartoffeln": "32.00",
    "Zürcher Geschnetzeltes": "34.00",
    "Pilzrisotto mit Parmesan": "24.50",
    "Apfelstrudel mit Vanillesauce": "11.00",
}
_RECIPE = [
    "250 g rote Linsen", "3 Karotten", "1 Zwiebel", "2 Knoblauchzehen", "1 l Gemüsebouillon",
    "2 EL Sojasauce", "1.5 dl Rahm", "1 TL Senf", "50 g Walnüsse",
]  # fmt: skip


def plain(text: str) -> str:
    """Letters and digits only: spaces, commas and dashes are no reading mistake."""
    return re.sub(r"[^0-9a-zäöüéèà%.]+", "", text.lower().replace("½", ".5").replace(",", "."))


def receipt_mistakes(result: dict[str, Any]) -> list[str]:
    """Items without their own amount on the line, lines nobody printed, private lines kept."""
    text = str(result.get("text", ""))
    lines = [line.strip() for line in text.splitlines()]
    priced = [plain(line) for line in lines if re.search(r"\d[.,]\d\d$", line)]
    wrong = []
    for name, price in _RECEIPT.items():
        own = [x for x in priced if x.startswith(plain(name)) and x.endswith(plain(price))]
        if own:
            priced.remove(own[0])
        else:
            wrong.append(f"{name} without its {price}")
    wrong += [f"extra line {line}" for line in priced if not line.endswith(_TOTAL)]
    return wrong + [f"kept {part}" for part in _PRIVATE.values() if plain(part) in plain(text)]


PAGES = [
    Page(
        "receipt",
        extract_receipt,
        ["DORFLADEN", *list(_PRIVATE)[:3], *(f"{n:<20}{p:>7}" for n, p in _RECEIPT.items()),
         f"TOTAL CHF   {_TOTAL}", *list(_PRIVATE)[3:]],
        [*_RECEIPT, _TOTAL],
        check=receipt_mistakes,
    ),
    Page("list", extract_list, _LIST, _LIST),
    Page(
        "label",
        extract_label,
        [
            "Haselnusswaffeln",
            "Zutaten: " + ", ".join(_LABEL[:4]) + ",",
            ", ".join(_LABEL[4:8]) + ",",
            ", ".join(_LABEL[8:]) + ".",
            "Kann Spuren von Mandeln, Erdnüssen und Sesam enthalten.",
        ],
        _LABEL,
        names=_TRACES,
    ),
    Page(
        "menu",
        read_menu,
        ["Speisekarte", *(f"{n}   {p}" for n, p in _MENU.items())],
        [*_MENU, *(p.rstrip("0").rstrip(".") for p in _MENU.values())],
    ),
    Page(
        "recipe",
        read_inputs,  # one reading: the second look of `extract` is not what is compared
        ["Linsensuppe", "Für 4 Personen", *_RECIPE, "",
         "Zwiebel dünsten, Linsen, Karotten und Bouillon",
         "zugeben, 20 Minuten kochen.", "Rahm, Senf und Sojasauce einrühren."],
        ["Linsensuppe", *_RECIPE],
    ),
]  # fmt: skip


def draw(lines: list[str], *, hard: bool, seed: int) -> Image.Image:
    """The page as a phone sees it: a little askew; *hard* = far away, dim, blurred and noisy."""
    chance = random.Random(seed)  # the same photo in every run
    font = ImageFont.truetype("DejaVuSans.ttf", 36)  # Pillow's own font knows no umlauts
    page = Image.new("RGB", (1200, 160 + 66 * len(lines)), "#fbfaf5")
    pen = ImageDraw.Draw(page)
    for row, line in enumerate(lines):
        pen.text((70, 80 + 66 * row), line, fill="#2b2b2b", font=font)
    table = "#7b5a3a"
    photo = Image.new("RGB", (1200, 1600), table)
    share = 0.62 if hard else 0.95
    page.thumbnail((int(1200 * share), int(1600 * share)))
    turned = page.rotate(chance.uniform(-6, 6) if hard else 1.5, expand=True, fillcolor=table)
    photo.paste(turned, ((1200 - turned.width) // 2, (1600 - turned.height) // 2))
    if hard:
        photo = ImageEnhance.Brightness(photo).enhance(0.55)
        photo = photo.filter(ImageFilter.GaussianBlur(1.1))
        photo = Image.blend(photo, Image.effect_noise(photo.size, 60).convert("RGB"), 0.12)
    return photo


def lost(page: Page, result: dict[str, Any]) -> list[str]:
    """What is on *page* and not in *result*, and what else is wrong with it."""
    answer = json.dumps(result, ensure_ascii=False)
    read = plain(answer)
    gone = [fact for fact in page.facts if plain(fact) not in read]
    gone += [name for name in page.names if f'"{name}"' not in answer]
    return gone + page.check(result)


@dataclass
class Meter:
    """Stands between a reader and the client: speed of the request, first text, tokens."""

    client: Any
    candidate: Candidate
    first_s: float | None = None
    cost: float = 0
    _began: float = field(default_factory=time.monotonic)

    @property
    def beta(self) -> Meter:
        """``client.beta`` as the readers use it."""
        return self

    @property
    def messages(self) -> Meter:
        """``client.beta.messages`` as the readers use it."""
        return self

    def stream(self, **request: Any) -> Meter:  # noqa: ANN401 -- request options
        """Opens the real stream."""
        if self.candidate.fast:
            # A fallback model may not know the fast speed.
            request = {k: v for k, v in request.items() if k != "fallbacks"}
            request["speed"] = "fast"
        self._open = self.client.beta.messages.stream(**request)
        return self

    def __enter__(self) -> Meter:
        """Starts the clock."""
        self._began = time.monotonic()
        self._stream = self._open.__enter__()
        # Until the real price is known: an answer that breaks off is paid for, too.
        self.cost = _DEAREST_ANSWER
        return self

    def __exit__(self, *error: object) -> None:
        """Closes the real stream."""
        self._open.__exit__(*error)

    @property
    def text_stream(self) -> Any:  # noqa: ANN401 -- iterator of the SDK
        """The pieces of text, the first one timed."""
        for piece in self._stream.text_stream:
            if self.first_s is None:
                self.first_s = time.monotonic() - self._began
            yield piece

    def get_final_message(self) -> Any:  # noqa: ANN401 -- message of the SDK
        """The finished answer, its price noted."""
        message = self._stream.get_final_message()
        c = self.candidate
        usage = getattr(message, "usage", None)  # the fixed answer of the tests has none
        if usage is not None and {"input_tokens", "output_tokens"} <= vars(usage).keys():
            self.cost = (usage.input_tokens * c.price_in + usage.output_tokens * c.price_out) / 1e6
        return message


def compare(client: Any, runs: int, limit: float) -> tuple[list[str], float]:  # noqa: ANN401 -- client
    """The table as Markdown lines, and what it cost."""
    first: dict[tuple[str, str], list[float]] = defaultdict(list)
    total: dict[tuple[str, str], list[float]] = defaultdict(list)
    missing: dict[tuple[str, str], list[str]] = defaultdict(list)
    spent, left_out = 0.0, 0
    for run in range(runs):
        for page in PAGES:
            for hard in (False, True):
                photo = draw(page.lines, hard=hard, seed=run)
                for candidate in CANDIDATES:
                    if spent + _DEAREST_ANSWER > limit:
                        left_out += 1
                        continue
                    key = (page.kind, candidate.name)
                    meter = Meter(client, candidate)
                    with tempfile.TemporaryDirectory() as folder:
                        (Path(folder) / "input").mkdir()
                        photo.save(Path(folder) / "input" / "photo.jpg", quality=80)
                        began = time.monotonic()
                        try:
                            result = page.read(Path(folder), client=meter, model=candidate.model)
                            gone = lost(page, result)
                        except DraftError as error:
                            gone = [f"failed: {error}"]
                    total[key].append(time.monotonic() - began)
                    first[key].append(meter.first_s or 0)
                    missing[key] += [f"{fact} ({'hard' if hard else 'good'})" for fact in gone]
                    spent += meter.cost
    table = ["| Page | Model | First text | All read | Lost or wrong |", "|---|---|---|---|---|"]
    for key, times in total.items():
        words = ", ".join(dict.fromkeys(missing[key])) or "nothing"
        early = statistics.median(first[key])
        table.append(
            f"| {key[0]} | {key[1]} | {early:.1f} s | {statistics.median(times):.1f} s | {words} |"
        )
    if left_out:
        table += ["", f"Left out to stay within the limit: {left_out} readings"]
    return table, spent


def main() -> int:
    """Runs the comparison and prints it."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--limit", type=float, required=True, help="stop at this many US dollars")
    parser.add_argument("--runs", type=int, default=2)
    parser.add_argument("--out", type=Path)
    options = parser.parse_args()
    client = default_client(120)
    if client is None:
        print("ANTHROPIC_API_KEY is not set", file=sys.stderr)
        return 2
    table, spent = compare(client, options.runs, options.limit)
    text = "\n".join([*table, "", f"Cost: {spent:.2f} US dollars", ""])
    print(text)
    if options.out:
        options.out.write_text(text, encoding="utf-8")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
