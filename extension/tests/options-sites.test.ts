// @vitest-environment jsdom
/**
 * options-sites.test.ts — the "Eigene Rezeptseiten" section of the options page:
 * tap the controls like a person and check what the page shows afterwards.
 */

import { describe, it, expect, vi, beforeEach } from "vitest";

const state = vi.hoisted(() => ({
  stored: {} as Record<string, unknown>,
  grant: true,
  request: vi.fn(),
  remove: vi.fn(async (_p: unknown) => true),
}));

vi.mock("webextension-polyfill", () => ({
  default: {
    storage: {
      local: {
        get: async () => ({ ...state.stored }),
        set: async (values: Record<string, unknown>) => {
          Object.assign(state.stored, values);
        },
      },
    },
    permissions: {
      request: (p: unknown) => state.request(p),
      remove: (p: unknown) => state.remove(p),
    },
  },
}));

import { initOwnSites } from "../src/options-sites";

const flush = () => new Promise((r) => setTimeout(r, 0));

function mountPage(): void {
  document.body.innerHTML = `
    <input id="siteInput" />
    <button id="addSiteButton" type="button">Hinzufügen</button>
    <ul id="siteList"></ul>
    <p id="sitesEmpty">Noch keine eigenen Seiten.</p>
    <div id="sitesStatus" class="status"></div>`;
}

function shownSites(): string[] {
  return Array.from(document.querySelectorAll("#siteList li span")).map((s) => s.textContent ?? "");
}

function add(value: string): void {
  (document.getElementById("siteInput") as HTMLInputElement).value = value;
  (document.getElementById("addSiteButton") as HTMLButtonElement).click();
}

beforeEach(() => {
  state.stored = {};
  state.grant = true;
  state.request.mockReset();
  state.request.mockImplementation(async () => state.grant);
  state.remove.mockClear();
  mountPage();
});

describe("own sites on the options page", () => {
  it("shows the empty hint when there are no own sites", async () => {
    await initOwnSites(document);
    expect(shownSites()).toEqual([]);
    expect(document.getElementById("sitesEmpty")!.hidden).toBe(false);
  });

  it("adds a site after the browser grants access", async () => {
    await initOwnSites(document);
    add("www.example.org/rezepte/42");
    await flush();

    expect(state.request).toHaveBeenCalledWith({ origins: ["https://*.example.org/*"] });
    expect(shownSites()).toEqual(["www.example.org"]);
    expect(state.stored["ownSites"]).toEqual(["https://www.example.org"]);
    expect(document.getElementById("sitesEmpty")!.hidden).toBe(true);
    expect((document.getElementById("siteInput") as HTMLInputElement).value).toBe("");
    expect(document.getElementById("sitesStatus")!.className).toContain("status--success");
  });

  it("asks for access synchronously within the click", async () => {
    await initOwnSites(document);
    add("www.example.org");
    // No await yet: the request must already have started inside the click handler.
    expect(state.request).toHaveBeenCalledTimes(1);
    await flush();
  });

  it("adds on Enter too", async () => {
    await initOwnSites(document);
    const input = document.getElementById("siteInput") as HTMLInputElement;
    input.value = "kochen.example.ch";
    input.dispatchEvent(new KeyboardEvent("keydown", { key: "Enter" }));
    await flush();
    expect(shownSites()).toEqual(["kochen.example.ch"]);
  });

  it("keeps the list unchanged when access is refused", async () => {
    state.grant = false;
    await initOwnSites(document);
    add("www.example.org");
    await flush();

    expect(shownSites()).toEqual([]);
    expect(state.stored["ownSites"]).toBeUndefined();
    expect(document.getElementById("sitesStatus")!.className).toContain("status--error");
  });

  it("rejects invalid input without asking the browser", async () => {
    await initOwnSites(document);
    add("not a site");
    await flush();
    expect(state.request).not.toHaveBeenCalled();
    expect(document.getElementById("sitesStatus")!.className).toContain("status--error");
  });

  it("says a built-in portal is already there", async () => {
    await initOwnSites(document);
    add("https://www.chefkoch.de/rezepte/1");
    await flush();
    expect(state.request).not.toHaveBeenCalled();
    expect(document.getElementById("sitesStatus")!.textContent).toContain("schon dabei");
  });

  it("removes a site and gives the access back", async () => {
    state.stored = { ownSites: ["https://a.example.org", "https://b.example.org"] };
    await initOwnSites(document);
    expect(shownSites()).toEqual(["a.example.org", "b.example.org"]);

    (document.querySelector('button[data-site="https://a.example.org"]') as HTMLButtonElement).click();
    await flush();
    await flush();

    expect(shownSites()).toEqual(["b.example.org"]);
    expect(state.stored["ownSites"]).toEqual(["https://b.example.org"]);
    expect(state.remove).toHaveBeenCalledWith({ origins: ["https://*.a.example.org/*"] });
  });

  it("keeps the access when the backend runs on that site", async () => {
    state.stored = { ownSites: ["https://example.org"], backendUrl: "https://dao.example.org" };
    await initOwnSites(document);
    (document.querySelector("button[data-site]") as HTMLButtonElement).click();
    await flush();
    await flush();

    expect(shownSites()).toEqual([]);
    expect(state.remove).not.toHaveBeenCalled();
  });

  it("refuses a site beyond the bound before asking the browser", async () => {
    state.stored = { ownSites: Array.from({ length: 50 }, (_, i) => `https://site${i}.example.org`) };
    await initOwnSites(document);
    add("new.example.ch");
    await flush();

    expect(state.request).not.toHaveBeenCalled();
    expect((state.stored["ownSites"] as string[]).length).toBe(50);
    expect(document.getElementById("sitesStatus")!.className).toContain("status--error");
  });

  it("keeps text typed while the access dialog was open", async () => {
    let grant!: (v: boolean) => void;
    state.request.mockImplementation(() => new Promise<boolean>((r) => (grant = r)));
    await initOwnSites(document);
    add("www.example.org");
    const input = document.getElementById("siteInput") as HTMLInputElement;
    input.value = "next.example.ch";
    grant(true);
    await flush();
    await flush();

    expect(shownSites()).toEqual(["www.example.org"]);
    expect(input.value).toBe("next.example.ch");
  });

  it("labels each remove button with its site", async () => {
    state.stored = { ownSites: ["https://a.example.org"] };
    await initOwnSites(document);
    const button = document.querySelector("button[data-site]") as HTMLButtonElement;
    expect(button.getAttribute("aria-label")).toBe("Entfernen: a.example.org");
  });
});
