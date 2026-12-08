/**
 * messages.ts — Shared Message Contracts for the DAOlicious Browser Extension.
 *
 * This file is the SINGLE SOURCE OF TRUTH for all message types exchanged
 * between content scripts (T5) and the background service worker (T4).
 *
 * T4 (background.ts) CONSUMES: VerdictRequest, BatchRequest
 * T4 PRODUCES:                 VerdictOkResponse, BatchOkResponse, ErrorResponse
 * T5 (content-*.ts) PRODUCES:  VerdictRequest, BatchRequest
 * T5 CONSUMES:                 VerdictOkResponse, BatchOkResponse, ErrorResponse
 *
 * All type guards use `unknown` input so callers can safely narrow
 * `browser.runtime.onMessage` payloads without unsafe casts.
 *
 * Backend contract reference (§4.3 / §4.4 of chefkoch-extension.md):
 *   POST /api/recipe-verdict → VerdictOkResponse | ErrorResponse
 *   POST /api/verdicts/batch → BatchOkResponse   | ErrorResponse
 *
 * Do NOT import browser-extension or DOM APIs here — this file must be
 * importable in pure Node/vitest contexts.
 */

// ---------------------------------------------------------------------------
// Verdict enum (mirrors C# Domain/Enums.cs: Green=0, Yellow=1, Red=2)
// Serialised as string names by the backend (JsonStringEnumConverter).
// ---------------------------------------------------------------------------

/** The three tolerance verdicts. Maps to `Verdict` enum in C# domain. */
export type Verdict = "Green" | "Yellow" | "Red";

const VALID_VERDICTS = new Set<string>(["Green", "Yellow", "Red"]);

/** Narrows an unknown value to `Verdict`. */
export function isVerdict(value: unknown): value is Verdict {
  return typeof value === "string" && VALID_VERDICTS.has(value);
}

// ---------------------------------------------------------------------------
// Request messages (Content Script → Background Worker)
// ---------------------------------------------------------------------------

/**
 * Request a single-recipe verdict.
 * Background worker calls POST /api/recipe-verdict.
 * If the recipe is unknown, the backend triggers an ingest.
 */
export interface VerdictRequest {
  type: "verdict";
  /** Full recipe page URL: Chefkoch (https://www.chefkoch.de/rezepte/<id>/...) or another portal. */
  url: string;
}

/**
 * Request verdicts for a batch of already-known recipe IDs.
 * Background worker calls POST /api/verdicts/batch.
 * Unknown IDs are silently omitted from the response — no ingest is triggered.
 */
export interface BatchRequest {
  type: "batch";
  /** Array of stable recipe IDs (`chefkoch-<digits>` or `web-<16 hex>`). */
  ids: string[];
  /**
   * Optional recipe page addresses (portal list pages). The backend maps each to its
   * recipe ID, so the extension keeps no copy of that rule.
   */
  urls?: string[];
}

/** Union of all outgoing message types. */
export type ExtensionRequest = VerdictRequest | BatchRequest;

/**
 * NOTE for T4 (background.ts) — Token/URL storage contract:
 * Backend URL and authentication token are stored directly in
 * `browser.storage.local` (keys: `"backendUrl"`, `"token"`).
 * They are NOT transmitted via runtime messages — the background worker reads
 * them fresh from storage on every request (avoids frozen-worker state issues
 * in MV3 service workers). Content scripts never see the token.
 * Options page writes to storage via the browser.storage API directly.
 * No message type is needed for token management.
 */

// ---------------------------------------------------------------------------
// Response messages (Background Worker → Content Script)
// ---------------------------------------------------------------------------

/**
 * Successful response to a VerdictRequest.
 * Corresponds to the 200 OK body of POST /api/recipe-verdict.
 */
export interface VerdictOkResponse {
  ok: true;
  /** Stable recipe ID, e.g. `"chefkoch-4432551781096876"`. */
  id: string;
  /** Tolerance verdict as a string name (never a numeric value). */
  verdict: Verdict;
  /** Whether the recipe was already in the local DB (true) or freshly ingested (true+imported). */
  known: boolean;
  /** Whether the backend ran the ingest pipeline for this request. */
  imported: boolean;
  /**
   * Human-readable flag list for tooltip display ("why yellow?").
   * Example: ["Tomate (Histamin)", "Sahne (Laktose)"]
   * NEVER contains SIGHI raw data — only display-safe strings from the server.
   */
  flagSummary: string[];
}

/**
 * Successful response to a BatchRequest.
 * Corresponds to the 200 OK body of POST /api/verdicts/batch.
 * Only IDs present in the DB appear in the map; unknown IDs are omitted.
 */
export interface BatchOkResponse {
  ok: true;
  /**
   * Map from recipe ID (or, for `urls`, the address as sent) to Verdict. Only contains
   * entries for known recipes.
   */
  verdicts: Record<string, Verdict>;
  /** For addresses sent as `urls`: address → recipe ID (for the link into the app). */
  urlIds?: Record<string, string> | null;
}

/** Error codes mirroring backend error responses and network failures. */
export type ErrorCode =
  | "invalid_url"          // 400: URL not a valid Chefkoch recipe URL
  | "import_failed"        // 502: Ingest pipeline returned Failed
  | "import_inconsistent"  // 502: Ingest returned Success but row still missing
  | "unauthorized"         // 401: missing or incorrect X-DAO-Token
  | "backend_unreachable"  // network timeout / connection refused
  | "bad_request"          // 400: other bad request (e.g. too many IDs in batch)
  | "unknown";             // catch-all for unexpected backend error codes (e.g. HTTP 500)

const VALID_ERROR_CODES = new Set<string>([
  "invalid_url",
  "import_failed",
  "import_inconsistent",
  "unauthorized",
  "backend_unreachable",
  "bad_request",
  "unknown",
]);

/**
 * Error response for any failed request.
 * Returned by the background worker for both verdict and batch requests.
 */
export interface ErrorResponse {
  ok: false;
  error: ErrorCode;
  /** Optional human-readable detail (from backend `"detail"` field). */
  detail?: string;
}

/** Union of all incoming response types. */
export type ExtensionResponse = VerdictOkResponse | BatchOkResponse | ErrorResponse;

// ---------------------------------------------------------------------------
// Type guards for request messages
// ---------------------------------------------------------------------------

/**
 * Narrows `unknown` to `VerdictRequest`.
 * Safe to use directly on `browser.runtime.onMessage` payloads.
 */
export function isVerdictRequest(value: unknown): value is VerdictRequest {
  if (value === null || typeof value !== "object") return false;
  const v = value as Record<string, unknown>;
  return v["type"] === "verdict" && typeof v["url"] === "string";
}

/**
 * Narrows `unknown` to `BatchRequest`.
 * Safe to use directly on `browser.runtime.onMessage` payloads.
 */
export function isBatchRequest(value: unknown): value is BatchRequest {
  if (value === null || typeof value !== "object") return false;
  const v = value as Record<string, unknown>;
  return (
    v["type"] === "batch" &&
    Array.isArray(v["ids"]) &&
    (v["urls"] === undefined || Array.isArray(v["urls"]))
  );
}

// ---------------------------------------------------------------------------
// Type guards for response messages
// ---------------------------------------------------------------------------

/**
 * Narrows `unknown` to `VerdictOkResponse`.
 * Use after receiving a background-worker response to a verdict request.
 */
export function isVerdictOkResponse(value: unknown): value is VerdictOkResponse {
  if (value === null || typeof value !== "object") return false;
  const v = value as Record<string, unknown>;
  return (
    v["ok"] === true &&
    typeof v["id"] === "string" &&
    isVerdict(v["verdict"]) &&
    typeof v["known"] === "boolean" &&
    typeof v["imported"] === "boolean" &&
    Array.isArray(v["flagSummary"])
  );
}

/**
 * Narrows `unknown` to `BatchOkResponse`.
 * Use after receiving a background-worker response to a batch request.
 */
export function isBatchOkResponse(value: unknown): value is BatchOkResponse {
  if (value === null || typeof value !== "object") return false;
  const v = value as Record<string, unknown>;
  return (
    v["ok"] === true &&
    v["verdicts"] !== null &&
    typeof v["verdicts"] === "object" &&
    !Array.isArray(v["verdicts"])
  );
}

/**
 * Narrows `unknown` to `ErrorResponse`.
 * Use when `ok === false` to get typed access to the error code.
 */
export function isErrorResponse(value: unknown): value is ErrorResponse {
  if (value === null || typeof value !== "object") return false;
  const v = value as Record<string, unknown>;
  return (
    v["ok"] === false &&
    typeof v["error"] === "string" &&
    VALID_ERROR_CODES.has(v["error"] as string)
  );
}
