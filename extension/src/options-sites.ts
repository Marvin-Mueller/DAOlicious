/**
 * options-sites.ts — "Eigene Rezeptseiten" section of the options page.
 *
 * A person adds a recipe site; the browser asks once for access to exactly that site
 * (optional_host_permissions), and the background worker then registers the traffic
 * light there (lib/own-sites-sync.ts). Removing a site drops it from the list and gives
 * the access back, unless the backend itself runs on that site.
 *
 * The permission request must start SYNCHRONOUSLY in the click handler (browsers need a
 * user gesture), so the input is normalised without any await before it.
 * Status texts are German UI strings, like the rest of the options page.
 */

import browser from "webextension-polyfill";

import { resolveConfig } from "./lib/config";
import {
  MAX_OWN_SITES,
  OWN_SITES_KEY,
  coversHost,
  isBuiltInSite,
  isListFull,
  normalizeSite,
  readOwnSites,
  sitePattern,
  withSite,
  withoutSite,
} from "./lib/own-sites";

interface SiteElements {
  input: HTMLInputElement;
  addButton: HTMLButtonElement;
  list: HTMLUListElement;
  empty: HTMLElement;
  status: HTMLElement;
}

/** The list as last shown; lets the click handler check the bound without an await. */
let shown: string[] = [];

/**
 * Adds and removes run one after another: each reads, changes and writes the stored list,
 * so two quick actions (remove while an access dialog is open) must not overwrite each other.
 */
let pending: Promise<void> = Promise.resolve();

function enqueue(step: () => Promise<void>): void {
  pending = pending.then(step).catch((err) => console.warn("DAOlicious: own sites", err));
}

async function loadSites(): Promise<string[]> {
  return readOwnSites(await browser.storage.local.get(OWN_SITES_KEY));
}

function showStatus(el: HTMLElement, message: string, kind: "success" | "error" | "info"): void {
  el.textContent = message;
  el.className = `status status--${kind}`;
}

function render(els: SiteElements, sites: readonly string[]): void {
  shown = [...sites];
  els.list.replaceChildren(
    ...sites.map((origin) => {
      const host = new URL(origin).host;
      const item = els.list.ownerDocument.createElement("li");
      const name = els.list.ownerDocument.createElement("span");
      name.textContent = host;
      const remove = els.list.ownerDocument.createElement("button");
      remove.type = "button";
      remove.className = "link";
      remove.textContent = "Entfernen";
      remove.dataset["site"] = origin;
      remove.setAttribute("aria-label", `Entfernen: ${host}`);
      item.append(name, remove);
      return item;
    })
  );
  els.empty.hidden = sites.length > 0;
}

/** Asks for access synchronously; a browser without the API answers "no". */
function requestAccess(origin: string): Promise<boolean> {
  try {
    return browser.permissions.request({ origins: [sitePattern(origin)] }).catch(() => false);
  } catch {
    return Promise.resolve(false);
  }
}

async function addSite(
  els: SiteElements,
  origin: string,
  typed: string,
  access: Promise<boolean>
): Promise<void> {
  const host = new URL(origin).host;
  if (!(await access)) {
    showStatus(els.status, `Der Zugriff auf ${host} wurde nicht erlaubt, die Seite ist nicht dazugekommen.`, "error");
    return;
  }
  const sites = withSite(await loadSites(), origin);
  await browser.storage.local.set({ [OWN_SITES_KEY]: sites });
  render(els, sites);
  if (els.input.value === typed) els.input.value = "";
  showStatus(els.status, `${host} ist dazugekommen. Lade eine Rezeptseite dort neu, um die Ampel zu sehen.`, "success");
}

async function removeSite(els: SiteElements, origin: string): Promise<void> {
  const sites = withoutSite(await loadSites(), origin);
  await browser.storage.local.set({ [OWN_SITES_KEY]: sites });
  render(els, sites);
  const backend = resolveConfig(await browser.storage.local.get(["backendUrl", "token"]));
  if (!coversHost(origin, new URL(backend.backendUrl).hostname)) {
    await browser.permissions.remove({ origins: [sitePattern(origin)] }).catch(() => false);
  }
  showStatus(els.status, `${new URL(origin).host} ist entfernt.`, "info");
}

function onAdd(els: SiteElements): void {
  const origin = normalizeSite(els.input.value);
  if (!origin) {
    showStatus(els.status, "Bitte eine Seite eingeben, z. B. www.beispiel.ch.", "error");
    return;
  }
  if (isBuiltInSite(origin)) {
    showStatus(els.status, `${new URL(origin).host} ist schon dabei.`, "info");
    return;
  }
  if (isListFull(shown, origin)) {
    showStatus(els.status, `Mehr als ${MAX_OWN_SITES} eigene Seiten gehen nicht. Entferne zuerst eine.`, "error");
    return;
  }
  const typed = els.input.value;
  const access = requestAccess(origin);
  enqueue(() => addSite(els, origin, typed, access));
}

/** Fills the section and wires its controls. Returns when the list is shown. */
export async function initOwnSites(doc: Document = document): Promise<void> {
  const els: SiteElements = {
    input: doc.getElementById("siteInput") as HTMLInputElement,
    addButton: doc.getElementById("addSiteButton") as HTMLButtonElement,
    list: doc.getElementById("siteList") as HTMLUListElement,
    empty: doc.getElementById("sitesEmpty") as HTMLElement,
    status: doc.getElementById("sitesStatus") as HTMLElement,
  };
  if (!els.input || !els.addButton || !els.list || !els.empty || !els.status) return;

  els.addButton.addEventListener("click", () => onAdd(els));
  els.input.addEventListener("keydown", (event) => {
    if (event.key === "Enter") {
      event.preventDefault();
      onAdd(els);
    }
  });
  els.list.addEventListener("click", (event) => {
    const button = (event.target as HTMLElement).closest<HTMLButtonElement>("button[data-site]");
    const origin = button?.dataset["site"];
    if (origin) enqueue(() => removeSite(els, origin));
  });

  render(els, await loadSites());
}
