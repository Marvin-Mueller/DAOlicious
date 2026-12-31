"""draft_units.py -- Convert a draft's measures again for the unit convention the person picked.

Reading a foreign recipe converts cups and imperial measures in the same Claude request
(``extract_draft``, ADR 0080) and guesses the source's convention. When the guess is wrong
(an Indian recipe read as British), the review page lets the person name the right one: the
web app writes ``units.txt`` into the draft folder and queues the reading job again, which
lands here instead of reading the (already deleted) uploads. One small text-only request
converts the source's own ingredient lines, kept in ``draft.json`` as ``source_ingredients``.

Ingest only (CLAUDE.md): the runtime never calls this.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

from daolicious_ingest.draft_error import DraftError

#: Conventions the person can pick, with the measures the conversion uses for each.
#: Indian recipes and blogs use the 240 ml (US) cup and 15 ml tablespoon, so India is "us".
CONVENTIONS: dict[str, str] = {
    "us": "United States or India: cup 240 ml, tbsp 15 ml, fl oz 30 ml, pint 475 ml.",
    "uk": "United Kingdom (imperial): cup 250 ml, tbsp 15 ml, fl oz 28 ml, pint 570 ml.",
    "au": "Australia, New Zealand or Canada (metric cup): cup 250 ml; in Australia a "
    "tablespoon is 20 ml (write it as 1 EL + 1 TL, or in ml for liquids).",
    "jp": "Japan: cup 200 ml, rice cup (gō) 180 ml, about 150 g of rice.",
}

#: The file the web app writes to ask for a new conversion (holds one key of CONVENTIONS).
REQUEST_FILE = "units.txt"


def write_whole(path: Path, text: str) -> None:
    """Replace the file in one step: the check page may read the draft at this moment."""
    part = path.with_name(f"{path.name}.part")
    part.write_text(text, encoding="utf-8")
    part.replace(path)


_SYSTEM_PROMPT = """\
You correct the measures of a recipe draft for an app that reads every ingredient line in \
German. The draft was converted from the source with the wrong measuring convention. \
Convert the source's ingredient lines again with the convention given, the way a European \
cook would weigh or measure them.

Rules:
- One German ingredient line per source line, in the same order, worded like the current \
German lines ("200 g Sahne", "1 Prise Salz"); keep notes such as "oder Kokosmilch".
- Cups of solid food become grams with that food's typical weight for that cup size, cups \
of liquid become ml. Everywhere: oz 28 g, lb 450 g, °F into °C (rounded to 5). Spoons stay \
spoons (tbsp -> EL, tsp -> TL) unless the convention says otherwise. Round to sensible \
kitchen amounts and keep ranges. Metric amounts stay as they are.
- Steps: change only amounts in them that came from a converted measure, nothing else.
- Notes ("uncertain"): drop notes that only doubt the measuring convention, fix amounts \
the other notes name, keep the rest word for word.
- Never invent ingredients, amounts or steps."""

_OUTPUT_SCHEMA: dict[str, Any] = {
    "type": "object",
    "properties": {
        "ingredients": {"type": "array", "items": {"type": "string"}},
        "instructions": {"type": "array", "items": {"type": "string"}},
        "uncertain": {"type": "array", "items": {"type": "string"}},
    },
    "required": ["ingredients", "instructions", "uncertain"],
    "additionalProperties": False,
}


def unit_origin(value: Any) -> str | None:  # noqa: ANN401 -- JSON value
    """The convention key when it is one the person can pick, else None ("none", unknown)."""
    key = str(value or "").strip().lower()
    key = "us" if key == "in" else key  # same measures, one choice
    return key if key in CONVENTIONS else None


def requested(draft_dir: Path) -> str | None:
    """The convention asked for in ``units.txt`` (None when there is no request)."""
    path = draft_dir / REQUEST_FILE
    return unit_origin(path.read_text(encoding="utf-8")) if path.is_file() else None


def build_content(draft: dict[str, Any], origin: str) -> list[dict[str, Any]]:
    """The user message: the convention, the source lines and the current German draft."""
    current = {
        "source_ingredients": draft.get("source_ingredients") or [],
        "german_ingredients": draft.get("ingredients") or [],
        "instructions": draft.get("instructions") or [],
        "uncertain": draft.get("uncertain") or [],
    }
    previous = CONVENTIONS.get(str(draft.get("unit_origin") or ""), "unknown")
    text = (
        f"Converted before with: {previous}\nConvert now with: {CONVENTIONS[origin]}\n\n"
        f"Draft:\n{json.dumps(current, ensure_ascii=False, indent=2)}"
    )
    return [{"type": "text", "text": text}]


def reconvert(
    draft_dir: Path,
    origin: str,
    *,
    client: Any,  # noqa: ANN401 -- anthropic client or test double
    model: str,
) -> dict[str, Any]:
    """Convert ``draft.json`` again for *origin* and write it back; removes ``units.txt``.

    Raises ``DraftError`` (``llm_off``, ``llm_failed``, ``not_recipe`` when the draft has
    no source lines to start from).
    """
    # Imported here: extract_draft imports this module.
    from daolicious_ingest.extract_draft import ask_claude  # noqa: PLC0415

    (draft_dir / REQUEST_FILE).unlink(missing_ok=True)
    path = draft_dir / "draft.json"
    draft: dict[str, Any] = json.loads(path.read_text(encoding="utf-8"))
    source = draft.get("source_ingredients") or []
    if not source:
        raise DraftError("not_recipe", "no source lines to convert again")
    if client is None:
        raise DraftError("llm_off")
    answer = ask_claude(
        client, model, build_content(draft, origin), system=_SYSTEM_PROMPT,
        schema=_OUTPUT_SCHEMA, max_tokens=4000,
    )  # fmt: skip
    ingredients = _lines(answer.get("ingredients"))
    if not ingredients:
        raise DraftError("llm_failed", "no ingredient lines in the answer")
    draft["ingredients"] = ingredients
    draft["instructions"] = _lines(answer.get("instructions")) or draft.get("instructions") or []
    draft["uncertain"] = _lines(answer.get("uncertain"))
    draft["unit_origin"] = origin
    write_whole(path, json.dumps(draft, ensure_ascii=False, indent=2))
    return draft


def _lines(values: Any) -> list[str]:  # noqa: ANN401 -- JSON value
    if not isinstance(values, list):
        return []
    return [str(v).strip() for v in values if str(v).strip()]
