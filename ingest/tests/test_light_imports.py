"""Ingest jobs run next to the web app on a small machine (ADR 0003): keep their imports light."""

from __future__ import annotations

import subprocess
import sys


def test_rerating_does_not_load_the_page_parsers() -> None:
    # A process of its own: other tests have loaded the parsers here already.
    code = "import sys, daolicious_ingest.rerate; sys.exit('recipe_scrapers' in sys.modules)"
    done = subprocess.run([sys.executable, "-c", code], check=False)
    assert done.returncode == 0
