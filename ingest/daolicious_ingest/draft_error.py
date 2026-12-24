"""The failure every draft job reports to the web app."""

from __future__ import annotations


class DraftError(Exception):
    """A failure the web app explains with a sentence (``code``)."""

    def __init__(self, code: str, detail: str = "") -> None:
        super().__init__(detail or code)
        self.code = code


# --- Inputs -------------------------------------------------------------------
