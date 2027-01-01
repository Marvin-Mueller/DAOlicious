"""Tests for claude_api.py against a small server on this machine; nothing leaves it."""

from __future__ import annotations

import json
import socket
import threading
import traceback
from collections.abc import Iterator
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from typing import Any

import pytest

from daolicious_ingest import claude_api
from daolicious_ingest.claude_api import ClaudeClient, ClaudeError

ANSWER = {
    "stop_reason": "end_turn",
    "content": [
        {"type": "thinking", "thinking": ""},
        {"type": "text", "text": '{"name": "Käse"}'},
    ],
}


class Api:
    """Answers with the queued replies and keeps every request."""

    def __init__(self) -> None:
        self.replies: list[tuple[int, dict[str, str], bytes]] = []
        self.requests: list[tuple[dict[str, str], dict[str, Any]]] = []
        self.sleeps: list[float] = []

    def reply(self, status: int = 200, body: Any = ANSWER, **headers: str) -> None:
        raw = body if isinstance(body, bytes) else json.dumps(body).encode()
        named = {name.replace("_", "-"): value for name, value in headers.items()}
        self.replies.append((status, named, raw))

    def error(self, status: int, kind: str = "overloaded_error", **headers: str) -> None:
        body = {"type": "error", "error": {"type": kind, "message": "Not now"}}
        self.reply(status, body, **headers)

    def client(self, retries: int = 0, timeout: float = 5.0) -> ClaudeClient:
        return ClaudeClient(
            api_key="key", timeout=timeout, max_retries=retries, sleep=self.sleeps.append
        )


@pytest.fixture
def api(monkeypatch: pytest.MonkeyPatch) -> Iterator[Api]:
    state = Api()

    class Handler(BaseHTTPRequestHandler):
        def do_POST(self) -> None:
            body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
            state.requests.append(({k.lower(): v for k, v in self.headers.items()}, body))
            status, headers, raw = state.replies.pop(0)
            self.send_response(status)
            for name, value in {"Content-Length": str(len(raw)), **headers}.items():
                self.send_header(name, value)
            self.end_headers()
            self.wfile.write(raw)

        def log_message(self, *_: Any) -> None:
            pass

    server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
    threading.Thread(target=server.serve_forever, args=(0.01,), daemon=True).start()
    monkeypatch.setattr(claude_api, "API_URL", f"http://127.0.0.1:{server.server_port}/v1/messages")
    monkeypatch.setenv("no_proxy", "127.0.0.1")
    yield state
    server.shutdown()
    server.server_close()


def events(*parts: dict[str, Any]) -> bytes:
    """A streamed answer as it comes over the wire."""
    return b"".join(f"event: {p['type']}\ndata: {json.dumps(p)}\n\n".encode() for p in parts)


START = {"type": "message_start", "message": {"usage": {"input_tokens": 7, "output_tokens": 1}}}
THINKING = {"type": "content_block_start", "index": 0, "content_block": {"type": "thinking"}}
TEXT = {"type": "content_block_start", "index": 1, "content_block": {"type": "text", "text": ""}}
OVERLOADED = {"type": "error", "error": {"type": "overloaded_error", "message": "Not now"}}
STOP = {
    "type": "message_delta",
    "delta": {"stop_reason": "end_turn"},
    "usage": {"output_tokens": 9},
}


def delta(text: str) -> dict[str, Any]:
    return {
        "type": "content_block_delta",
        "index": 1,
        "delta": {"type": "text_delta", "text": text},
    }


def stream(client: ClaudeClient) -> tuple[list[str], Any]:
    with client.beta.messages.stream(model="m", max_tokens=10, betas=["one"]) as answer:
        return list(answer.text_stream), answer.get_final_message()


def test_a_streamed_answer_comes_in_pieces_and_is_whole_in_the_end(api: Api) -> None:
    end = {"type": "message_stop"}
    api.error(529)
    api.reply(
        body=events(
            START, {"type": "ping"}, THINKING, TEXT, delta('{"a": "K'), delta('äse"}'), STOP, end
        )
    )
    pieces, answer = stream(api.client(retries=1))
    assert pieces == ['{"a": "K', 'äse"}']
    assert answer.stop_reason == "end_turn"
    assert (answer.usage.input_tokens, answer.usage.output_tokens) == (7, 9)
    assert [b.text for b in answer.content if b.type == "text"] == ['{"a": "Käse"}']
    assert api.requests[1][1]["stream"] is True
    assert len(api.sleeps) == 1


@pytest.mark.parametrize(
    ("body", "reason"),
    [
        (events(START, TEXT, delta("{")), "broke off"),
        (events(START, OVERLOADED), "overloaded_error"),
        (b"data: no json\n\n", "no message"),
    ],
)
def test_a_stream_that_fails_on_the_way_is_no_answer(api: Api, body: bytes, reason: str) -> None:
    api.reply(body=body)
    with pytest.raises(ClaudeError, match=reason):
        stream(api.client(retries=2))
    assert len(api.requests) == 1


def ask(client: ClaudeClient) -> Any:
    return client.beta.messages.create(model="m", max_tokens=10, betas=["one", "two"])


def test_sends_the_documented_request_and_reads_the_answer(api: Api) -> None:
    api.reply()
    answer = ask(api.client())
    assert answer.stop_reason == "end_turn"
    assert [b.text for b in answer.content if b.type == "text"] == ['{"name": "Käse"}']
    headers, body = api.requests[0]
    assert body == {"model": "m", "max_tokens": 10}
    assert headers["x-api-key"] == "key"
    assert headers["anthropic-version"] == claude_api.API_VERSION
    assert headers["anthropic-beta"] == "one,two"
    assert headers["content-type"] == "application/json"


@pytest.mark.parametrize("status", [408, 409, 429, 500, 529])
def test_a_passing_error_is_tried_again(api: Api, status: int) -> None:
    api.error(status)
    api.reply()
    assert ask(api.client(retries=1)).stop_reason == "end_turn"
    assert len(api.sleeps) == 1
    assert 0 < api.sleeps[0] <= 0.5


def test_the_error_names_status_and_reason_but_not_the_key(api: Api) -> None:
    api.error(400, "invalid_request_error")
    with pytest.raises(ClaudeError, match="HTTP 400 invalid_request_error: Not now") as caught:
        ask(api.client(retries=3))
    assert "key" not in str(caught.value)
    assert len(api.requests) == 1


@pytest.mark.parametrize("stray", ["\n", "\r", "\u200b", "\u2014"])
def test_a_key_that_cannot_be_sent_is_a_claude_error_without_the_key(api: Api, stray: str) -> None:
    client = ClaudeClient(
        api_key=f"front{stray}back", timeout=5, max_retries=2, sleep=api.sleeps.append
    )
    with pytest.raises(ClaudeError, match="cannot be sent") as caught:
        ask(client)
    # Without the source lines, which quote this test.
    chain = traceback.TracebackException.from_exception(caught.value, lookup_lines=False)
    shown = "".join(chain.format_exception_only()) + repr(caught.value.__context__)
    assert "front" not in shown
    assert "back" not in shown
    assert api.requests == []
    assert api.sleeps == []


def test_retries_end(api: Api) -> None:
    for _ in range(3):
        api.error(529)
    with pytest.raises(ClaudeError, match="HTTP 529"):
        ask(api.client(retries=2))
    assert len(api.requests) == 3


def test_the_server_decides_about_the_retry_and_its_pause(api: Api) -> None:
    api.error(529, x_should_retry="false")
    with pytest.raises(ClaudeError):
        ask(api.client(retries=1))
    api.error(400, x_should_retry="true", retry_after="7")
    api.reply()
    ask(api.client(retries=1))
    assert api.sleeps == [7]


def test_a_long_asked_pause_is_not_waited_for(api: Api) -> None:
    api.error(429, "rate_limit_error", retry_after="600")
    with pytest.raises(ClaudeError, match="rate_limit_error"):
        ask(api.client(retries=1))
    assert api.sleeps == []


def test_an_error_page_and_an_unreadable_answer_are_claude_errors(api: Api) -> None:
    api.reply(502, b"<html>")
    with pytest.raises(ClaudeError, match="HTTP 502 Bad Gateway"):
        ask(api.client())
    for body in (b"<html>", b"[]"):
        api.reply(200, body)
        with pytest.raises(ClaudeError, match="no message"):
            ask(api.client())


@pytest.mark.parametrize("pause", ["nan", "inf", "soon"])
def test_an_unusable_asked_pause_falls_back_to_the_normal_one(api: Api, pause: str) -> None:
    api.error(429, "rate_limit_error", retry_after=pause)
    api.reply()
    assert ask(api.client(retries=1)).stop_reason == "end_turn"
    assert 0 < api.sleeps[0] <= 0.5


def test_a_cut_answer_is_tried_again(api: Api) -> None:
    api.reply(200, b"{", Content_Length="50")
    api.reply()
    assert ask(api.client(retries=1)).stop_reason == "end_turn"


def test_a_redirect_does_not_carry_the_key_away(api: Api) -> None:
    api.reply(302, b"", Location="http://127.0.0.1:9/elsewhere")
    with pytest.raises(ClaudeError, match="HTTP 302"):
        ask(api.client())


def test_silence_and_a_closed_port_are_claude_errors(monkeypatch: pytest.MonkeyPatch) -> None:
    monkeypatch.setenv("no_proxy", "127.0.0.1")
    with socket.create_server(("127.0.0.1", 0)) as silent:
        address = f"http://127.0.0.1:{silent.getsockname()[1]}/"
        monkeypatch.setattr(claude_api, "API_URL", address)
        client = ClaudeClient(api_key="k", timeout=5, max_retries=0)
        with pytest.raises(ClaudeError, match="timed out"):
            ask(client.with_options(timeout=0.05, max_retries=0))
    with pytest.raises(ClaudeError, match="refused"):
        ask(client)


@pytest.mark.parametrize("status", [400, 429, 529])
def test_a_refused_fast_request_goes_on_at_normal_speed_without_a_pause(
    api: Api, status: int
) -> None:
    api.error(status, retry_after="30")
    api.reply()

    api.client().beta.messages.create(model="m", betas=["one"], speed="fast")

    assert [body.get("speed") for _, body in api.requests] == ["fast", None]
    assert api.sleeps == []


def test_a_fast_stream_falls_back_too_and_keeps_its_retry(api: Api) -> None:
    api.error(429)
    api.error(529)
    api.reply(body=events(START, TEXT, delta("{}"), STOP, {"type": "message_stop"}))

    with api.client(retries=1).beta.messages.stream(betas=["one"], speed="fast") as answer:
        assert answer.get_final_message().stop_reason == "end_turn"

    assert [body.get("speed") for _, body in api.requests] == ["fast", None, None]
