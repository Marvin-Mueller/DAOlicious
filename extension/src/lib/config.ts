/**
 * config.ts — Backend configuration of the extension (pure, no browser APIs).
 *
 * Storage keys in browser.storage.local:
 *   "backendUrl" — e.g. "https://daolicious.fly.dev" or "http://localhost:5241"
 *   "token"      — personal extension token (online app, Settings → your person → Zugang)
 *                  or the local API token
 *
 * Authentication: the `X-DAO-Token` header carries either a personal token
 * (`dao_…`, ADR 0015) or the local backend's Daolicious:Api:Token.
 */

/** The hosted DAOlicious instance. Default when nothing is configured. */
export const DEFAULT_BACKEND_URL = "https://daolicious.fly.dev";

/** Local backend (dotnet run, http profile). */
export const LOCAL_BACKEND_URL = "http://localhost:5241";

export interface BackendConfig {
  backendUrl: string;
  token: string;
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
  return {
    backendUrl: normalizeBackendUrl(rawUrl) ?? DEFAULT_BACKEND_URL,
    token: typeof stored["token"] === "string" ? stored["token"].trim() : "",
  };
}

/**
 * Auth headers for a backend request. Without a token no headers — the
 * backend then answers 401 and the extension shows "unauthorized".
 */
export function authHeaders(config: BackendConfig): Record<string, string> {
  if (config.token.length === 0) return {};
  return { "X-DAO-Token": config.token };
}
