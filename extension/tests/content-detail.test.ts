// @vitest-environment jsdom
/**
 * content-detail.test.ts — DOM tests for content-detail.ts (jsdom via vitest)
 *
 * Mock strategy: webextension-polyfill via vi.mock + vi.hoisted (mutable mock object).
 * TDD: tests first (red), then the implementation.
 */

import { describe, it, expect, vi, beforeEach, afterEach } from "vitest";

// ---------------------------------------------------------------------------
// vi.hoisted: mutable mock object that vi.mock can reference
// ---------------------------------------------------------------------------

const browserMockState = vi.hoisted(() => ({
  sendMessage: vi.fn(async (_msg: unknown): Promise<unknown> => ({
    ok: true,
    id: "chefkoch-123",
    verdict: "Green",
    known: true,
    imported: false,
    flagSummary: [],
  })),
}));

// ---------------------------------------------------------------------------
// Module mock (hoisted, runs before all imports)
// ---------------------------------------------------------------------------

vi.mock("webextension-polyfill", () => ({
  default: {
    runtime: {
      // eslint-disable-next-line @typescript-eslint/no-explicit-any
      sendMessage: (msg: unknown) => browserMockState.sendMessage(msg),
    },
  },
}));

// ---------------------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------------------

function setDocumentBodyHtml(html: string): void {
  document.body.innerHTML = html;
}

function makeVerdictOkResponse(overrides?: Record<string, unknown>) {
  return {
    ok: true,
    id: "chefkoch-123",
    verdict: "Green",
    known: true,
    imported: false,
    flagSummary: [],
    ...overrides,
  };
}

function makeErrorResponse(error = "backend_unreachable") {
  return { ok: false, error };
}

// ---------------------------------------------------------------------------
// Tests
// ---------------------------------------------------------------------------

// Every imported module instance watches the DOM; stop them all after each case, so no
// pending re-render fires after the jsdom environment is torn down (flaky CI, 2026-12-08).
const loaded: Array<{ stopDetailPage: () => void }> = [];

async function loadModule(): Promise<typeof import("../src/content-detail")> {
  const mod = await import("../src/content-detail");
  loaded.push(mod);
  return mod;
}

describe("content-detail", () => {
  beforeEach(() => {
    // Fresh DOM
    document.body.innerHTML = "";
    // Dummy location.href (jsdom default is "about:blank")
    vi.stubGlobal("location", {
      href: "https://www.chefkoch.de/rezepte/123456/Shakshuka.html",
    });
    // Reset call counters and restore the default implementation
    browserMockState.sendMessage.mockReset();
    browserMockState.sendMessage.mockImplementation(async () => makeVerdictOkResponse());
    vi.resetModules();
  });

  afterEach(() => {
    for (const mod of loaded.splice(0)) {
      mod.stopDetailPage();
    }
    vi.unstubAllGlobals();
    vi.resetModules();
  });

  it("injects a spinner during the backend request", async () => {
    setDocumentBodyHtml(`<h1 class="recipe-title">Shakshuka</h1>`);
    // Mock that never resolves — so the intermediate state (spinner) can be checked
    let resolveResponse!: (v: unknown) => void;
    const pendingPromise = new Promise<unknown>((res) => { resolveResponse = res; });
    browserMockState.sendMessage.mockImplementation(() => pendingPromise);
    const { initDetailPage } = await loadModule();

    // initDetailPage runs but waits at sendMessage
    const initPromise = initDetailPage();
    // Wait for the next microtask so the code gets to sendMessage
    await Promise.resolve();

    // The spinner should be visible during the request
    expect(document.querySelector(".dao-spinner")).toBeTruthy();
    expect(document.querySelector(".dao-badge")).toBeNull();

    // Resolve and clean up
    resolveResponse(makeVerdictOkResponse());
    await initPromise;
  });

  it("replaces the spinner with the traffic light badge on an ok answer", async () => {
    setDocumentBodyHtml(`<h1 class="recipe-title">Shakshuka</h1>`);
    browserMockState.sendMessage.mockImplementation(async () =>
      makeVerdictOkResponse({ verdict: "Yellow", flagSummary: ["Tomate (Histamin)"] })
    );
    const { initDetailPage } = await loadModule();
    await initDetailPage();
    expect(document.querySelector(".dao-spinner")).toBeNull();
    expect(document.querySelector(".dao-badge")).toBeTruthy();
    expect(document.querySelector(".dao-badge--yellow")).toBeTruthy();
  });

  it("tooltip shows flagSummary from the answer", async () => {
    setDocumentBodyHtml(`<h1 class="recipe-title">Shakshuka</h1>`);
    browserMockState.sendMessage.mockImplementation(async () =>
      makeVerdictOkResponse({ verdict: "Yellow", flagSummary: ["Tomate (Histamin)", "Sahne (Laktose)"] })
    );
    const { initDetailPage } = await loadModule();
    await initDetailPage();
    const badge = document.querySelector(".dao-badge") as HTMLElement | null;
    expect(badge?.title).toBe("Gelb – Tomate (Histamin), Sahne (Laktose)");
  });

  it("shows the error badge on an error answer", async () => {
    setDocumentBodyHtml(`<h1 class="recipe-title">Shakshuka</h1>`);
    browserMockState.sendMessage.mockImplementation(async () => makeErrorResponse("backend_unreachable"));
    const { initDetailPage } = await loadModule();
    await initDetailPage();
    expect(document.querySelector(".dao-error-badge")).toBeTruthy();
    expect(document.querySelector(".dao-spinner")).toBeNull();
    expect(document.querySelector(".dao-badge")).toBeNull();
  });

  it("no title element → no-op (no spinner, no sendMessage)", async () => {
    setDocumentBodyHtml(`<div>No title here</div>`);
    const { initDetailPage } = await loadModule();
    await initDetailPage();
    expect(document.querySelector(".dao-spinner")).toBeNull();
    expect(browserMockState.sendMessage).not.toHaveBeenCalled();
  });

  it("idempotency: a second run creates no duplicate (data-dao-injected marker)", async () => {
    setDocumentBodyHtml(`<h1 class="recipe-title">Shakshuka</h1>`);
    const { initDetailPage } = await loadModule();
    await initDetailPage();
    await initDetailPage();
    const badges = document.querySelectorAll(".dao-badge");
    expect(badges.length).toBeLessThanOrEqual(1);
    // sendMessage must have been called only once
    expect(browserMockState.sendMessage).toHaveBeenCalledTimes(1);
  });

  it("no-op when location.href contains no Chefkoch recipe ID", async () => {
    vi.stubGlobal("location", {
      href: "https://www.chefkoch.de/rezepte/kategorien/",
    });
    setDocumentBodyHtml(`<h1 class="recipe-title">Kategorien</h1>`);
    const { initDetailPage } = await loadModule();
    await initDetailPage();
    expect(document.querySelector(".dao-spinner")).toBeNull();
    expect(browserMockState.sendMessage).not.toHaveBeenCalled();
  });

  it("sends a VerdictRequest with the correct URL", async () => {
    const url = "https://www.chefkoch.de/rezepte/123456/Shakshuka.html";
    vi.stubGlobal("location", { href: url });
    setDocumentBodyHtml(`<h1 class="recipe-title">Shakshuka</h1>`);
    const { initDetailPage } = await loadModule();
    await initDetailPage();
    expect(browserMockState.sendMessage).toHaveBeenCalledWith({
      type: "verdict",
      url,
    });
  });

  it("portal recipe page with a schema.org Recipe gets the traffic light", async () => {
    const url = "https://fooby.ch/de/rezepte/21359/risotto";
    vi.stubGlobal("location", { href: url });
    setDocumentBodyHtml(
      `<script type="application/ld+json">{"@context":"https://schema.org","@type":"Recipe","name":"Risotto"}</script>` +
        `<main><h1>Risotto</h1></main>`
    );
    browserMockState.sendMessage.mockImplementation(async () =>
      makeVerdictOkResponse({ id: "web-8e68742b8d816e1c", verdict: "Yellow" })
    );
    const { initDetailPage } = await loadModule();
    await initDetailPage();
    expect(browserMockState.sendMessage).toHaveBeenCalledWith({ type: "verdict", url });
    expect(document.querySelector("h1 .dao-badge")).toBeTruthy();
  });

  it("client-side navigation drops the old verdict and asks again for the new page", async () => {
    const location = { href: "https://fooby.ch/de/rezepte/21359/risotto" };
    vi.stubGlobal("location", location);
    const recipe = (name: string) =>
      `<script type="application/ld+json">{"@type":"Recipe","name":"${name}"}</script><main><h1>${name}</h1></main>`;
    setDocumentBodyHtml(recipe("Risotto"));
    browserMockState.sendMessage.mockImplementation(async () =>
      makeVerdictOkResponse({ id: "web-8e68742b8d816e1c", verdict: "Green" })
    );
    const { initDetailPage } = await loadModule();
    await initDetailPage();
    expect(document.querySelector('h1 [data-dao-phase="ok"]')).toBeTruthy();

    // The portal swaps the page via history.pushState and renders the next recipe.
    browserMockState.sendMessage.mockImplementation(() => new Promise<unknown>(() => {}));
    location.href = "https://fooby.ch/de/rezepte/30000/gratin";
    setDocumentBodyHtml(recipe("Gratin"));
    await new Promise((resolve) => setTimeout(resolve, 120));

    expect(document.querySelector('[data-dao-phase="ok"]')).toBeNull();
    expect(document.querySelector("h1 .dao-spinner")).toBeTruthy();
    expect(browserMockState.sendMessage).toHaveBeenLastCalledWith({
      type: "verdict",
      url: "https://fooby.ch/de/rezepte/30000/gratin",
    });
  });

  it("navigating to a page without a recipe leaves no badge behind", async () => {
    const location = { href: "https://fooby.ch/de/rezepte/21359/risotto" };
    vi.stubGlobal("location", location);
    setDocumentBodyHtml(
      `<script type="application/ld+json">{"@type":"Recipe"}</script><main><h1>Risotto</h1></main>`
    );
    const { initDetailPage } = await loadModule();
    await initDetailPage();
    expect(document.querySelector("h1 .dao-badge")).toBeTruthy();
    const calls = browserMockState.sendMessage.mock.calls.length;

    location.href = "https://fooby.ch/de/rezepte/vegetarisch.html";
    // The portal renders the list page (no schema.org Recipe any more).
    setDocumentBodyHtml(`<main><h1>Vegetarisch</h1></main>`);
    await new Promise((resolve) => setTimeout(resolve, 120));

    expect(document.querySelector("[data-dao-badge]")).toBeNull();
    expect(browserMockState.sendMessage.mock.calls.length).toBe(calls);
  });

  it("a verdict arriving after navigation is not shown on the new page", async () => {
    const location = { href: "https://fooby.ch/de/rezepte/21359/risotto" };
    vi.stubGlobal("location", location);
    setDocumentBodyHtml(
      `<script type="application/ld+json">{"@type":"Recipe"}</script><main><h1>Risotto</h1></main>`
    );
    let resolveFirst!: (v: unknown) => void;
    browserMockState.sendMessage.mockImplementation(
      () => new Promise<unknown>((res) => { resolveFirst = res; })
    );
    const { initDetailPage } = await loadModule();
    const first = initDetailPage();
    await Promise.resolve();

    location.href = "https://fooby.ch/de/rezepte/vegetarisch.html";
    resolveFirst(makeVerdictOkResponse({ verdict: "Green" }));
    await first;

    expect(document.querySelector('[data-dao-phase="ok"]')).toBeNull();
  });

  it("a schema.org Recipe added after hydration still gets the traffic light", async () => {
    const url = "https://www.example-spa.ch/rezept/risotto";
    vi.stubGlobal("location", { href: url });
    setDocumentBodyHtml(`<main><p>Loading…</p></main>`);
    const { initDetailPage } = await loadModule();
    await initDetailPage();
    expect(browserMockState.sendMessage).not.toHaveBeenCalled();

    // The single-page portal renders the recipe and its JSON-LD a moment later.
    setDocumentBodyHtml(
      `<script type="application/ld+json">{"@type":"Recipe","name":"Risotto"}</script><main><h1>Risotto</h1></main>`
    );
    await new Promise((resolve) => setTimeout(resolve, 120));

    expect(browserMockState.sendMessage).toHaveBeenCalledTimes(1);
    expect(browserMockState.sendMessage).toHaveBeenCalledWith({ type: "verdict", url });
    expect(document.querySelector("h1 .dao-badge")).toBeTruthy();
  });

  it("a recipe appearing only after the late window is ignored", async () => {
    vi.stubGlobal("location", { href: "https://www.example-spa.ch/rezepte" });
    setDocumentBodyHtml(`<main><h1>Alle Rezepte</h1></main>`);
    const { initDetailPage, LATE_RECIPE_WINDOW_MS } = await loadModule();
    await initDetailPage();

    const later = Date.now() + LATE_RECIPE_WINDOW_MS + 1;
    vi.spyOn(Date, "now").mockReturnValue(later);
    try {
      setDocumentBodyHtml(
        `<script type="application/ld+json">{"@type":"Recipe"}</script><main><h1>Alle Rezepte</h1></main>`
      );
      await new Promise((resolve) => setTimeout(resolve, 120));
    } finally {
      vi.restoreAllMocks();
    }

    expect(browserMockState.sendMessage).not.toHaveBeenCalled();
    expect(document.querySelector("[data-dao-badge]")).toBeNull();
  });

  it("portal page without a schema.org Recipe (category, search) stays untouched", async () => {
    vi.stubGlobal("location", { href: "https://fooby.ch/de/rezepte/vegetarisch.html" });
    setDocumentBodyHtml(`<main><h1>Vegetarisch</h1></main>`);
    const { initDetailPage } = await loadModule();
    await initDetailPage();
    expect(document.querySelector(".dao-spinner")).toBeNull();
    expect(browserMockState.sendMessage).not.toHaveBeenCalled();
  });
});
