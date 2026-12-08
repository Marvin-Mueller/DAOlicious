// @vitest-environment jsdom
/**
 * content-portal-list.test.ts — badges on the Swiss portals' recipe cards.
 */

import { describe, it, expect, vi, beforeEach } from "vitest";

const browserMockState = vi.hoisted(() => ({
  sendMessage: vi.fn(async (_msg: unknown): Promise<unknown> => ({ ok: true, verdicts: {} })),
  storageGet: vi.fn(async (_key: unknown): Promise<Record<string, unknown>> => ({})),
}));

vi.mock("webextension-polyfill", () => ({
  default: {
    runtime: {
      sendMessage: (msg: unknown) => browserMockState.sendMessage(msg),
    },
    storage: {
      local: { get: (key: unknown) => browserMockState.storageGet(key) },
    },
  },
}));

function cards(urls: string[]): string {
  return urls
    .map((u, i) => `<article id="card-${i}"><a href="${u}"><img alt=""></a><a href="${u}">Rezept</a></article>`)
    .join("");
}

async function run(): Promise<void> {
  const mod = await import("../src/content-portal-list");
  await mod.initPortalListPage();
}

describe("content-portal-list", () => {
  beforeEach(() => {
    document.body.innerHTML = "";
    window.history.replaceState({}, "", "/");
    vi.resetModules();
    browserMockState.sendMessage.mockReset();
    browserMockState.sendMessage.mockImplementation(async () => ({ ok: true, verdicts: {} }));
    browserMockState.storageGet.mockReset();
    browserMockState.storageGet.mockImplementation(async () => ({}));
  });

  it("sends no request when the page has no same-site links", async () => {
    await run();

    expect(browserMockState.sendMessage).not.toHaveBeenCalled();
  });

  it("asks by address and puts one clickable badge on each known card", async () => {
    document.body.innerHTML = cards([
      `${window.location.origin}/de/rezepte/1/risotto`,
      `${window.location.origin}/de/rezepte/2/gratin`,
    ]);
    const known = `${window.location.origin}/de/rezepte/1/risotto`;
    browserMockState.sendMessage.mockImplementation(async () => ({
      ok: true,
      verdicts: { [known]: "Yellow" },
      urlIds: { [known]: "web-8e68742b8d816e1c" },
    }));

    await run();
    // The auto-init on import and the explicit call must not add a second badge.
    await run();

    const request = browserMockState.sendMessage.mock.calls[0]?.[0] as { urls: string[]; ids: string[] };
    expect(request.ids).toEqual([]);
    expect(request.urls).toEqual([known, `${window.location.origin}/de/rezepte/2/gratin`]);
    const badges = document.querySelectorAll("#card-0 .dao-badge");
    expect(badges).toHaveLength(1);
    expect((badges[0] as HTMLAnchorElement).href).toBe(
      "https://daolicious.fly.dev/recipe/web-8e68742b8d816e1c"
    );
    expect(document.querySelector("#card-1 .dao-badge")).toBeNull();
  });

  it("keeps the badge non-clickable when the backend names no recipe ID", async () => {
    const known = `${window.location.origin}/de/rezepte/2/gratin`;
    document.body.innerHTML = cards([known]);
    browserMockState.sendMessage.mockImplementation(async () => ({
      ok: true,
      verdicts: { [known]: "Green" },
    }));

    await run();

    const badge = document.querySelector("#card-0 .dao-badge");
    expect(badge).not.toBeNull();
    expect(badge?.tagName).toBe("SPAN");
  });

  it("splits long pages into batches of 100", async () => {
    document.body.innerHTML = cards(
      Array.from({ length: 150 }, (_, i) => `${window.location.origin}/de/rezepte/${i}/x`)
    );

    await run();

    const sizes = browserMockState.sendMessage.mock.calls
      .map((c) => (c[0] as { urls: string[] }).urls.length);
    // Two calls from the auto-init on import, two from the explicit call.
    expect(sizes).toEqual([100, 50, 100, 50]);
  });

  it("shows nothing and does not throw on errors", async () => {
    document.body.innerHTML = cards([`${window.location.origin}/de/rezepte/1/x`]);
    browserMockState.sendMessage.mockImplementation(async () => {
      throw new Error("no backend");
    });

    await expect(run()).resolves.toBeUndefined();

    expect(document.querySelector(".dao-badge")).toBeNull();
  });
});
