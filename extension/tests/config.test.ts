import { describe, it, expect } from "vitest";
import {
  DEFAULT_BACKEND_URL,
  authHeaders,
  normalizeBackendUrl,
  originPattern,
  resolveConfig,
} from "../src/lib/config";

describe("normalizeBackendUrl", () => {
  it.each([
    ["https://daolicious.fly.dev", "https://daolicious.fly.dev"],
    ["  https://daolicious.fly.dev/  ", "https://daolicious.fly.dev"],
    ["daolicious.fly.dev", "https://daolicious.fly.dev"],
    ["localhost:5241", "http://localhost:5241"],
    ["http://localhost:5241/", "http://localhost:5241"],
    ["https://example.org/dao/", "https://example.org/dao"],
  ])("%s → %s", (input, expected) => {
    expect(normalizeBackendUrl(input)).toBe(expected);
  });

  it.each(["", "   ", "ftp://example.org", "http://"])("invalid: %j", (input) => {
    expect(normalizeBackendUrl(input)).toBeUndefined();
  });
});

describe("resolveConfig", () => {
  it("uses the online app as default when nothing is stored", () => {
    expect(resolveConfig({})).toEqual({
      backendUrl: DEFAULT_BACKEND_URL,
      token: "",
      user: "dao",
    });
  });

  it("takes over stored values", () => {
    expect(
      resolveConfig({ backendUrl: "http://localhost:5241/", token: "secret", user: "marvin" })
    ).toEqual({ backendUrl: "http://localhost:5241", token: "secret", user: "marvin" });
  });

  it("falls back to the online app on a broken URL", () => {
    expect(resolveConfig({ backendUrl: "ftp://x" }).backendUrl).toBe(DEFAULT_BACKEND_URL);
  });
});

describe("authHeaders", () => {
  it("sends token and Basic Auth with the same secret", () => {
    const headers = authHeaders({ backendUrl: DEFAULT_BACKEND_URL, token: "secret", user: "dao" });
    expect(headers["X-DAO-Token"]).toBe("secret");
    expect(headers["Authorization"]).toBe(`Basic ${btoa("dao:secret")}`);
  });

  it("encodes umlauts as UTF-8", () => {
    const headers = authHeaders({ backendUrl: DEFAULT_BACKEND_URL, token: "käse", user: "dao" });
    const decoded = new TextDecoder().decode(
      Uint8Array.from(atob(headers["Authorization"]!.slice(6)), (c) => c.charCodeAt(0))
    );
    expect(decoded).toBe("dao:käse");
  });

  it("no auth headers without a token", () => {
    expect(authHeaders({ backendUrl: DEFAULT_BACKEND_URL, token: "", user: "dao" })).toEqual({});
  });
});

describe("originPattern", () => {
  it("returns a host pattern without port", () => {
    expect(originPattern("http://localhost:5241")).toBe("http://localhost/*");
    expect(originPattern("https://example.org/dao")).toBe("https://example.org/*");
  });
});
