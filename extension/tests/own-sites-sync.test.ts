/**
 * own-sites-sync.test.ts — registering the traffic light on a person's own sites.
 *
 * Mock strategy: webextension-polyfill via vi.mock + vi.hoisted (mutable mock object).
 */

import { describe, it, expect, vi, beforeEach } from "vitest";

const state = vi.hoisted(() => ({
  stored: {} as Record<string, unknown>,
  granted: new Set<string>(),
  registered: [] as { id: string }[],
  register: vi.fn(async (_scripts: unknown[]) => {}),
  unregister: vi.fn(async (_filter: unknown) => {}),
  listeners: {} as Record<string, (...args: unknown[]) => void>,
}));

vi.mock("webextension-polyfill", () => ({
  default: {
    storage: {
      local: { get: async () => ({ ...state.stored }) },
      onChanged: { addListener: (fn: () => void) => (state.listeners["storage"] = fn) },
    },
    permissions: {
      contains: async ({ origins }: { origins: string[] }) => origins.every((o) => state.granted.has(o)),
      onAdded: { addListener: (fn: () => void) => (state.listeners["added"] = fn) },
      onRemoved: { addListener: (fn: () => void) => (state.listeners["removed"] = fn) },
    },
    runtime: {
      onStartup: { addListener: (fn: () => void) => (state.listeners["startup"] = fn) },
    },
    scripting: {
      getRegisteredContentScripts: async () => state.registered,
      registerContentScripts: (scripts: unknown[]) => state.register(scripts),
      unregisterContentScripts: (filter: unknown) => state.unregister(filter),
    },
  },
}));

import { syncOwnSites, watchOwnSites } from "../src/lib/own-sites-sync";

beforeEach(() => {
  state.stored = {};
  state.granted = new Set();
  state.registered = [];
  state.register.mockClear();
  state.unregister.mockClear();
  state.listeners = {};
});

describe("syncOwnSites", () => {
  it("registers the detail script on an allowed own site", async () => {
    state.stored = { ownSites: ["https://www.example.org"] };
    state.granted.add("https://*.example.org/*");

    await syncOwnSites();

    expect(state.register).toHaveBeenCalledWith([
      {
        id: "dao-own-example.org",
        matches: ["https://*.example.org/*"],
        js: ["content-detail.js"],
        css: ["styles.css"],
        runAt: "document_idle",
      },
    ]);
    expect(state.unregister).not.toHaveBeenCalled();
  });

  it("skips a site whose access was revoked and unregisters its script", async () => {
    state.stored = { ownSites: ["https://www.example.org"] };
    state.registered = [{ id: "dao-own-example.org" }];

    await syncOwnSites();

    expect(state.register).not.toHaveBeenCalled();
    expect(state.unregister).toHaveBeenCalledWith({ ids: ["dao-own-example.org"] });
  });

  it("runs overlapping calls one after another, so an id is registered once", async () => {
    state.stored = { ownSites: ["https://www.example.org"] };
    state.granted.add("https://*.example.org/*");
    state.register.mockImplementation(async (scripts: unknown[]) => {
      await new Promise((r) => setTimeout(r, 5));
      state.registered = (scripts as { id: string }[]).map(({ id }) => ({ id }));
    });

    await Promise.all([syncOwnSites(), syncOwnSites()]);

    expect(state.register).toHaveBeenCalledTimes(1);
    state.register.mockImplementation(async () => {});
  });

  it("leaves scripts of other features alone", async () => {
    state.registered = [{ id: "other-feature" }];

    await syncOwnSites();

    expect(state.unregister).not.toHaveBeenCalled();
    expect(state.register).not.toHaveBeenCalled();
  });

  it("swallows errors of the scripting API", async () => {
    state.stored = { ownSites: ["https://www.example.org"] };
    state.granted.add("https://*.example.org/*");
    state.register.mockRejectedValueOnce(new Error("no scripting"));
    const warn = vi.spyOn(console, "warn").mockImplementation(() => {});

    await expect(syncOwnSites()).resolves.toBeUndefined();
    expect(warn).toHaveBeenCalled();
    warn.mockRestore();
  });
});

describe("watchOwnSites", () => {
  it("re-syncs on startup, list changes and permission changes, but not on other keys", async () => {
    watchOwnSites();
    expect(Object.keys(state.listeners).sort()).toEqual(["added", "removed", "startup", "storage"]);

    state.stored = { ownSites: ["https://www.example.org"] };
    state.granted.add("https://*.example.org/*");

    state.listeners["storage"]!({ token: {} }, "local");
    await new Promise((r) => setTimeout(r, 0));
    expect(state.register).not.toHaveBeenCalled();

    state.listeners["storage"]!({ ownSites: {} }, "local");
    await new Promise((r) => setTimeout(r, 0));
    expect(state.register).toHaveBeenCalledTimes(1);
  });
});
