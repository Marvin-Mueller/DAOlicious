"""extract_draft.py -- Turn photos, PDFs, pasted text or a social post into a recipe draft.

The draft (title, ingredient lines, steps) is shown to the person on a review
page before anything is rated or stored (ADR 0011). Saving the reviewed draft
goes through ``import_draft`` and the normal pipeline.

Design constraints (CLAUDE.md, ADR 0001/0011):
  - Ingest only: runs as a background job, never in the runtime read path.
  - One Claude request per draft; photos are shrunk first (fewer tokens),
    sizes and counts are capped. Without ``ANTHROPIC_API_KEY`` it reports
    ``llm_off`` and does nothing.
  - Instagram/TikTok captions come from oEmbed (``social_caption``), never from
    scraping. Instagram's oEmbed gives no caption today: ``no_caption_instagram`` asks
    for screenshots, which come back as photos with the link kept as the source.
  - The client is injectable; tests never call the API.

CLI (used by the web app)::

    python -m daolicious_ingest.extract_draft --dir <draft folder>

The folder holds ``input/`` (uploaded files), optional ``text.txt`` and
``url.txt``, or ``generate.json`` for a recipe drafted from leftovers
(``generate_draft``) or as a tolerable version of a missed dish (``bring_back``).
A read draft with ``units.txt`` is converted again for the
measuring convention the person picked (``draft_units``). A folder with ``kind.txt`` =
``receipt`` is a receipt photo or PDF instead (``receipt_extract``, ADR 0030); it writes
``receipt.json``; ``kind.txt`` = ``label`` is a product label photo (``label_extract``,
ADR 0032) and writes ``label.json``; ``kind.txt`` = ``design`` is the description of a menu design
(``menu_design``) and writes ``design.json``; ``kind.txt`` = ``plate`` is a photo of a meal
(``plate_photo``). On success ``draft.json`` is written next to the
inputs and ``Draft: ok`` printed; on failure ``Error-Code: <code>`` and exit code 1.
"""

from __future__ import annotations

import argparse
import base64
import io
import json
import os
import sys
import time
from collections.abc import Callable
from pathlib import Path
from types import SimpleNamespace
from typing import Any

from daolicious_ingest import bring_back, draft_units, generate_draft
from daolicious_ingest.llm_role import DEFAULT_MODEL
from daolicious_ingest.llm_translate import GERMAN_METRIC_RULES, SOURCE_LANGUAGE, language_code
from daolicious_ingest.logs import get_logger
from daolicious_ingest.recipe_build import build_recipe_dict
from daolicious_ingest.score_bridge import ScoreBridgeError, score_recipe
from daolicious_ingest.servings import parse_servings
from daolicious_ingest.social_caption import (
    SocialPost,
    caption_is_usable,
    fetch_social_post,
    is_instagram_url,
)

_log = get_logger(__name__)

MAX_FILES = 6
MAX_FILE_BYTES = 15 * 1024 * 1024
MAX_IMAGE_EDGE = 1568  # Claude's sweet spot: larger images only cost more tokens
MAX_TEXT_CHARS = 20_000
_API_IMAGE_LIMIT = 5 * 1024 * 1024
_REQUEST_TIMEOUT_S = 90.0
#: A dish draft is corrected only when the first answer came this fast: both requests
#: have to fit into the web app's time limit for the job (``ExtractTimeoutSeconds``).
_REVISE_WITHIN_S = 60.0

_IMAGE_TYPES = {".jpg": "image/jpeg", ".jpeg": "image/jpeg", ".png": "image/png",
                ".webp": "image/webp", ".gif": "image/gif", ".heic": "image/heic"}  # fmt: skip

_SYSTEM_PROMPT = f"""\
You transcribe recipes from photos, scans, PDFs and social media captions into \
a structured draft. A person checks the draft before it is saved, and an \
allergy/intolerance filter reads every ingredient line in German, so accuracy \
matters more than completeness.

Rules:
{GERMAN_METRIC_RULES}
- source_language: the ISO 639-1 code of the language the source is written in ("de", "en").
- unit_origin: the measuring convention you converted with: "us", "uk", "au" (Australia, \
New Zealand, Canada), "in" (India), "jp", or "none" when nothing needed converting.
- source_ingredients: when you converted any measure, every ingredient line as the source \
writes it, in its own language and order; else an empty list.
- Otherwise keep the source's wording. One ingredient per line: amount, unit, \
ingredient ("200 g Sahne", "1 Prise Salz"). Split lines that name several ingredients. \
Keep notes such as "oder Kokosmilch" in the line.
- Never invent ingredients, amounts or steps. If something is unreadable, \
write your best reading and list that line in "uncertain".
- Steps in order, one step per entry, without numbering.
- Times in minutes only when the source states them, else null.
- servings: number of portions or people the amounts are for ("Für 4 Personen" -> 4), \
only when the source states it, else null. A yield in pieces ("12 Stück") is null.
- Hashtags, greetings and calls to follow are not part of the recipe.
- If the material holds no recipe at all, set is_recipe to false."""

_OUTPUT_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "is_recipe": {"type": "boolean"},
        "title": {"type": "string"},
        "ingredients": {"type": "array", "items": {"type": "string"}},
        "instructions": {"type": "array", "items": {"type": "string"}},
        "prep_time_minutes": {"type": ["integer", "null"]},
        "cook_time_minutes": {"type": ["integer", "null"]},
        "total_time_minutes": {"type": ["integer", "null"]},
        "servings": {"type": ["integer", "null"]},
        "uncertain": {"type": "array", "items": {"type": "string"}},
        "source_language": {"type": "string"},
        "unit_origin": {"type": "string", "enum": ["us", "uk", "au", "in", "jp", "none"]},
        "source_ingredients": {"type": "array", "items": {"type": "string"}},
    },
    "required": [
        "is_recipe",
        "title",
        "ingredients",
        "instructions",
        "prep_time_minutes",
        "cook_time_minutes",
        "total_time_minutes",
        "servings",
        "uncertain",
        "source_language",
        "unit_origin",
        "source_ingredients",
    ],
    "additionalProperties": False,
}


_DISH_SCHEMA: dict[str, Any] = {
    **_OUTPUT_SCHEMA,
    "properties": {
        **_OUTPUT_SCHEMA["properties"],
        "changes": {"type": "array", "items": {"type": "string"}},
    },
    "required": [*_OUTPUT_SCHEMA["required"], "changes"],
}


class DraftError(Exception):
    """A failure the web app explains with a sentence (``code``)."""

    def __init__(self, code: str, detail: str = "") -> None:
        super().__init__(detail or code)
        self.code = code


# --- Inputs -------------------------------------------------------------------


def shrink_image(data: bytes) -> tuple[bytes, str]:
    """Return a JPEG at most ``MAX_IMAGE_EDGE`` px on the long edge.

    Images Pillow cannot open (e.g. HEIC without plugin) are passed through
    when the API accepts their type and size, else ``unsupported_file``.
    """
    from PIL import Image, ImageOps  # noqa: PLC0415 -- heavy import only when needed

    try:
        with Image.open(io.BytesIO(data)) as opened:
            image = ImageOps.exif_transpose(opened).convert("RGB")
    except OSError as exc:
        raise DraftError("unsupported_file", str(exc)) from exc
    image.thumbnail((MAX_IMAGE_EDGE, MAX_IMAGE_EDGE))
    out = io.BytesIO()
    image.save(out, format="JPEG", quality=85, optimize=True)
    return out.getvalue(), "image/jpeg"


def file_blocks(paths: list[Path]) -> list[dict[str, Any]]:
    """Claude content blocks for uploaded images and PDFs (PDFs first, then images)."""
    if len(paths) > MAX_FILES:
        raise DraftError("too_large", f"at most {MAX_FILES} files")
    blocks: list[dict[str, Any]] = []
    for path in sorted(paths):
        data = path.read_bytes()
        if len(data) > MAX_FILE_BYTES:
            raise DraftError("too_large", path.name)
        suffix = path.suffix.lower()
        if suffix == ".pdf" or data[:5] == b"%PDF-":
            source = {"type": "base64", "media_type": "application/pdf"}
            blocks.append({"type": "document", "source": {**source, "data": _b64(data)}})
        elif suffix in _IMAGE_TYPES:
            image, media_type = shrink_image(data)
            if len(image) > _API_IMAGE_LIMIT:
                raise DraftError("too_large", path.name)
            source = {"type": "base64", "media_type": media_type}
            blocks.append({"type": "image", "source": {**source, "data": _b64(image)}})
        else:
            raise DraftError("unsupported_file", path.name)
    return blocks


def _b64(data: bytes) -> str:
    return base64.b64encode(data).decode("ascii")


def build_content(
    files: list[dict[str, Any]], text: str, post: SocialPost | None
) -> list[dict[str, Any]]:
    """User message: files first, then the text the person or the platform gave."""
    parts: list[str] = []
    if post is not None and post.caption:
        by = f" by {post.author}" if post.author else ""
        parts.append(f"Caption of the post{by} ({post.url}):\n{post.caption}")
    if text:
        parts.append(f"Text:\n{text[:MAX_TEXT_CHARS]}")
    parts.append("Turn this into the recipe draft.")
    return [*files, {"type": "text", "text": "\n\n".join(parts)}]


# --- Claude -------------------------------------------------------------------


def ask_claude(  # noqa: PLR0913 -- keyword-only request options
    client: Any,  # noqa: ANN401 -- anthropic client, duck-typed for tests
    model: str,
    content: list[dict[str, Any]],
    *,
    system: str = _SYSTEM_PROMPT,
    schema: dict[str, Any] | None = None,
    max_tokens: int = 8000,
) -> dict[str, Any]:
    """One request; returns the parsed fields or raises ``DraftError``.

    *system*, *schema* and *max_tokens* default to the recipe draft (one recipe); the menu
    photo passes its own, sized for a menu of many dishes.
    """
    import anthropic  # noqa: PLC0415 -- only needed with a key

    try:
        response = client.beta.messages.create(
            model=model,
            max_tokens=max_tokens,
            system=system,
            messages=[{"role": "user", "content": content}],
            output_config={
                "effort": "low",
                "format": {"type": "json_schema", "schema": schema or _OUTPUT_SCHEMA},
            },
            betas=["server-side-fallback-2026-07-01"],
            fallbacks="default",
        )
    except anthropic.APIError as exc:
        raise DraftError("llm_failed", f"{type(exc).__name__}: {exc}") from exc

    if response.stop_reason != "end_turn":
        raise DraftError("llm_failed", f"stop_reason={response.stop_reason}")
    text = next((b.text for b in response.content if b.type == "text"), "")
    try:
        data: dict[str, Any] = json.loads(text)
    except json.JSONDecodeError as exc:
        raise DraftError("llm_failed", "answer is not JSON") from exc
    return data


def _clean_lines(values: Any) -> list[str]:  # noqa: ANN401 -- JSON value
    if not isinstance(values, list):
        return []
    return [str(v).strip() for v in values if str(v).strip()]


def _minutes(value: Any) -> int | None:  # noqa: ANN401 -- JSON value
    return value if isinstance(value, int) and not isinstance(value, bool) and value > 0 else None


def to_draft(answer: dict[str, Any], kind: str, post: SocialPost | None) -> dict[str, Any]:
    """Normalise Claude's answer into the draft contract (see module docstring)."""
    ingredients = _clean_lines(answer.get("ingredients"))
    title = str(answer.get("title") or "").strip()
    if not answer.get("is_recipe") or not ingredients:
        raise DraftError("not_recipe")
    # The convention the measures were converted with, and the source's own lines, so the
    # person can correct a wrong guess on the review page (draft_units).
    origin = draft_units.unit_origin(answer.get("unit_origin"))
    source_lines = _clean_lines(answer.get("source_ingredients")) if origin else []
    return {
        "title": title,
        "ingredients": ingredients,
        "instructions": _clean_lines(answer.get("instructions")),
        "prep_time_minutes": _minutes(answer.get("prep_time_minutes")),
        "cook_time_minutes": _minutes(answer.get("cook_time_minutes")),
        "total_time_minutes": _minutes(answer.get("total_time_minutes")),
        "servings": parse_servings(answer.get("servings")),
        "uncertain": _clean_lines(answer.get("uncertain")),
        # Read in another language and written in German with metric measures (ADR 0080).
        "translated_from": _foreign_language(answer.get("source_language")),
        "unit_origin": origin if source_lines else None,
        "source_ingredients": source_lines,
        "source_kind": kind,
        "source_url": post.url if post is not None else "",
        "image_url": post.thumbnail_url if post is not None else None,
    }


def _foreign_language(value: Any) -> str | None:  # noqa: ANN401 -- JSON value
    """The source's language when it is not German ("en-US" -> "en"), else None."""
    code = language_code(value)
    return code if code and code != SOURCE_LANGUAGE else None


# --- Orchestration ------------------------------------------------------------


def extract(
    draft_dir: Path,
    *,
    client: Any = None,  # noqa: ANN401 -- anthropic client or test double
    model: str = DEFAULT_MODEL,
    fetch_post: Callable[[str], SocialPost] | None = None,
) -> dict[str, Any]:
    """Read the inputs in *draft_dir*, ask Claude once and write ``draft.json``."""
    if (draft_dir / "generate.json").is_file():
        return _generate(draft_dir, client, model)
    if (origin := draft_units.requested(draft_dir)) and (draft_dir / "draft.json").is_file():
        return draft_units.reconvert(draft_dir, origin, client=client, model=model)
    inputs = sorted((draft_dir / "input").glob("*")) if (draft_dir / "input").is_dir() else []
    text = _read(draft_dir / "text.txt")
    url = _read(draft_dir / "url.txt")

    post: SocialPost | None = None
    if url:
        try:
            post = (fetch_post if fetch_post is not None else fetch_social_post)(url)
        except OSError as exc:  # private post, unknown link, network, bad JSON
            _log.warning("oEmbed failed: %s", exc)
            post = SocialPost(url=url, caption="")
        except ValueError as exc:  # unsafe link or not an Instagram/TikTok post
            raise DraftError("invalid_url", str(exc)) from exc
        if not caption_is_usable(post.caption) and not text and not inputs:
            # Instagram gives no caption at all: screenshots of it are the way (photo reading).
            raise DraftError("no_caption_instagram" if is_instagram_url(url) else "no_caption")
    if not inputs and not text and post is None:
        raise DraftError("not_recipe", "nothing to read")
    if client is None:
        raise DraftError("llm_off")

    kind = "photo" if inputs else ("social" if post is not None else "text")
    content = build_content(file_blocks(inputs), text, post)
    draft = to_draft(ask_claude(client, model, content), kind, post)
    _write(draft_dir, draft)
    return draft


def _generate(draft_dir: Path, client: Any, model: str) -> dict[str, Any]:  # noqa: ANN401 -- client
    """Leftovers or a missed dish: ``generate.json``, draft marked ``generated``."""
    if bring_back.is_bring_back(draft_dir / "generate.json"):
        return _bring_back(draft_dir, client, model)
    try:
        request = generate_draft.read_request(draft_dir / "generate.json")
    except generate_draft.GenerateError as exc:
        raise DraftError("no_dish", str(exc)) from exc
    if client is None:
        raise DraftError("llm_off")
    content = [{"type": "text", "text": generate_draft.build_prompt(request)}]
    answer = ask_claude(client, model, content, system=generate_draft.SYSTEM_PROMPT)
    servings = answer.get("servings") or request["servings"]
    try:
        draft = to_draft({**answer, "servings": servings}, "generated", None)
    except DraftError as exc:  # no sensible dish from these ingredients
        raise DraftError("no_dish") from exc
    _write(draft_dir, draft)
    return draft


def _bring_back(draft_dir: Path, client: Any, model: str) -> dict[str, Any]:  # noqa: ANN401 -- client
    """A missed dish: one request, and a second one when the rating finds clashing lines."""
    try:
        request = bring_back.read_request(draft_dir / "generate.json")
    except generate_draft.GenerateError as exc:
        raise DraftError("no_version", str(exc)) from exc
    if client is None:
        raise DraftError("llm_off")

    def ask(prompt: str) -> dict[str, Any]:
        content = [{"type": "text", "text": prompt}]
        answer = ask_claude(
            client, model, content, system=bring_back.SYSTEM_PROMPT, schema=_DISH_SCHEMA
        )
        servings = answer.get("servings") or request["servings"]
        try:
            draft = to_draft({**answer, "servings": servings}, "generated", None)
        except DraftError as exc:
            raise DraftError("no_version") from exc
        return {**draft, "changes": bring_back.change_lines(answer)}

    started = time.monotonic()
    draft = ask(bring_back.build_prompt(request))
    if request["avoid"] and time.monotonic() - started < _REVISE_WITHIN_S:
        try:
            draft = bring_back.improve(request, draft, _rate_draft, ask)
        except (DraftError, ScoreBridgeError, OSError, ValueError) as exc:
            # The first draft stands: the person checks it, and saving rates it anyway.
            _log.warning("Draft not corrected: %s", exc)
    _write(draft_dir, draft)
    return draft


def _rate_draft(draft: dict[str, Any]) -> dict[str, Any]:
    """The stored flags the draft would get (heuristic roles, nothing is written)."""
    raw = {
        "title": draft["title"],
        "source_url": "manual",
        "ingredients": draft["ingredients"],
        "instructions": draft["instructions"],
        "servings": draft["servings"],
    }
    return score_recipe(build_recipe_dict("manual", "draft", raw, None, None))


def _write(draft_dir: Path, draft: dict[str, Any]) -> None:
    text = json.dumps(draft, ensure_ascii=False, indent=2)
    (draft_dir / "draft.json").write_text(text, encoding="utf-8")


def _read(path: Path) -> str:
    return path.read_text(encoding="utf-8").strip() if path.is_file() else ""


def default_client(timeout_s: float = _REQUEST_TIMEOUT_S) -> Any:  # noqa: ANN401 -- anthropic.Anthropic or None
    """Claude client when ``ANTHROPIC_API_KEY`` is set, else None (*timeout_s* per request).

    ``DAOLICIOUS_LLM_FIXTURE`` (end-to-end tests only) names a JSON file with a fixed
    answer; then no request leaves the machine.
    """
    fixture = os.environ.get("DAOLICIOUS_LLM_FIXTURE", "").strip()
    if fixture:
        return FixtureClient(json.loads(Path(fixture).read_text(encoding="utf-8")))
    key = os.environ.get("ANTHROPIC_API_KEY", "").strip()
    if not key:
        return None
    import anthropic  # noqa: PLC0415

    return anthropic.Anthropic(api_key=key, timeout=timeout_s, max_retries=1)


class FixtureClient:
    """Answers every request with one fixed draft, shaped like the Messages API (E2E)."""

    def __init__(self, answer: dict[str, Any]) -> None:
        self._answer = answer
        self.beta = SimpleNamespace(messages=SimpleNamespace(create=self._create))

    def _create(self, **_: Any) -> Any:  # noqa: ANN401 -- duck-typed response
        block = SimpleNamespace(type="text", text=json.dumps(self._answer, ensure_ascii=False))
        return SimpleNamespace(stop_reason="end_turn", content=[block])


def main(argv: list[str] | None = None) -> int:
    """CLI entry point; returns the exit code."""
    parser = argparse.ArgumentParser(prog="python -m daolicious_ingest.extract_draft")
    parser.add_argument("--dir", required=True, help="Draft folder (input/, text.txt, url.txt)")
    args = parser.parse_args(argv)
    model = os.environ.get("DAOLICIOUS_LLM_MODEL", "").strip() or DEFAULT_MODEL
    folder = Path(args.dir)
    try:
        kind = _read(folder / "kind.txt")
        if kind == "receipt":
            # Imported here: receipt_extract imports this module (no cycle at load time).
            from daolicious_ingest.receipt_extract import extract_receipt  # noqa: PLC0415

            extract_receipt(folder, client=default_client(), model=model)
        elif kind == "label":
            from daolicious_ingest.label_extract import extract_label  # noqa: PLC0415 -- as above

            extract_label(folder, client=default_client(), model=model)
        elif kind == "plate":
            from daolicious_ingest.plate_photo import match_plate  # noqa: PLC0415 -- as above

            match_plate(folder, client=default_client(), model=model)
        elif kind == "design":
            from daolicious_ingest.menu_design import design_menu  # noqa: PLC0415 -- as above

            design_menu(folder, client=default_client())
        else:
            extract(folder, client=default_client(), model=model)
    except DraftError as exc:
        _log.error("%s", exc)
        print(f"Error-Code: {exc.code}", flush=True)
        return 1
    except OSError as exc:  # network trouble with oEmbed, unreadable files
        _log.error("%s", exc)
        print("Error-Code: unreachable", flush=True)
        return 1
    print("Draft: ok", flush=True)
    return 0


if __name__ == "__main__":
    # Run main() of the package module, not of this __main__ copy: receipt_extract raises
    # daolicious_ingest.extract_draft.DraftError, which this copy's except clause would not
    # recognise (a different class object), so every receipt failure would end in a traceback.
    from daolicious_ingest.extract_draft import main as _package_main  # noqa: PLW0406 - deliberate, see above

    sys.exit(_package_main())
