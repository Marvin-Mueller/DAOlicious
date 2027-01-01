"""Tests for reading receipt photos and PDFs (no network, no API)."""

from __future__ import annotations

import io
import json
import os
import subprocess
import sys
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest
from PIL import Image

from daolicious_ingest.draft_kinds import read_kind
from daolicious_ingest.extract_draft import DraftError, main
from daolicious_ingest.llm_fixture import streamed
from daolicious_ingest.receipt_extract import extract_receipt, pdf_text


class FakeClient:
    """Records the request and answers like the Messages API."""

    def __init__(self, answer: dict[str, Any]) -> None:
        self.requests: list[dict[str, Any]] = []
        self._answer = answer
        self.beta = SimpleNamespace(
            messages=SimpleNamespace(create=self._create, stream=streamed(self._create))
        )

    def _create(self, **kwargs: Any) -> Any:
        self.requests.append(kwargs)
        block = SimpleNamespace(type="text", text=json.dumps(self._answer))
        return SimpleNamespace(stop_reason="end_turn", content=[block])


def text_pdf(lines: list[str]) -> bytes:
    """A minimal one-page PDF with a text layer (Helvetica), as loyalty apps send."""
    ops = ["BT", "/F1 10 Tf", "12 TL", "20 800 Td", *(f"({line}) Tj T*" for line in lines), "ET"]
    stream = "\n".join(ops).encode("latin-1")
    objects = [
        b"<< /Type /Catalog /Pages 2 0 R >>",
        b"<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        b"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 842] "
        b"/Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
        b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        b"<< /Length " + str(len(stream)).encode() + b" >>\nstream\n" + stream + b"\nendstream",
    ]
    out = io.BytesIO()
    out.write(b"%PDF-1.4\n")
    offsets = []
    for i, body in enumerate(objects, start=1):
        offsets.append(out.tell())
        out.write(f"{i} 0 obj\n".encode() + body + b"\nendobj\n")
    xref = out.tell()
    out.write(f"xref\n0 {len(objects) + 1}\n0000000000 65535 f \n".encode())
    for offset in offsets:
        out.write(f"{offset:010d} 00000 n \n".encode())
    trailer = f"trailer\n<< /Size {len(objects) + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n"
    out.write(trailer.encode())
    return out.getvalue()


RECEIPT = ["Migros Demo", "08.12.2026", "Vollmilch UHT 1l 1.65", "Hafersahne 2.40", "Total 4.05"]


def _folder(tmp_path: Path, name: str, data: bytes) -> Path:
    (tmp_path / "input").mkdir()
    (tmp_path / "input" / name).write_bytes(data)
    (tmp_path / "kind.txt").write_text("receipt", encoding="utf-8")
    return tmp_path


def _jpeg() -> bytes:
    out = io.BytesIO()
    Image.new("RGB", (300, 600), "white").save(out, format="JPEG")
    return out.getvalue()


def test_text_pdf_is_read_without_claude(tmp_path: Path) -> None:
    folder = _folder(tmp_path, "01.pdf", text_pdf(RECEIPT))

    result = extract_receipt(folder, client=None)

    assert result["source"] == "pdf"
    assert "Vollmilch UHT 1l 1.65" in result["text"]
    stored = json.loads((folder / "receipt.json").read_text(encoding="utf-8"))
    assert stored == result


def test_photo_needs_the_key(tmp_path: Path) -> None:
    folder = _folder(tmp_path, "01.jpg", _jpeg())

    with pytest.raises(DraftError) as err:
        extract_receipt(folder, client=None)

    assert err.value.code == "llm_off"
    assert not (folder / "receipt.json").exists()


def test_photo_is_transcribed_with_one_request(tmp_path: Path) -> None:
    folder = _folder(tmp_path, "01.jpg", _jpeg())
    client = FakeClient({"receipt": True, "text": "\n".join(RECEIPT)})

    result = extract_receipt(folder, client=client)

    assert result == {"text": "\n".join(RECEIPT), "source": "claude"}
    assert len(client.requests) == 1
    request = client.requests[0]
    assert "loyalty card numbers" in request["system"]
    schema = request["output_config"]["format"]["schema"]
    assert schema["required"] == ["receipt", "text", "slip"]
    assert request["messages"][0]["content"][0]["type"] == "image"


@pytest.mark.parametrize(
    ("answer", "stored"),
    [("stamped", "stamped"), ("open", "open"), ("unsure", "unsure"), ("none", None), ("odd", None)],
)
def test_customs_form_says_whether_it_is_stamped(
    tmp_path: Path, answer: str, stored: str | None
) -> None:
    folder = _folder(tmp_path, "01.jpg", _jpeg())
    client = FakeClient({"receipt": True, "text": "Demo\nTotal 62,35", "slip": answer})

    assert extract_receipt(folder, client=client).get("slip") == stored
    assert json.loads((folder / "receipt.json").read_text(encoding="utf-8")).get("slip") == stored
    assert "passport number" in client.requests[0]["system"]


def test_not_a_receipt_is_an_error(tmp_path: Path) -> None:
    folder = _folder(tmp_path, "01.jpg", _jpeg())

    with pytest.raises(DraftError) as err:
        extract_receipt(folder, client=FakeClient({"receipt": False, "text": ""}))

    assert err.value.code == "not_recipe"


def test_scanned_pdf_without_text_goes_to_claude(tmp_path: Path) -> None:
    folder = _folder(tmp_path, "01.pdf", text_pdf([]))
    client = FakeClient({"receipt": True, "text": "Coop Demo\nMilch 1.60"})

    result = extract_receipt(folder, client=client)

    assert result["source"] == "claude"
    assert client.requests[0]["messages"][0]["content"][0]["type"] == "document"


def test_broken_pdf_has_no_text(tmp_path: Path) -> None:
    path = tmp_path / "broken.pdf"
    path.write_bytes(b"%PDF-1.4 nothing here")

    assert pdf_text(path) == ""


def test_a_receipt_goes_to_its_own_model_whatever_the_others_use(tmp_path: Path) -> None:
    folder = _folder(tmp_path, "01.jpg", _jpeg())
    client = FakeClient({"receipt": True, "text": "\n".join(RECEIPT)})

    assert read_kind("receipt", folder, client, "large")

    assert client.requests[0]["model"] == "claude-haiku-5-5"


def test_cli_dispatches_receipt_folders(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    monkeypatch.delenv("ANTHROPIC_API_KEY", raising=False)
    folder = _folder(tmp_path, "01.pdf", text_pdf(RECEIPT))

    assert main(["--dir", str(folder)]) == 0
    assert (folder / "receipt.json").is_file()
    assert not (folder / "draft.json").exists()


def test_cli_as_module_reports_receipt_errors(tmp_path: Path) -> None:
    """Runs the CLI the way the app does (``python -m``): a receipt failure ends in an
    ``Error-Code`` line and exit code 1, not in a traceback (review of #315)."""
    folder = _folder(tmp_path, "01.jpg", _jpeg())
    env = {k: v for k, v in os.environ.items() if k != "ANTHROPIC_API_KEY"}

    run = subprocess.run(
        [sys.executable, "-m", "daolicious_ingest.extract_draft", "--dir", str(folder)],
        capture_output=True,
        text=True,
        env=env,
        timeout=60,
        check=False,
    )

    assert run.returncode == 1, run.stderr
    assert "Error-Code: llm_off" in run.stdout
    assert "Traceback" not in run.stderr
