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
    });
  });

  it("takes over stored values", () => {
    expect(
      resolveConfig({ backendUrl: "http://localhost:5241/", token: " secret " })
    ).toEqual({ backendUrl: "http://localhost:5241", token: "secret" });
  });

  it("falls back to the online app on a broken URL", () => {
    expect(resolveConfig({ backendUrl: "ftp://x" }).backendUrl).toBe(DEFAULT_BACKEND_URL);
  });
});

describe("authHeaders", () => {
  it("sends only the token header", () => {
    expect(authHeaders({ backendUrl: DEFAULT_BACKEND_URL, token: "dao_secret" })).toEqual({
      "X-DAO-Token": "dao_secret",
    });
  });

  it("no auth headers without a token", () => {
    expect(authHeaders({ backendUrl: DEFAULT_BACKEND_URL, token: "" })).toEqual({});
  });
});

describe("originPattern", () => {
  it("returns a host pattern without port", () => {
    expect(originPattern("http://localhost:5241")).toBe("http://localhost/*");
    expect(originPattern("https://example.org/dao")).toBe("https://example.org/*");
  });
});
