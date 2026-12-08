"""rules_stamp.py -- Fingerprint of everything that decides how a recipe is rated.

Every stored recipe row carries the stamp it was rated with (``recipes.rules_stamp``).
When the app starts after an update, ``rerate`` re-rates exactly the rows whose stamp
differs, from their stored lines (no re-fetching; only the small servings backfill reads
pages, see ``rerate.py`` and ADR 0019, addendum).

The stamp hashes the inputs of the rating, not a hand-kept version number, so a
change to the knowledge base, the scorer or the parser is picked up on its own:

- the C# scorer as shipped (``DAOlicious.*.dll`` of the ingest CLI; the knowledge
  base JSON files are embedded resources in them). Without a built CLI (developer
  machine using ``dotnet run``) the sources under ``src/`` stand in;
- the SIGHI cache ``data/sighi-cache.json`` and the nutrition food table
  ``data/nutrition-cache.json`` (ADR 0031; both from the private data repo);
- the ingest package itself (``*.py`` and ``*.json``: parser, roles, contexts).

Hashing more than strictly needed only costs an extra re-rating, which is cheap;
missing an input would leave old ratings. ``EPOCH`` forces a new stamp for a change
the files above do not show (rarely needed).
"""

from __future__ import annotations

import hashlib
from collections.abc import Iterable
from functools import cache
from pathlib import Path

from daolicious_ingest.score_bridge import cli_binary_dir

#: Raise to re-rate every recipe although none of the hashed files changed.
EPOCH = 1

_PACKAGE_DIR = Path(__file__).resolve().parent
_REPO_ROOT = _PACKAGE_DIR.parent.parent
_SCORER_PROJECTS = ("DAOlicious.Domain", "DAOlicious.Knowledge", "DAOlicious.Ingest.Cli")


def _scorer_files(repo_root: Path) -> list[Path]:
    """Built scorer assemblies, or their sources when no CLI is built."""
    bin_dir = cli_binary_dir(repo_root)
    dlls = sorted(bin_dir.glob("DAOlicious.*.dll")) if bin_dir.is_dir() else []
    if dlls:
        return dlls
    sources: list[Path] = []
    for project in _SCORER_PROJECTS:
        project_dir = repo_root / "src" / project
        sources.extend(
            p
            for p in project_dir.rglob("*")
            if p.suffix in {".cs", ".json"} and "bin" not in p.parts and "obj" not in p.parts
        )
    return sorted(sources)


def _ingest_files(package_dir: Path) -> list[Path]:
    return sorted(p for p in package_dir.iterdir() if p.suffix in {".py", ".json"})


def compute_stamp(files: Iterable[Path], base: Path, epoch: int = EPOCH) -> str:
    """Hash *files* (path relative to *base* and content) into a short stamp."""
    digest = hashlib.sha256(f"epoch={epoch}\n".encode())
    for path in files:
        try:
            name = path.relative_to(base).as_posix()
        except ValueError:
            name = path.name
        digest.update(name.encode())
        digest.update(b"\0")
        digest.update(path.read_bytes() if path.is_file() else b"<missing>")
        digest.update(b"\0")
    return digest.hexdigest()[:16]


@cache
def current_stamp(repo_root: Path = _REPO_ROOT, package_dir: Path = _PACKAGE_DIR) -> str:
    """Stamp of the rating inputs installed here (computed once per process)."""
    files = [
        *_scorer_files(repo_root),
        repo_root / "data" / "sighi-cache.json",
        repo_root / "data" / "nutrition-cache.json",
        repo_root / "data" / "nutrition-demo.json",
        *_ingest_files(package_dir),
    ]
    return compute_stamp(files, repo_root)
