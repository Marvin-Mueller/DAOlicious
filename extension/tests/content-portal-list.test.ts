// @vitest-environment jsdom
/**
 * content-portal-list.test.ts — badges on the Swiss portals' recipe cards.
 */

import { describe, it, expect, vi, beforeEach, afterEach } from "vitest";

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

let stop: (() => void) | null = null;

async function run(): Promise<void> {
  const mod = await import("../src/content-portal-list");
  stop = mod.stopPortalListPage;
  await mod.initPortalListPage();
}

/** Answers every batch with the given verdicts and IDs (keyed by address). */
function answer(verdicts: Record<string, string>, urlIds: Record<string, string> = {}): void {
  browserMockState.sendMessage.mockImplementation(async (msg: unknown) => {
    const urls = (msg as { urls: string[] }).urls;
    return {
      ok: true,
      verdicts: Object.fromEntries(urls.filter((u) => u in verdicts).map((u) => [u, verdicts[u]])),
      urlIds: Object.fromEntries(urls.filter((u) => u in urlIds).map((u) => [u, urlIds[u]])),
    };
  });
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

  afterEach(() => {
    stop?.();
    stop = null;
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
    // The page's own address rides along last, to spot links back to the current recipe.
    expect(request.urls).toEqual([known, `${window.location.origin}/de/rezepte/2/gratin`, window.location.href]);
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
      .map((c) => (c[0] as { urls: string[] }).urls.length)
      .sort((a, b) => a - b);
    // Two calls from the auto-init on import, two from the explicit call (in any order);
    // the first batch carries 99 links and the page's own address.
    expect(sizes).toEqual([51, 51, 100, 100]);
  });

  it("shows nothing and does not throw on errors", async () => {
    document.body.innerHTML = cards([`${window.location.origin}/de/rezepte/1/x`]);
    browserMockState.sendMessage.mockImplementation(async () => {
      throw new Error("no backend");
    });

    await expect(run()).resolves.toBeUndefined();

    expect(document.querySelector(".dao-badge")).toBeNull();
  });

  it("puts each badge next to its own link when one article holds several recipes", async () => {
    const a = `${window.location.origin}/de/rezepte/1/risotto`;
    const b = `${window.location.origin}/de/rezepte/2/gratin`;
    document.body.innerHTML = `<article id="page"><h1>Suppe</h1><p>Passt dazu:
      <a id="a" href="${a}">Risotto</a> <a id="b" href="${b}">Gratin</a></p></article>`;
    answer({ [a]: "Red", [b]: "Green" });

    await run();

    expect(document.getElementById("a")?.nextElementSibling?.className).toContain("dao-badge--red");
    expect(document.getElementById("b")?.nextElementSibling?.className).toContain("dao-badge--green");
    expect(document.querySelectorAll("#page > .dao-badge")).toHaveLength(0);
  });

  it("puts one badge after each bare link of a grid", async () => {
    const urls = [1, 2, 3].map((i) => `${window.location.origin}/de/rezepte/${i}/x`);
    document.body.innerHTML = `<div id="grid">${urls.map((u, i) => `<a id="l${i}" href="${u}">R${i}</a>`).join("")}</div>`;
    answer({ [urls[0]!]: "Green", [urls[2]!]: "Yellow" });

    await run();

    expect(document.querySelectorAll("#grid .dao-badge")).toHaveLength(2);
    expect(document.getElementById("l0")?.nextElementSibling?.className).toContain("dao-badge--green");
    expect(document.getElementById("l2")?.nextElementSibling?.className).toContain("dao-badge--yellow");
    expect(document.getElementById("l1")?.nextElementSibling?.id).toBe("l2");
  });

  it("drops a link back to the recipe the page shows", async () => {
    window.history.replaceState({}, "", "/de/rezepte/1/risotto");
    const back = `${window.location.origin}/de/rezepte/1/risotto/?utm_source=x`;
    const other = `${window.location.origin}/de/rezepte/2/gratin`;
    document.body.innerHTML = cards([back, other]);
    answer({ [back]: "Red", [other]: "Green", [window.location.href]: "Red" },
      { [back]: "web-1", [other]: "web-2", [window.location.href]: "web-1" });

    await run();

    expect(document.querySelector("#card-0 .dao-badge")).toBeNull();
    expect(document.querySelector("#card-1 .dao-badge")).not.toBeNull();
  });

  it("removes old badges and starts over after client-side navigation", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      const first = `${window.location.origin}/de/rezepte/1/risotto`;
      const second = `${window.location.origin}/de/rezepte/2/gratin`;
      document.body.innerHTML = cards([first]);
      answer({ [first]: "Red", [second]: "Green" });
      await run();
      expect(document.querySelector("#card-0 .dao-badge--red")).not.toBeNull();

      // The portal reuses the card for another recipe on a new URL.
      window.history.pushState({}, "", "/de/suche?q=gratin");
      const card = document.getElementById("card-0")!;
      card.querySelectorAll("a").forEach((a) => a.setAttribute("href", second));
      await vi.advanceTimersByTimeAsync(100);
      await vi.waitFor(() => expect(card.querySelector(".dao-badge--green")).not.toBeNull());

      expect(card.querySelectorAll(".dao-badge")).toHaveLength(1);
    } finally {
      vi.useRealTimers();
    }
  });
});
