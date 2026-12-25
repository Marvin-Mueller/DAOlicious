"""import_recipes.py -- Command line for the recipe import: single URL, batch or refresh.

The import itself lives in ``importer`` (URLs), ``refresh`` (all stored recipes) and
``recipe_images`` (image download). The names below are re-exported, so callers and the
web app (``python -m daolicious_ingest.import_recipes``) keep working unchanged.
"""

from __future__ import annotations

import argparse
import json
import sys
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from daolicious_ingest import coverage, homemade
from daolicious_ingest.importer import ImportResult, error_code, import_many, import_url
from daolicious_ingest.recipe_images import download_recipe_image
from daolicious_ingest.refresh import is_refreshable_url, read_source_urls, refresh_all
from daolicious_ingest.write_db import HOME_HOUSEHOLD

__all__ = [
    "ImportResult",
    "download_recipe_image",
    "error_code",
    "import_many",
    "import_url",
    "is_refreshable_url",
    "read_source_urls",
    "refresh_all",
]


# ---------------------------------------------------------------------------
# CLI helpers
# ---------------------------------------------------------------------------


def _build_url_list(
    positional: list[str],
    file_path: str | None,
    read_stdin: bool,
) -> list[str]:
    """Collect URLs from CLI positional args, --file, and/or stdin.

    Lines starting with ``#`` are treated as comments and ignored.
    Blank lines are skipped.
    """
    urls: list[str] = list(positional)

    if file_path is not None:
        with Path(file_path).open() as fh:
            for line in fh:
                stripped = line.strip()
                if stripped and not stripped.startswith("#"):
                    urls.append(stripped)

    if read_stdin:
        for line in sys.stdin:
            stripped = line.strip()
            if stripped and not stripped.startswith("#"):
                urls.append(stripped)

    return urls


# ---------------------------------------------------------------------------
# CLI entry point
# ---------------------------------------------------------------------------


def _print_progress(index: int, total: int, url: str) -> None:
    """Print a machine-parseable progress line and flush it immediately.

    Format: ``Progress: <index>/<total> <url>``.  The C# web app reads stdout
    line by line while the process runs and turns these lines into a
    progress indicator.  Flushing matters: stdout is a pipe, not a TTY.
    """
    print(f"Progress: {index}/{total} {url}", flush=True)


def _print_found(recipe: dict[str, Any]) -> None:
    """Print the recipe a page holds, so whoever waits in the web app sees it already.

    Format: ``Found: {"title": ..., "ingredients": [...]}`` (``ImportSketch.cs``).
    """
    found = {
        "title": str(recipe["title"])[:200],
        "ingredients": [str(line)[:200] for line in recipe["ingredients"][:60]],
    }
    print("Found: " + json.dumps(found), flush=True)


def _print_results(results: list[ImportResult]) -> None:
    """Print one result row per ImportResult and a structured summary line.

    Output format per entry:
      OK      <id>  verdict=<name>  <url>
      SKIPPED <url>
      ERR     <url>  -- <one-line reason>

    The last line is always:
      Summary: N refreshed, M skipped, K failed.

    This summary line is machine-parseable by the C# caller: it extracts
    the counts for the web UI without touching stderr.
    """
    for r in results:
        status = r["status"]
        if status == "ok":
            print(f"  OK      {r['id']}  verdict={r['verdict_name']}  {r['url']}")
        elif status == "skipped":
            print(f"  SKIPPED {r['url']}")
        else:
            # Truncate to a single line to avoid repetitive multi-line stderr dumps
            msg = r.get("message", "")
            first_line = msg.splitlines()[0] if msg else ""
            print(f"  ERR     {r['url']}  -- {first_line}")
            # Machine-readable reason for the web app (see RecipeImportHelper).
            print(f"Error-Code: {r.get('code', 'failed')}")

    ok_count = sum(1 for r in results if r["status"] == "ok")
    skipped_count = sum(1 for r in results if r["status"] == "skipped")
    err_count = sum(1 for r in results if r["status"] == "error")
    print(f"\nSummary: {ok_count} refreshed, {skipped_count} skipped, {err_count} failed.")


def main() -> None:
    """CLI entry point: import one or more recipe URLs into SQLite.

    Modes
    -----
    Normal import (default):
        ``python -m daolicious_ingest.import_recipes URL [URL ...] [--file F]``
        Accepts positional URLs, a --file of URLs, or reads from stdin.

    Batch refresh (--refresh-all):
        ``python -m daolicious_ingest.import_recipes --refresh-all [--db DB] [--delay S]``
        Re-imports every recipe already stored in the database.  No positional
        URLs or --file are required (and must not be supplied alongside
        --refresh-all).
    """
    parser = argparse.ArgumentParser(
        prog="python -m daolicious_ingest.import_recipes",
        description=(
            "DAOlicious on-demand import: recipe URL(s) -> SQLite.  "
            "Supports single URL, multiple URLs, a --file of URLs, stdin, "
            "or --refresh-all to re-import every stored recipe."
        ),
    )
    parser.add_argument(
        "urls",
        nargs="*",
        metavar="URL",
        help="One or more recipe URLs (Chefkoch or any site with schema.org/Recipe).",
    )
    parser.add_argument(
        "--file",
        "-f",
        dest="file",
        metavar="PATH",
        default=None,
        help="Path to a file with one URL per line (# = comment).",
    )
    parser.add_argument(
        "--db",
        default="data/recipes.db",
        help="Path to the SQLite database (default: data/recipes.db).",
    )
    parser.add_argument(
        "--household",
        default=HOME_HOUSEHOLD,
        help="Household that gets the imported recipes (ADR 0036, default: home).",
    )
    parser.add_argument(
        "--delay",
        type=float,
        default=2.0,
        metavar="SECONDS",
        help="Minimum delay between requests in seconds (default: 2.0).",
    )
    parser.add_argument(
        "--refresh-all",
        action="store_true",
        default=False,
        help=(
            "Re-import every recipe already stored in the database.  "
            "Cannot be combined with positional URLs or --file."
        ),
    )
    args = parser.parse_args()

    if args.refresh_all:
        # Guard: --refresh-all is mutually exclusive with URL inputs
        if args.urls or args.file is not None:
            parser.error("--refresh-all cannot be combined with positional URLs or --file.")

        results = refresh_all(
            db_path=args.db,
            now_fn=lambda: datetime.now(UTC).replace(microsecond=0).isoformat(),
            delay_s=args.delay,
            progress_fn=_print_progress,
        )

        if not results:
            print("No recipes found in the database.  Nothing to refresh.")
            return

        _print_results(results)
        homemade.refresh(args.db, None)
        coverage.refresh(args.db)

        err_count = sum(1 for r in results if r["status"] == "error")
        if err_count > 0:
            sys.exit(1)

        return

    # Normal import mode
    # Determine whether to read from stdin: when no URLs and no --file given.
    read_stdin = not args.urls and args.file is None

    all_urls = _build_url_list(args.urls, args.file, read_stdin)

    if not all_urls:
        parser.error(
            "No URLs provided (positional args, --file, stdin, or --refresh-all required)."
        )

    results = import_many(
        all_urls,
        db_path=args.db,
        delay_s=args.delay,
        progress_fn=_print_progress,
        household=args.household,
        found_fn=_print_found if len(all_urls) == 1 else None,
    )

    _print_results(results)
    # A single URL is the web importer, which waits for this process: its recipe is stored
    # already, so the full recount waits for the next start (rerate.py) and what homemade links
    # change for a job of its own, instead of eating into the import timeout. Batches and
    # --refresh-all do both right away.
    if len(all_urls) > 1:
        sys.stdout.flush()
        homemade.refresh(args.db, args.household)
        coverage.refresh(args.db)

    err_count = sum(1 for r in results if r["status"] == "error")
    if err_count > 0:
        sys.exit(1)


if __name__ == "__main__":
    main()
