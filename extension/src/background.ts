/**
 * background.ts — DAOlicious service worker (central fetcher).
 *
 * Responsibilities:
 *  - Receives VerdictRequest and BatchRequest from content scripts via
 *    browser.runtime.onMessage.
 *  - Reads backendUrl + token FRESH from browser.storage.local on
 *    EVERY request (MV3 freeze protection: no worker state across requests).
 *  - Forwards requests to the backend (default: online app
 *    https://daolicious.fly.dev; locally e.g. http://localhost:5241).
 *    Auth: X-DAO-Token with the personal token (lib/config.ts).
 *  - Maps HTTP status codes and network errors to the defined ErrorCodes.
 *  - The token never leaves this worker towards content scripts.
 *  - Keeps the traffic light registered on the person's own sites (lib/own-sites-sync.ts).
 *
 * Storage contract (single source of truth: lib/config.ts):
 *   browser.storage.local["backendUrl"] — e.g. "https://daolicious.fly.dev"
 *   browser.storage.local["token"]      — password or API token
 *
 * Note: `browser` is used as a global variable (no direct import of
 * webextension-polyfill) so tests can inject it via vi.stubGlobal("browser", ...).
 * In the real extension context the polyfill or the browser itself sets
 * `globalThis.browser`.
 */

import browser from "webextension-polyfill";

import {
  isVerdictRequest,
  isBatchRequest,
  isVerdictOkResponse,
  isBatchOkResponse,
  type ExtensionResponse,
  type ErrorCode,
  type VerdictOkResponse,
  type BatchOkResponse,
  type ErrorResponse,
} from "./lib/messages";
import { authHeaders, resolveConfig, type BackendConfig } from "./lib/config";
import { syncOwnSites, watchOwnSites } from "./lib/own-sites-sync";

// ---------------------------------------------------------------------------
// Constants
// ---------------------------------------------------------------------------

/**
 * Timeout for all backend requests. Ingest can take several seconds, and the
 * online app sleeps when idle (Fly.io autostop) — the cold start comes on top.
 */
const REQUEST_TIMEOUT_MS = 45_000;

// ---------------------------------------------------------------------------
// Storage access (always fresh, never cached)
// ---------------------------------------------------------------------------

async function readConfig(): Promise<BackendConfig> {
  const stored = await browser.storage.local.get(["backendUrl", "token"]);
  return resolveConfig(stored);
}

// ---------------------------------------------------------------------------
// HTTP error → ErrorCode mapping
// ---------------------------------------------------------------------------

/** Known error codes the backend can return directly. */
const KNOWN_ERROR_CODES = new Set<ErrorCode>([
  "invalid_url",
  "import_failed",
  "import_inconsistent",
  "unauthorized",
  "backend_unreachable",
  "bad_request",
  "unknown",
]);

function isKnownErrorCode(value: unknown): value is ErrorCode {
  return typeof value === "string" && KNOWN_ERROR_CODES.has(value as ErrorCode);
}

async function mapErrorResponse(status: number, response: Response): Promise<ErrorResponse> {
  // 401: always unauthorized, ignore body
  if (status === 401) {
    return { ok: false, error: "unauthorized" };
  }

  // Try to parse the body as JSON to take over the backend ErrorCode
  let bodyError: string | undefined;
  let bodyDetail: string | undefined;
  try {
    const body = await response.json() as Record<string, unknown>;
    if (isKnownErrorCode(body["error"])) {
      bodyError = body["error"] as string;
    }
    if (typeof body["detail"] === "string") {
      bodyDetail = body["detail"];
    }
  } catch {
    // JSON parsing failed — ignore
  }

  // 502: import_failed or import_inconsistent from body, else unknown
  if (status === 502) {
    const code: ErrorCode =
      bodyError === "import_failed" || bodyError === "import_inconsistent"
        ? bodyError
        : "unknown";
    const result: ErrorResponse = { ok: false, error: code };
    if (bodyDetail) result.detail = bodyDetail;
    return result;
  }

  // 400: invalid_url or bad_request from body, else bad_request
  if (status === 400) {
    const code: ErrorCode =
      bodyError === "invalid_url" || bodyError === "bad_request"
        ? bodyError
        : "bad_request";
    const result: ErrorResponse = { ok: false, error: code };
    if (bodyDetail) result.detail = bodyDetail;
    return result;
  }

  // Everything else: unknown (e.g. 500)
  const result: ErrorResponse = { ok: false, error: "unknown" };
  if (bodyDetail) result.detail = bodyDetail;
  return result;
}

// ---------------------------------------------------------------------------
// Backend requests
// ---------------------------------------------------------------------------

/**
 * The backend's HTTP success format is status-code based and has NO `ok`
 * field (see Api/VerdictContracts.cs: only data such as `verdicts` or
 * `verdict`/`known`/`imported`/`flagSummary`). `ok: true` is the
 * discriminator of the INTERNAL worker→content-script protocol (messages.ts).
 * On HTTP 200 we add it before validating the body against the internal
 * OK guards. Non-objects stay unchanged → the guard fails.
 */
function withOkFlag(body: unknown): unknown {
  if (body === null || typeof body !== "object" || Array.isArray(body)) {
    return body;
  }
  return { ok: true, ...(body as Record<string, unknown>) };
}

async function fetchVerdict(
  config: BackendConfig,
  url: string
): Promise<ExtensionResponse> {
  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), REQUEST_TIMEOUT_MS);

  try {
    const response = await fetch(`${config.backendUrl}/api/recipe-verdict`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        ...authHeaders(config),
      },
      body: JSON.stringify({ url }),
      signal: controller.signal,
    });

    if (response.ok) {
      const body: unknown = withOkFlag(await response.json());
      // Type guard: invalid backend body → unknown instead of a blind cast
      if (!isVerdictOkResponse(body)) return { ok: false, error: "unknown" };
      return body;
    }

    return await mapErrorResponse(response.status, response);
  } catch {
    // Network error or AbortError (timeout)
    return { ok: false, error: "backend_unreachable" };
  } finally {
    clearTimeout(timeout);
  }
}

async function fetchBatch(
  config: BackendConfig,
  ids: string[],
  urls?: string[]
): Promise<ExtensionResponse> {
  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), REQUEST_TIMEOUT_MS);

  try {
    const response = await fetch(`${config.backendUrl}/api/verdicts/batch`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        ...authHeaders(config),
      },
      body: JSON.stringify(urls === undefined ? { ids } : { ids, urls }),
      signal: controller.signal,
    });

    if (response.ok) {
      const body: unknown = withOkFlag(await response.json());
      // Type guard: invalid backend body → unknown instead of a blind cast
      if (!isBatchOkResponse(body)) return { ok: false, error: "unknown" };
      return body;
    }

    return await mapErrorResponse(response.status, response);
  } catch {
    return { ok: false, error: "backend_unreachable" };
  } finally {
    clearTimeout(timeout);
  }
}

// ---------------------------------------------------------------------------
// onMessage handler (exported for tests)
// ---------------------------------------------------------------------------

/**
 * Handles an incoming message from a content script.
 * Registered as the onMessage listener and directly callable from tests.
 */
export async function handleMessage(message: unknown): Promise<ExtensionResponse> {
  // Read config fresh from storage (no cached state — MV3!)
  const config = await readConfig();

  if (isVerdictRequest(message)) {
    return fetchVerdict(config, message.url);
  }

  if (isBatchRequest(message)) {
    return fetchBatch(config, message.ids, message.urls);
  }

  // Unknown message type — ignore
  return { ok: false, error: "unknown" };
}

// ---------------------------------------------------------------------------
// Register onMessage listener
// ---------------------------------------------------------------------------

browser.runtime.onMessage.addListener(
  (message: unknown): Promise<ExtensionResponse> => {
    return handleMessage(message);
  }
);

// ---------------------------------------------------------------------------
// First-time setup without a toolbar button
//
// The extension deliberately has NO toolbar button (no action in the manifest) —
// interaction goes through the clickable badge on recipe pages. So that the
// setup (password) can still be found, the options page opens automatically
// after install/update AS LONG AS no password/token is set. The backend URL
// has a default (online app) and does not count.
// ---------------------------------------------------------------------------

async function openOptionsIfUnconfigured(): Promise<void> {
  try {
    const config = await readConfig();
    if (config.token.length === 0) {
      await browser.runtime.openOptionsPage();
    }
  } catch {
    // Storage/options not available → ignore silently
  }
}

browser.runtime.onInstalled.addListener(() => {
  void openOptionsIfUnconfigured();
  void syncOwnSites();
});

// Own sites from the options page: keep their content scripts registered (own-sites-sync.ts).
watchOwnSites();
