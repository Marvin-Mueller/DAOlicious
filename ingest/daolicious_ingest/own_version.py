"""own_version.py -- A household's own version of a recipe (docs/features/our-version.md).

Editing a recipe from elsewhere (a link, a portal, the extension, a social post) keeps the
original: the edit is stored as a row of ``recipe_variants`` with ``base = own:<household>``
and an empty swaps key, rated with the same pipeline as a recipe. Every line keeps
``replaces`` (the original line it stands for, -1 = new) and the changes list comes from a
line and step diff against the original: the household wrote the text, so no LLM is needed.

Changes use the kinds of written variants (``ingredient``, ``new_ingredient``, ``step``,
``time``) plus ``removed_ingredient`` and ``removed_step``, whose ``where`` is the index in
the original. Their reason is :data:`OWN_REASON`; the app words it (UI texts live in Locales).

CLI (web app)::

    python -m daolicious_ingest.own_version save <draft.json> --db <db> --household <id>
    python -m daolicious_ingest.own_version delete <recipe id> --db <db> --household <id>
"""

from __future__ import annotations

import argparse
import difflib
import json
import sqlite3
import sys
from collections.abc import Callable, Sequence
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from daolicious_ingest import homemade, households, variant_store
from daolicious_ingest.llm_role import RoleClassifier, default_role_classifier
from daolicious_ingest.llm_variant import Change, WrittenVariant
from daolicious_ingest.score_bridge import score_recipe
from daolicious_ingest.servings import parse_servings
from daolicious_ingest.variant_base import base_source, read_base
from daolicious_ingest.write_db import HOME_HOUSEHOLD, connect, create_schema
from daolicious_ingest.write_variant import rate, upsert_variant

OWN_REASON = "own"
"""Reason of every change of an own version: the household's edit (worded by the app)."""

_TIME_KEYS = ("prep_time_minutes", "cook_time_minutes", "rest_time_minutes", "total_time_minutes")


class UnknownRecipeError(ValueError):
    """The recipe does not exist, or the household does not have it (ADR 0036)."""


def _lines(value: Any) -> list[str]:  # noqa: ANN401 -- JSON value
    return [str(v).strip() for v in value if str(v).strip()] if isinstance(value, list) else []


def _norm(text: str) -> str:
    return " ".join(text.split()).casefold()


def diff_lines(
    original: Sequence[str], own: Sequence[str]
) -> tuple[list[int], list[int], list[int]]:
    """Line diff: ``replaces`` per own line, own indices that changed, original indices removed.

    Equal lines (ignoring case and spacing) keep their original index unchanged. Inside a
    replaced block, lines pair up in order; the rest of the block is new or removed.
    """
    replaces = [-1] * len(own)
    changed: list[int] = []
    removed: list[int] = []
    matcher = difflib.SequenceMatcher(
        a=[_norm(t) for t in original], b=[_norm(t) for t in own], autojunk=False
    )
    for tag, a0, a1, b0, b1 in matcher.get_opcodes():
        if tag == "equal":
            for k in range(b1 - b0):
                replaces[b0 + k] = a0 + k
            continue
        paired = min(a1 - a0, b1 - b0) if tag == "replace" else 0
        for k in range(paired):
            replaces[b0 + k] = a0 + k
            changed.append(b0 + k)
        changed.extend(range(b0 + paired, b1))
        removed.extend(range(a0 + paired, a1))
    return replaces, changed, removed


def own_changes(
    base: dict[str, Any], lines: Sequence[str], steps: Sequence[str], times: Sequence[int | None]
) -> tuple[list[int], tuple[Change, ...]]:
    """``replaces`` per own line and every change against the original *base* row."""
    source = base_source(base)
    replaces, changed, removed = diff_lines(source.ingredient_lines, lines)
    changes = [
        Change("ingredient" if replaces[i] >= 0 else "new_ingredient", i, OWN_REASON)
        for i in changed
    ]
    changes += [Change("removed_ingredient", i, OWN_REASON) for i in removed]
    _, changed_steps, removed_steps = diff_lines(source.instructions, steps)
    changes += [Change("step", i, OWN_REASON) for i in changed_steps]
    changes += [Change("removed_step", i, OWN_REASON) for i in removed_steps]
    if tuple(times) != tuple(base.get(k) for k in _TIME_KEYS):
        changes.append(Change("time", -1, OWN_REASON))
    return replaces, tuple(changes)


def _sees(conn: sqlite3.Connection, recipe_id: str, household: str) -> bool:
    """A row without memberships is household one's (ADR 0036)."""
    found = households.members(conn, recipe_id)
    return household in found if found else household == HOME_HOUSEHOLD


def save(  # noqa: PLR0913 -- all parameters are injection points
    draft: dict[str, Any],
    *,
    db_path: str,
    household: str,
    written_at: str,
    score_fn: Callable[[dict[str, Any]], dict[str, Any]] | None = None,
    role_classifier: RoleClassifier | None = None,
) -> dict[str, Any]:
    """Rate *draft* (the edit form's JSON with the recipe ``id``) as *household*'s own version.

    The recipe row stays untouched. Saving again replaces the own version and drops adapted
    variants written on top of the old one; saving the original's text unchanged removes it.
    Returns the enriched dict of the own text.
    """
    recipe_id = str(draft.get("id") or "").strip()
    title = str(draft.get("title") or "").strip()
    lines = _lines(draft.get("ingredients"))
    if not recipe_id or not title or not lines:
        raise ValueError("Our version needs the recipe id, a title and at least one ingredient.")
    conn = connect(db_path)
    try:
        create_schema(conn)
        base = read_base(conn, recipe_id)
        if base is None or not _sees(conn, recipe_id, household):
            raise UnknownRecipeError(f"Recipe {recipe_id} not found for this household.")
        steps = _lines(draft.get("instructions"))
        times = tuple(draft.get(k) for k in _TIME_KEYS)
        replaces, changes = own_changes(base, lines, steps, times)
        variant = WrittenVariant(
            tuple(zip(lines, replaces, strict=True)), tuple(steps), times, changes
        )
        servings = parse_servings(draft.get("servings"))
        own_title = title if title != base["title"] else None
        own_servings = servings if servings != base["servings"] else None
        own = variant_store.own_base(household)
        if not changes and own_title is None and own_servings is None:
            # Saved as it is (e.g. only the book changed on the form): the original stays the
            # text, and an earlier own version goes, so nothing pretends to differ.
            variant_store.delete_own(conn, recipe_id, household)
            conn.commit()
            return {**base, "verdict_name": ""}
        shown = {**base, "title": title, "servings": servings}
        classifier = (
            role_classifier if role_classifier is not None else default_role_classifier(db_path)
        )
        enriched = rate(shown, variant, score_fn or score_recipe, classifier)
        conn.execute(
            "DELETE FROM recipe_variants WHERE recipe_id = ? AND base = ?", (recipe_id, own)
        )
        upsert_variant(
            conn,
            recipe_id=recipe_id,
            concerns=variant_store.OWN_CONCERNS,
            variant=variant,
            enriched=enriched,
            source_hash=base_source(base).source_hash(),
            written_at=written_at,
            base=own,
            title=own_title,
            servings=own_servings,
        )
        conn.commit()
    finally:
        conn.close()
    return enriched


def delete(db_path: str, recipe_id: str, household: str) -> int:
    """Remove *household*'s own version of *recipe_id*; returns the rows removed."""
    conn = connect(db_path)
    try:
        create_schema(conn)
        removed = variant_store.delete_own(conn, recipe_id, household)
        conn.commit()
    finally:
        conn.close()
    return removed


def main(argv: list[str] | None = None) -> int:
    """CLI entry point; returns the exit code."""
    parser = argparse.ArgumentParser(prog="python -m daolicious_ingest.own_version")
    parser.add_argument("action", choices=("save", "delete"))
    parser.add_argument("target", help="draft.json (save) or recipe id (delete)")
    parser.add_argument("--db", default="data/recipes.db")
    parser.add_argument("--household", default=HOME_HOUSEHOLD)
    args = parser.parse_args(argv)
    if args.action == "delete":
        removed = delete(args.db, args.target, args.household)
        homemade.refresh(args.db, args.household)
        print(f"  OK      {args.target}  removed={removed}  own-version")
        return 0
    path = Path(args.target)
    try:
        draft = json.loads(path.read_text(encoding="utf-8"))
        enriched = save(
            draft,
            db_path=args.db,
            household=args.household,
            written_at=datetime.now(UTC).replace(microsecond=0).isoformat(),
        )
        homemade.refresh(args.db, args.household)
    except (OSError, ValueError) as exc:
        print(f"  ERR     {path}  -- {exc}")
        print("Error-Code: invalid_draft")
        return 1
    print(f"  OK      {draft.get('id')}  verdict={enriched.get('verdict_name', '')}  own-version")
    return 0


if __name__ == "__main__":
    sys.exit(main())
