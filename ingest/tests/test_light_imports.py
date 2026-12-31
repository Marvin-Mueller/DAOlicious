"""Ingest jobs run next to the web app on a small machine (ADR 0003): keep their imports light."""

from __future__ import annotations

import os
import subprocess
import sys
from pathlib import Path


def test_rerating_does_not_load_the_page_parsers() -> None:
    # A process of its own: other tests have loaded the parsers here already.
    code = "import sys, daolicious_ingest.rerate; sys.exit('recipe_scrapers' in sys.modules)"
    done = subprocess.run([sys.executable, "-c", code], check=False)
    assert done.returncode == 0


def test_a_configured_key_loads_the_claude_client_only_for_a_request(tmp_path: Path) -> None:
    code = (
        "import sys\n"
        "from daolicious_ingest.llm_role import default_role_classifier\n"
        "from daolicious_ingest.llm_translate import default_translator\n"
        "assert default_role_classifier(sys.argv[1]) and default_translator(sys.argv[1])\n"
        "sys.exit('anthropic' in sys.modules)"
    )
    done = subprocess.run(
        [sys.executable, "-c", code, str(tmp_path / "recipes.db")],
        check=False,
        env={**os.environ, "ANTHROPIC_API_KEY": "k"},
    )
    assert done.returncode == 0
