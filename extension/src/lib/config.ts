/**
 * config.ts — Backend configuration of the extension (pure, no browser APIs).
 *
 * Storage keys in browser.storage.local:
 *   "backendUrl" — e.g. "https://daolicious.fly.dev" or "http://localhost:5241"
 *   "token"      — password of the online app or local API token
 *   "user"       — user name for Basic Auth (default "dao")
 *
 * Authentication: the backend accepts EITHER the `X-DAO-Token` header
 * (local backend, Daolicious:Api:Token) OR Basic Auth with the website
 * password (online app, Daolicious:Auth). The extension sends both with the
 * same secret, so a single field covers both cases.
 */

/** The hosted DAOlicious instance. Default when nothing is configured. */
export const DEFAULT_BACKEND_URL = "https://daolicious.fly.dev";

/** Local backend (dotnet run, http profile). */
export const LOCAL_BACKEND_URL = "http://localhost:5241";

/** Default user name of the online app (Basic Auth). */
export const DEFAULT_USER = "dao";

export interface BackendConfig {
  backendUrl: string;
  token: string;
  user: string;
}

/**
 * Normalises an entered backend URL: trims it, adds a missing scheme
 * (https://, http:// for localhost) and removes a trailing path slash.
 * Returns `undefined` when the input does not make an http(s) URL.
 */
export function normalizeBackendUrl(input: string): string | undefined {
  let value = input.trim();
  if (value.length === 0) return undefined;
  if (!/^[a-z][a-z0-9+.-]*:\/\//i.test(value)) {
    const isLocal = /^(localhost|127\.0\.0\.1)(:|\/|$)/i.test(value);
    value = `${isLocal ? "http" : "https"}://${value}`;
  }
  let parsed: URL;
  try {
    parsed = new URL(value);
  } catch {
    return undefined;
  }
  if (parsed.protocol !== "http:" && parsed.protocol !== "https:") return undefined;
  const path = parsed.pathname.replace(/\/+$/, "");
  return `${parsed.protocol}//${parsed.host}${path}`;
}

/** Origin pattern for browser.permissions (e.g. "https://example.org/*"). */
export function originPattern(backendUrl: string): string {
  const parsed = new URL(backendUrl);
  return `${parsed.protocol}//${parsed.hostname}/*`;
}

/**
 * Builds a complete configuration from stored (unvalidated) values.
 * Missing or invalid URL → online app as the default.
 */
export function resolveConfig(stored: Record<string, unknown>): BackendConfig {
  const rawUrl = typeof stored["backendUrl"] === "string" ? stored["backendUrl"] : "";
  const rawUser = typeof stored["user"] === "string" ? stored["user"].trim() : "";
  return {
    backendUrl: normalizeBackendUrl(rawUrl) ?? DEFAULT_BACKEND_URL,
    token: typeof stored["token"] === "string" ? stored["token"] : "",
    user: rawUser.length > 0 ? rawUser : DEFAULT_USER,
  };
}

/** UTF-8-safe Base64 (btoa alone only handles Latin-1). */
function base64Utf8(text: string): string {
  const bytes = new TextEncoder().encode(text);
  let binary = "";
  for (const b of bytes) binary += String.fromCharCode(b);
  return btoa(binary);
}

/**
 * Auth headers for a backend request. Without a token no headers — the
 * backend then answers 401 and the extension shows "unauthorized".
 */
export function authHeaders(config: BackendConfig): Record<string, string> {
  if (config.token.length === 0) return {};
  return {
    "X-DAO-Token": config.token,
    Authorization: `Basic ${base64Utf8(`${config.user}:${config.token}`)}`,
  };
}
