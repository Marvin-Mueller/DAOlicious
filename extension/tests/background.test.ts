/**
 * background.test.ts — tests for background.ts (service worker / central fetcher)
 *
 * TDD: the tests were written BEFORE the implementation.
 *
 * Mock strategy:
 *  - webextension-polyfill: via vi.mock + vi.hoisted (mutable mock object)
 *  - globalThis.fetch: via vi.stubGlobal("fetch", ...)
 *  - handleMessage is imported directly (from background.ts)
 *
 * Why not `import("../src/background")` + extracting the listener?
 * The module top level calls `browser.runtime.onMessage.addListener(...)`;
 * the browser mock has to be in place BEFORE the first import. We export
 * handleMessage as a pure function and test it directly.
 */

import { describe, it, expect, vi, beforeEach } from "vitest";
import type { VerdictOkResponse, BatchOkResponse, ErrorResponse } from "../src/lib/messages";

// ---------------------------------------------------------------------------
// vi.hoisted: mutable mock object that vi.mock (hoisted) can reference
// ---------------------------------------------------------------------------

const browserMockState = vi.hoisted(() => ({
  storageValues: {
    backendUrl: "http://localhost:5241",
    token: "test-token-abc",
  } as Record<string, unknown>,
  storageMock: {
    get: vi.fn(),
    set: vi.fn(),
  },
  onMessageAddListener: vi.fn(),
  onInstalledAddListener: vi.fn(),
  openOptionsPage: vi.fn(),
  sendMessage: vi.fn(),
}));

// ---------------------------------------------------------------------------
// Module mock (hoisted, runs before all imports)
// ---------------------------------------------------------------------------

vi.mock("webextension-polyfill", () => ({
  default: {
    storage: {
      local: {
        get: (...args: unknown[]) => browserMockState.storageMock.get(...args),
        set: (...args: unknown[]) => browserMockState.storageMock.set(...args),
      },
    },
    runtime: {
      onMessage: {
        addListener: (...args: unknown[]) => browserMockState.onMessageAddListener(...args),
      },
      onInstalled: {
        addListener: (...args: unknown[]) => browserMockState.onInstalledAddListener(...args),
      },
      sendMessage: (...args: unknown[]) => browserMockState.sendMessage(...args),
      openOptionsPage: () => browserMockState.openOptionsPage(),
    },
  },
}));

// ---------------------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------------------

/** Sets up storageMock.get to return the given storageValues. */
function setupStorageMock(values: Record<string, unknown> = browserMockState.storageValues) {
  browserMockState.storageMock.get.mockImplementation(async (keys: string | string[] | null) => {
    if (keys === null) return { ...values };
    const ks = Array.isArray(keys) ? keys : [keys];
    const result: Record<string, unknown> = {};
    for (const k of ks) {
      if (k in values) result[k] = values[k];
    }
    return result;
  });
}

/** Creates a minimal fetch mock that returns a fixed response. */
function makeFetchMock(
  status: number,
  body: unknown,
  ok: boolean = status >= 200 && status < 300
) {
  return vi.fn().mockResolvedValue({
    ok,
    status,
    json: vi.fn().mockResolvedValue(body),
    text: vi.fn().mockResolvedValue(JSON.stringify(body)),
  });
}

// ---------------------------------------------------------------------------
// Tests
// ---------------------------------------------------------------------------

describe("background.ts — handleMessage", () => {
  beforeEach(() => {
    vi.resetModules();
    vi.resetAllMocks();
    // Restore the default storage values
    browserMockState.storageValues = {
      backendUrl: "http://localhost:5241",
      token: "test-token-abc",
    };
    setupStorageMock(browserMockState.storageValues);
  });

  /** Imports handleMessage fresh after the mock setup. */
  async function getHandleMessage() {
    const mod = await import("../src/background");
    return mod.handleMessage;
  }

  // -------------------------------------------------------------------------
  // VerdictRequest — success case
  // -------------------------------------------------------------------------

  describe("VerdictRequest → POST /api/recipe-verdict", () => {
    it("sends POST to the right URL with X-DAO-Token header and body {url}", async () => {
      const backendBody: VerdictOkResponse = {
        ok: true,
        id: "chefkoch-4432551781096876",
        verdict: "Yellow",
        known: true,
        imported: false,
        flagSummary: ["Tomate (Histamin)"],
      };
      const fetchMock = makeFetchMock(200, backendBody);
      vi.stubGlobal("fetch", fetchMock);

      const handleMessage = await getHandleMessage();
      await handleMessage({
        type: "verdict",
        url: "https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html",
      });

      expect(fetchMock).toHaveBeenCalledOnce();
      const [url, options] = fetchMock.mock.calls[0] as [string, RequestInit];
      expect(url).toBe("http://localhost:5241/api/recipe-verdict");
      expect(options.method).toBe("POST");
      expect((options.headers as Record<string, string>)["X-DAO-Token"]).toBe("test-token-abc");
      expect((options.headers as Record<string, string>)["Authorization"]).toBe(
        `Basic ${btoa("dao:test-token-abc")}`
      );
      const bodyParsed = JSON.parse(options.body as string);
      expect(bodyParsed).toEqual({
        url: "https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html",
      });
    });

    it("passes VerdictOkResponse on correctly (200)", async () => {
      const backendBody: VerdictOkResponse = {
        ok: true,
        id: "chefkoch-4432551781096876",
        verdict: "Green",
        known: true,
        imported: true,
        flagSummary: [],
      };
      vi.stubGlobal("fetch", makeFetchMock(200, backendBody));

      const handleMessage = await getHandleMessage();
      const result = await handleMessage({
        type: "verdict",
        url: "https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html",
      }) as VerdictOkResponse;

      expect(result).toMatchObject({
        ok: true,
        id: "chefkoch-4432551781096876",
        verdict: "Green",
        known: true,
        imported: true,
        flagSummary: [],
      });
    });

    it("reads backendUrl and token fresh from storage (no cached state)", async () => {
      vi.stubGlobal("fetch", makeFetchMock(200, {
        ok: true,
        id: "chefkoch-1",
        verdict: "Green",
        known: true,
        imported: false,
        flagSummary: [],
      }));

      const handleMessage = await getHandleMessage();
      await handleMessage({
        type: "verdict",
        url: "https://www.chefkoch.de/rezepte/1/Test.html",
      });

      // storage.local.get must have been called
      expect(browserMockState.storageMock.get).toHaveBeenCalled();
    });
  });

  // -------------------------------------------------------------------------
  // BatchRequest — success case
  // -------------------------------------------------------------------------

  describe("BatchRequest → POST /api/verdicts/batch", () => {
    it("sends POST to the right URL with body {ids}", async () => {
      const backendBody: BatchOkResponse = {
        ok: true,
        verdicts: { "chefkoch-123": "Green", "chefkoch-789": "Red" },
      };
      const fetchMock = makeFetchMock(200, backendBody);
      vi.stubGlobal("fetch", fetchMock);

      const handleMessage = await getHandleMessage();
      await handleMessage({
        type: "batch",
        ids: ["chefkoch-123", "chefkoch-456", "chefkoch-789"],
      });

      expect(fetchMock).toHaveBeenCalledOnce();
      const [url, options] = fetchMock.mock.calls[0] as [string, RequestInit];
      expect(url).toBe("http://localhost:5241/api/verdicts/batch");
      expect(options.method).toBe("POST");
      const bodyParsed = JSON.parse(options.body as string);
      expect(bodyParsed).toEqual({
        ids: ["chefkoch-123", "chefkoch-456", "chefkoch-789"],
      });
    });

    it("passes BatchOkResponse on correctly (200)", async () => {
      const backendBody: BatchOkResponse = {
        ok: true,
        verdicts: { "chefkoch-123": "Green" },
      };
      vi.stubGlobal("fetch", makeFetchMock(200, backendBody));

      const handleMessage = await getHandleMessage();
      const result = await handleMessage({
        type: "batch",
        ids: ["chefkoch-123"],
      }) as BatchOkResponse;

      expect(result).toMatchObject({
        ok: true,
        verdicts: { "chefkoch-123": "Green" },
      });
    });
  });

  // -------------------------------------------------------------------------
  // Error mapping
  // -------------------------------------------------------------------------

  describe("Error mapping", () => {
    it("401 → {ok:false, error:'unauthorized'}", async () => {
      vi.stubGlobal("fetch", makeFetchMock(401, { error: "unauthorized" }, false));

      const handleMessage = await getHandleMessage();
      const result = await handleMessage({
        type: "verdict",
        url: "https://www.chefkoch.de/rezepte/1/Test.html",
      }) as ErrorResponse;

      expect(result.ok).toBe(false);
      expect(result.error).toBe("unauthorized");
    });

    it("502 with import_failed → {ok:false, error:'import_failed'}", async () => {
      vi.stubGlobal("fetch", makeFetchMock(502, { error: "import_failed", detail: "Scraping fehlgeschlagen" }, false));

      const handleMessage = await getHandleMessage();
      const result = await handleMessage({
        type: "verdict",
        url: "https://www.chefkoch.de/rezepte/1/Test.html",
      }) as ErrorResponse;

      expect(result.ok).toBe(false);
      expect(result.error).toBe("import_failed");
    });

    it("502 with import_inconsistent → {ok:false, error:'import_inconsistent'}", async () => {
      vi.stubGlobal("fetch", makeFetchMock(502, { error: "import_inconsistent" }, false));

      const handleMessage = await getHandleMessage();
      const result = await handleMessage({
        type: "verdict",
        url: "https://www.chefkoch.de/rezepte/1/Test.html",
      }) as ErrorResponse;

      expect(result.ok).toBe(false);
      expect(result.error).toBe("import_inconsistent");
    });

    it("400 with invalid_url → {ok:false, error:'invalid_url'}", async () => {
      vi.stubGlobal("fetch", makeFetchMock(400, { error: "invalid_url" }, false));

      const handleMessage = await getHandleMessage();
      const result = await handleMessage({
        type: "verdict",
        url: "https://www.chefkoch.de/rezepte/1/Test.html",
      }) as ErrorResponse;

      expect(result.ok).toBe(false);
      expect(result.error).toBe("invalid_url");
    });

    it("network error (fetch throws) → {ok:false, error:'backend_unreachable'}", async () => {
      vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new Error("ECONNREFUSED")));

      const handleMessage = await getHandleMessage();
      const result = await handleMessage({
        type: "verdict",
        url: "https://www.chefkoch.de/rezepte/1/Test.html",
      }) as ErrorResponse;

      expect(result.ok).toBe(false);
      expect(result.error).toBe("backend_unreachable");
    });

    it("AbortError (Timeout) → {ok:false, error:'backend_unreachable'}", async () => {
      const abortError = new DOMException("Aborted", "AbortError");
      vi.stubGlobal("fetch", vi.fn().mockRejectedValue(abortError));

      const handleMessage = await getHandleMessage();
      const result = await handleMessage({
        type: "verdict",
        url: "https://www.chefkoch.de/rezepte/1/Test.html",
      }) as ErrorResponse;

      expect(result.ok).toBe(false);
      expect(result.error).toBe("backend_unreachable");
    });

    it("missing backendUrl → online app as default", async () => {
      setupStorageMock({ token: "test-token" });
      const fetchMock = makeFetchMock(200, { verdicts: {} });
      vi.stubGlobal("fetch", fetchMock);

      const handleMessage = await getHandleMessage();
      const result = await handleMessage({ type: "batch", ids: [] });

      const calledUrl = fetchMock.mock.calls[0]?.[0] as string;
      expect(calledUrl).toBe("https://daolicious.fly.dev/api/verdicts/batch");
      expect(result.ok).toBe(true);
    });

    it("unknown HTTP error (500) → {ok:false, error:'unknown'}", async () => {
      vi.stubGlobal("fetch", makeFetchMock(500, { error: "internal_server_error" }, false));

      const handleMessage = await getHandleMessage();
      const result = await handleMessage({
        type: "verdict",
        url: "https://www.chefkoch.de/rezepte/1/Test.html",
      }) as ErrorResponse;

      expect(result.ok).toBe(false);
      expect(result.error).toBe("unknown");
    });
  });

  // -------------------------------------------------------------------------
  // Token safety
  // -------------------------------------------------------------------------

  describe("Token safety", () => {
    it("token is only used in the worker, never passed on to content scripts", async () => {
      const backendBody: VerdictOkResponse = {
        ok: true,
        id: "chefkoch-1",
        verdict: "Green",
        known: true,
        imported: false,
        flagSummary: [],
      };
      vi.stubGlobal("fetch", makeFetchMock(200, backendBody));

      const handleMessage = await getHandleMessage();
      const result = await handleMessage({
        type: "verdict",
        url: "https://www.chefkoch.de/rezepte/1/Test.html",
      }) as VerdictOkResponse;

      // The answer to the content script must not contain the token
      const resultStr = JSON.stringify(result);
      expect(resultStr).not.toContain("test-token-abc");
    });
  });

  // -------------------------------------------------------------------------
  // onMessage listener registered
  // -------------------------------------------------------------------------

  describe("Listener registration", () => {
    it("registers an onMessage listener on module load", async () => {
      vi.stubGlobal("fetch", vi.fn());
      await import("../src/background");
      expect(browserMockState.onMessageAddListener).toHaveBeenCalledOnce();
    });

    it("registers an onInstalled listener on module load", async () => {
      vi.stubGlobal("fetch", vi.fn());
      await import("../src/background");
      expect(browserMockState.onInstalledAddListener).toHaveBeenCalledOnce();
    });

    it("opens the options page on install when unconfigured", async () => {
      vi.stubGlobal("fetch", vi.fn());
      setupStorageMock({}); // neither backendUrl nor token
      await import("../src/background");
      const cb = browserMockState.onInstalledAddListener.mock.calls[0]?.[0] as () => void;
      cb();
      await new Promise((r) => setTimeout(r, 0));
      expect(browserMockState.openOptionsPage).toHaveBeenCalledOnce();
    });

    it("opens the options page when only the URL but no password is set", async () => {
      vi.stubGlobal("fetch", vi.fn());
      setupStorageMock({ backendUrl: "https://daolicious.fly.dev" });
      await import("../src/background");
      const cb = browserMockState.onInstalledAddListener.mock.calls[0]?.[0] as () => void;
      cb();
      await new Promise((r) => setTimeout(r, 0));
      expect(browserMockState.openOptionsPage).toHaveBeenCalledOnce();
    });

    it("does NOT open the options page when already configured", async () => {
      vi.stubGlobal("fetch", vi.fn());
      setupStorageMock({ backendUrl: "https://localhost:7061", token: "secret" });
      await import("../src/background");
      const cb = browserMockState.onInstalledAddListener.mock.calls[0]?.[0] as () => void;
      cb();
      await new Promise((r) => setTimeout(r, 0));
      expect(browserMockState.openOptionsPage).not.toHaveBeenCalled();
    });
  });
});
