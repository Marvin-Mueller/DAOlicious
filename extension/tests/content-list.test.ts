// @vitest-environment jsdom
/**
 * content-list.test.ts — DOM tests for content-list.ts (jsdom via vitest)
 *
 * Mock strategy: webextension-polyfill via vi.mock + vi.hoisted (mutable mock object).
 * TDD: tests first (red), then the implementation.
 */

import { describe, it, expect, vi, beforeEach, afterEach } from "vitest";

// ---------------------------------------------------------------------------
// vi.hoisted: mutable mock object that vi.mock can reference
// ---------------------------------------------------------------------------

const browserMockState = vi.hoisted(() => ({
  sendMessage: vi.fn(async (_msg: unknown): Promise<unknown> => ({ ok: true, verdicts: {} })),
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

function makeBatchOkResponse(verdicts: Record<string, string>) {
  return { ok: true, verdicts };
}

function makeErrorResponse(error = "backend_unreachable") {
  return { ok: false, error };
}

/**
 * Creates a simple card HTML structure.
 * data-recipe-id is not a real Chefkoch attribute; we use the href to
 * extract the ID (as extractRecipeId does).
 */
function buildCardsHtml(
  cards: Array<{ id: string; href?: string }>
): string {
  return `<div class="recipe-list">
    ${cards
      .map(
        (c) =>
          `<article class="recipe-card">
            <a class="recipe-card__link" href="${c.href ?? `https://www.chefkoch.de/rezepte/${c.id}/Title.html`}">
              ${c.id}
            </a>
          </article>`
      )
      .join("\n")}
  </div>`;
}

// ---------------------------------------------------------------------------
// Tests
// ---------------------------------------------------------------------------

describe("content-list", () => {
  beforeEach(() => {
    document.body.innerHTML = "";
    vi.resetModules();
    // Reset call counters and restore the default implementation
    browserMockState.sendMessage.mockReset();
    browserMockState.sendMessage.mockImplementation(async () =>
      makeBatchOkResponse({})
    );
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    vi.resetModules();
  });

  it("no cards → no-op, no sendMessage", async () => {
    document.body.innerHTML = "<div>No cards</div>";
    const { initListPage } = await import("../src/content-list");
    await initListPage();
    expect(browserMockState.sendMessage).not.toHaveBeenCalled();
  });

  it("cards without valid recipe links → no-op, no sendMessage", async () => {
    document.body.innerHTML = `<article class="recipe-card"><a href="/foo/bar">text</a></article>`;
    const { initListPage } = await import("../src/content-list");
    await initListPage();
    expect(browserMockState.sendMessage).not.toHaveBeenCalled();
  });

  it("sends a BatchRequest with all unique IDs", async () => {
    document.body.innerHTML = buildCardsHtml([
      { id: "111" },
      { id: "222" },
    ]);
    const { initListPage } = await import("../src/content-list");
    await initListPage();
    expect(browserMockState.sendMessage).toHaveBeenCalledWith({
      type: "batch",
      ids: expect.arrayContaining(["chefkoch-111", "chefkoch-222"]),
    });
  });

  it("injects the traffic light only on cards whose ID is in the verdicts map", async () => {
    document.body.innerHTML = buildCardsHtml([
      { id: "111" },
      { id: "222" },
      { id: "333" },
    ]);
    browserMockState.sendMessage.mockImplementation(async () =>
      makeBatchOkResponse({
        "chefkoch-111": "Green",
        "chefkoch-333": "Red",
      })
    );
    const { initListPage } = await import("../src/content-list");
    await initListPage();

    const cards = document.querySelectorAll(".recipe-card");
    // Card 111 (Green)
    expect(cards[0]!.querySelector(".dao-badge--green")).toBeTruthy();
    // Card 222 (unknown) → no badge
    expect(cards[1]!.querySelector(".dao-badge")).toBeNull();
    // Card 333 (Red)
    expect(cards[2]!.querySelector(".dao-badge--red")).toBeTruthy();
  });

  it("error answer → no badge on any card, no crash", async () => {
    document.body.innerHTML = buildCardsHtml([{ id: "111" }]);
    browserMockState.sendMessage.mockImplementation(async () =>
      makeErrorResponse("backend_unreachable")
    );
    const { initListPage } = await import("../src/content-list");
    await initListPage();
    expect(document.querySelector(".dao-badge")).toBeNull();
  });

  it("idempotency: a second run → no duplicate badges (data-dao-injected)", async () => {
    document.body.innerHTML = buildCardsHtml([{ id: "111" }]);
    browserMockState.sendMessage.mockImplementation(async () =>
      makeBatchOkResponse({ "chefkoch-111": "Green" })
    );
    const { initListPage } = await import("../src/content-list");
    await initListPage();
    await initListPage();
    const badges = document.querySelectorAll(".dao-badge");
    expect(badges.length).toBe(1);
  });

  it("duplicate IDs in the cards are deduplicated", async () => {
    document.body.innerHTML = buildCardsHtml([
      { id: "111" },
      { id: "111" }, // duplicate
    ]);
    const { initListPage } = await import("../src/content-list");
    await initListPage();
    const msg = (browserMockState.sendMessage as ReturnType<typeof vi.fn>).mock.calls[0]?.[0] as
      | { ids: string[] }
      | undefined;
    const ids = msg?.ids ?? [];
    const unique = new Set(ids);
    expect(unique.size).toBe(ids.length);
  });

  it("triggers no import (no VerdictRequest, only BatchRequest)", async () => {
    document.body.innerHTML = buildCardsHtml([{ id: "111" }]);
    const { initListPage } = await import("../src/content-list");
    await initListPage();
    const call = (browserMockState.sendMessage as ReturnType<typeof vi.fn>).mock.calls[0]?.[0] as
      | { type: string }
      | undefined;
    expect(call?.type).toBe("batch");
  });
});
