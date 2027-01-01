"""The one Claude request of the ingest, sent with the standard library.

The official package takes about 70 MB for it, next to the web app on a small machine
(ADR 0003). The client offers only what the helpers call, under the package's names:
``client.beta.messages.create(...)``, ``client.beta.messages.stream(...)`` and
``client.with_options(...)``.
"""

from __future__ import annotations

import http.client
import json
import math
import random
import socket
import ssl
import time
import urllib.error
import urllib.request
from collections.abc import Callable, Iterator
from contextlib import contextmanager
from email.message import Message
from types import SimpleNamespace
from typing import Any

from daolicious_ingest.logs import get_logger

_log = get_logger(__name__)

API_URL = "https://api.anthropic.com/v1/messages"
API_VERSION = "2026-10-21"

_FIRST_WAIT_S = 0.5
_LONGEST_WAIT_S = 8.0
# A job waits for its answer, so a longer pause than this counts as a failure.
_LONGEST_ASKED_WAIT_S = 60.0


class ClaudeError(Exception):
    """No answer from Claude: network, timeout, an error status or an unreadable body."""


class _AttemptError(Exception):
    """One failed attempt; *wait_s* is the pause the server asked for, *refused* an error status."""

    def __init__(
        self,
        message: str,
        *,
        retry: bool = True,
        wait_s: float | None = None,
        refused: bool = False,
    ) -> None:
        super().__init__(message)
        self.retry = retry
        self.wait_s = wait_s
        self.refused = refused


class ClaudeClient:
    """Sends structured requests; *timeout* is the silence it accepts, in seconds."""

    def __init__(
        self,
        *,
        api_key: str,
        timeout: float,
        max_retries: int,
        sleep: Callable[[float], None] = time.sleep,
    ) -> None:
        self._api_key = api_key
        self._timeout = timeout
        self._max_retries = max_retries
        self._sleep = sleep
        self.beta = SimpleNamespace(
            messages=SimpleNamespace(create=self._create, stream=self._stream)
        )

    def with_options(self, *, timeout: float, max_retries: int) -> ClaudeClient:
        """The same client with other limits for a single request."""
        return ClaudeClient(
            api_key=self._api_key, timeout=timeout, max_retries=max_retries, sleep=self._sleep
        )

    def _create(self, *, betas: list[str], **body: Any) -> SimpleNamespace:  # noqa: ANN401 -- JSON
        """The answer with ``stop_reason`` and ``content`` blocks; raises ``ClaudeError``."""
        return self._try(betas, body, _send)

    @contextmanager
    def _stream(self, *, betas: list[str], **body: Any) -> Iterator[AnswerStream]:  # noqa: ANN401 -- JSON
        """The same answer while it is written; only a failure before it begins is tried again."""
        with self._try(betas, {**body, "stream": True}, _open) as response:
            yield AnswerStream(response)

    def _request(self, betas: list[str], body: dict[str, Any]) -> urllib.request.Request:
        # http.client quotes the whole header value in its error, and job logs show that text.
        if not (self._api_key.isascii() and self._api_key.isprintable()):
            raise ClaudeError("the API key contains a character that cannot be sent")
        return urllib.request.Request(
            API_URL,
            data=json.dumps(body).encode(),
            headers={
                "Content-Type": "application/json",
                "User-Agent": "DAOlicious",
                "x-api-key": self._api_key,
                "anthropic-version": API_VERSION,
                "anthropic-beta": ",".join(betas),
            },
        )

    def _try[T](
        self,
        betas: list[str],
        body: dict[str, Any],
        send: Callable[[urllib.request.Request, float], T],
    ) -> T:
        attempt = 0
        while True:
            try:
                return send(self._request(betas, body), self._timeout)
            except _AttemptError as failure:
                if failure.refused and body.pop("speed", None):
                    # The fast speed has limits of its own: go on at the normal one, at once.
                    _log.warning("Fast request refused, asking at normal speed: %s", failure)
                    continue
                wait_s = failure.wait_s or _backoff(attempt)
                if (
                    not failure.retry
                    or attempt >= self._max_retries
                    or wait_s > _LONGEST_ASKED_WAIT_S
                ):
                    raise ClaudeError(str(failure)) from failure
            attempt += 1
            self._sleep(wait_s)


def _backoff(attempt: int) -> float:
    longest: float = min(_FIRST_WAIT_S * 2**attempt, _LONGEST_WAIT_S)
    return longest * random.uniform(0.75, 1)


class AnswerStream:
    """An answer that is still being written: its text piece by piece, then the whole of it."""

    def __init__(self, response: http.client.HTTPResponse) -> None:
        self._blocks: dict[int, SimpleNamespace] = {}
        self._stop_reason: str | None = None
        self._usage: dict[str, int] = {}
        self._ended = False
        self.text_stream = self._pieces(response)

    def get_final_message(self) -> SimpleNamespace:
        """The answer as ``create`` gives it, once all of it is there."""
        for _ in self.text_stream:
            pass
        if not self._ended:
            raise ClaudeError("the answer broke off")
        blocks = [self._blocks[index] for index in sorted(self._blocks)]
        usage = SimpleNamespace(**self._usage)
        return SimpleNamespace(stop_reason=self._stop_reason, content=blocks, usage=usage)

    def _pieces(self, response: http.client.HTTPResponse) -> Iterator[str]:
        try:
            for line in response:
                if line.startswith(b"data:") and (piece := self._take(json.loads(line[5:]))):
                    yield piece
        except (OSError, http.client.HTTPException) as exc:
            raise ClaudeError(f"{type(exc).__name__}: {exc}") from exc
        except (ValueError, KeyError, TypeError, AttributeError) as exc:
            raise ClaudeError("answer is no message") from exc

    def _take(self, event: dict[str, Any]) -> str:
        """Note one event and return the text it adds; kinds that are not known mean nothing."""
        match event["type"]:
            case "message_start":
                self._usage |= event["message"].get("usage") or {}
            case "content_block_start":
                self._blocks[event["index"]] = SimpleNamespace(**event["content_block"])
            case "content_block_delta" if event["delta"]["type"] == "text_delta":
                text: str = event["delta"]["text"]
                self._blocks[event["index"]].text += text
                return text
            case "message_delta":
                self._stop_reason = event["delta"]["stop_reason"]
                self._usage |= event.get("usage") or {}
            case "message_stop":
                self._ended = True
            case "error":
                raise ClaudeError(f"{event['error']['type']}: {event['error']['message']}")
        return ""


def _open(request: urllib.request.Request, timeout_s: float) -> http.client.HTTPResponse:
    opener = urllib.request.build_opener(_KeepAliveHandler, _NoRedirect)
    try:
        response: http.client.HTTPResponse = opener.open(request, timeout=timeout_s)
    except urllib.error.HTTPError as exc:
        with exc:
            raise _status_failure(exc) from exc
    except (OSError, http.client.HTTPException) as exc:
        raise _AttemptError(f"{type(exc).__name__}: {exc}") from exc
    return response


def _send(request: urllib.request.Request, timeout_s: float) -> SimpleNamespace:
    try:
        with _open(request, timeout_s) as response:
            raw = response.read()
    except (OSError, http.client.HTTPException) as exc:
        raise _AttemptError(f"{type(exc).__name__}: {exc}") from exc
    try:
        answer = json.loads(raw, object_hook=lambda fields: SimpleNamespace(**fields))
        return SimpleNamespace(stop_reason=answer.stop_reason, content=answer.content)
    except (ValueError, AttributeError) as exc:
        raise _AttemptError("answer is no message", retry=False) from exc


def _status_failure(exc: urllib.error.HTTPError) -> _AttemptError:
    try:
        error = json.loads(exc.read())["error"]
        reason = f"{error['type']}: {error['message']}"
    except (OSError, http.client.HTTPException, ValueError, KeyError, TypeError):
        reason = str(exc.reason)
    told = exc.headers.get("x-should-retry")
    retry = told == "true" if told in ("true", "false") else _is_passing(exc.code)
    return _AttemptError(
        f"HTTP {exc.code} {reason}", retry=retry, wait_s=_asked_wait(exc.headers), refused=True
    )


def _is_passing(status: int) -> bool:
    return status in (408, 409, 429) or status >= 500  # noqa: PLR2004 -- HTTP status codes


def _asked_wait(headers: Message) -> float | None:
    try:
        seconds = float(headers.get("retry-after", ""))
    except ValueError:
        return None
    return max(seconds, 0) if math.isfinite(seconds) else None


class _NoRedirect(urllib.request.HTTPRedirectHandler):
    """The API never redirects, and a followed redirect would carry the key along."""

    def redirect_request(self, *_: Any) -> None:  # noqa: ANN401 -- the base class's arguments
        return None


class _KeepAliveConnection(http.client.HTTPSConnection):
    """Says nothing for minutes while Claude reads a photo: keep routers from dropping it."""

    def connect(self) -> None:
        super().connect()
        self.sock.setsockopt(socket.SOL_SOCKET, socket.SO_KEEPALIVE, 1)
        for name, value in (("TCP_KEEPIDLE", 60), ("TCP_KEEPINTVL", 60), ("TCP_KEEPCNT", 5)):
            if (option := getattr(socket, name, None)) is not None:  # not on every system
                self.sock.setsockopt(socket.IPPROTO_TCP, option, value)


class _KeepAliveHandler(urllib.request.HTTPSHandler):
    def https_open(self, req: urllib.request.Request) -> http.client.HTTPResponse:
        return self.do_open(_KeepAliveConnection, req, context=ssl.create_default_context())
