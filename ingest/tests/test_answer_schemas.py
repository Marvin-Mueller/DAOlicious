"""The answer schemas we send must be ones the API takes: it refuses the whole request otherwise."""

from __future__ import annotations

import importlib
import pkgutil
from collections.abc import Iterator
from typing import Any

import daolicious_ingest
from daolicious_ingest import dish_draft, extract_draft, person_words, plate_photo, recognise


def _schemas() -> Iterator[tuple[str, dict[str, Any]]]:
    for found in pkgutil.iter_modules(daolicious_ingest.__path__):
        if found.name == "__main__":
            continue
        module = importlib.import_module(f"daolicious_ingest.{found.name}")
        for name, value in vars(module).items():
            if name.endswith("SCHEMA") and isinstance(value, dict):
                yield f"{found.name}.{name}", value
    yield "plate_photo._schema", plate_photo._schema(["a"])
    yield "person_words._schema", person_words._schema(["a"])
    yield "dish_draft.with_changes", dish_draft.with_changes(extract_draft._OUTPUT_SCHEMA)
    yield "recognise._with_continues", recognise._with_continues(recognise._SCHEMA)


def _parts(node: Any) -> Iterator[dict[str, Any]]:
    if isinstance(node, dict):
        yield node
        node = list(node.values())
    if isinstance(node, list):
        for part in node:
            yield from _parts(part)


def test_no_choice_stands_beside_a_list_of_types() -> None:
    """Seen on the real API: "Enum value 'risotto' does not match declared type"."""
    schemas = dict(_schemas())
    assert {"menu_photo._OUTPUT_SCHEMA", "extract_draft._OUTPUT_SCHEMA"} <= schemas.keys()

    refused = [
        name
        for name, schema in schemas.items()
        for part in _parts(schema)
        if "enum" in part and isinstance(part.get("type"), list)
    ]

    assert refused == []
