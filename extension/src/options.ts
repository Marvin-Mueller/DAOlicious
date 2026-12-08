/**
 * options.ts — DAOlicious extension options page.
 *
 * Responsibilities:
 *  - Loads backend URL and token from browser.storage.local.
 *  - Saves new values to browser.storage.local via the save button.
 *  - For a custom backend URL (neither the online app nor localhost) requests
 *    the host permission (optional_host_permissions in the manifest).
 *  - Quick choice "online app" / "local" for the backend URL.
 *  - "Eigene Rezeptseiten": sites the person adds themselves (options-sites.ts).
 *  - "Test connection" button: sends {type:"batch", ids:[]} to the worker
 *    and shows the result (ok / error).
 *
 * Storage keys (contract from lib/config.ts):
 *   "backendUrl" — e.g. "https://daolicious.fly.dev"
 *   "token"      — password of the online app or local API token
 *
 * No UI framework, plain DOM manipulation. Status texts are German UI strings.
 */

import browser from "webextension-polyfill";
import type { ExtensionResponse } from "./lib/messages";
import {
  DEFAULT_BACKEND_URL,
  LOCAL_BACKEND_URL,
  normalizeBackendUrl,
  originPattern,
  resolveConfig,
} from "./lib/config";
import { initOwnSites } from "./options-sites";

// ---------------------------------------------------------------------------
// DOM references (set after DOMContentLoaded)
// ---------------------------------------------------------------------------

let urlInput: HTMLInputElement;
let tokenInput: HTMLInputElement;
let saveButton: HTMLButtonElement;
let testButton: HTMLButtonElement;
let statusEl: HTMLElement;

// ---------------------------------------------------------------------------
// Storage access
// ---------------------------------------------------------------------------

/** Loads the stored configuration and fills the form. */
async function loadSettings(): Promise<void> {
  const config = resolveConfig(
    await browser.storage.local.get(["backendUrl", "token"])
  );
  urlInput.value = config.backendUrl;
  tokenInput.value = config.token;
}

/**
 * Requests the host permission for a custom backend URL. Must start
 * SYNCHRONOUSLY in the click handler (browsers require a user gesture), so no
 * await before it. For the online app and localhost the permission is already
 * in the manifest (host_permissions) and the browser answers without asking.
 */
function requestHostPermission(backendUrl: string | undefined): Promise<boolean> {
  if (!backendUrl) return Promise.resolve(true);
  try {
    return browser.permissions
      .request({ origins: [originPattern(backendUrl)] })
      .catch(() => false);
  } catch {
    return Promise.resolve(false);
  }
}

/**
 * Saves the current form values to browser.storage.local.
 * Returns false when the URL is invalid (nothing is saved then).
 */
async function saveSettings(permission: Promise<boolean>): Promise<boolean> {
  const backendUrl = normalizeBackendUrl(urlInput.value);
  if (!backendUrl) {
    showStatus("Bitte eine gültige Backend-URL eingeben (http:// oder https://).", "error");
    return false;
  }
  const token = tokenInput.value.trim();

  urlInput.value = backendUrl;
  await browser.storage.local.set({ backendUrl, token });

  if (!(await permission)) {
    showStatus(
      `Gespeichert, aber der Zugriff auf ${new URL(backendUrl).host} wurde nicht erlaubt. ` +
        "Ohne diese Berechtigung kann die Extension das Backend nicht erreichen.",
      "error"
    );
    return true;
  }
  showStatus("Einstellungen gespeichert.", "success");
  return true;
}

// ---------------------------------------------------------------------------
// Connection test
// ---------------------------------------------------------------------------

/**
 * Tests the connection to the backend by sending an empty batch request.
 * The worker reads URL + token from storage — so save first.
 */
async function testConnection(permission: Promise<boolean>): Promise<void> {
  // First save the values just entered, so the worker can read them
  if (!(await saveSettings(permission))) return;

  showStatus("Verbindung wird getestet… (die Online-App kann beim ersten Aufruf ein paar Sekunden zum Aufwachen brauchen)", "info");

  try {
    const response = await browser.runtime.sendMessage({
      type: "batch",
      ids: [],
    }) as ExtensionResponse;

    if (response.ok) {
      showStatus("Verbindung erfolgreich. Backend antwortet.", "success");
    } else {
      // Type check: an ErrorResponse has .error
      if ("error" in response) {
        showStatus(describeError(response.error), "error");
      } else {
        showStatus("Unbekannter Fehler beim Verbindungstest.", "error");
      }
    }
  } catch (err) {
    showStatus(
      `Fehler beim Senden der Testnachricht: ${err instanceof Error ? err.message : String(err)}`,
      "error"
    );
  }
}

/** Clear message for the most common connection test errors. */
function describeError(error: string): string {
  switch (error) {
    case "unauthorized":
      return "Verbindungsfehler: Das Token wird nicht akzeptiert.";
    case "backend_unreachable":
      return "Verbindungsfehler: Backend nicht erreichbar. URL prüfen (läuft das lokale Backend?).";
    default:
      return `Verbindungsfehler: ${error}`;
  }
}

// ---------------------------------------------------------------------------
// Status display
// ---------------------------------------------------------------------------

type StatusKind = "success" | "error" | "info";

function showStatus(message: string, kind: StatusKind): void {
  statusEl.textContent = message;
  statusEl.className = `status status--${kind}`;
  // Hide the status after 5 seconds (success/info only)
  if (kind !== "error") {
    setTimeout(() => {
      if (statusEl.textContent === message) {
        statusEl.textContent = "";
        statusEl.className = "status";
      }
    }, 5_000);
  }
}

// ---------------------------------------------------------------------------
// Initialisation
// ---------------------------------------------------------------------------

document.addEventListener("DOMContentLoaded", async () => {
  urlInput = document.getElementById("backendUrl") as HTMLInputElement;
  tokenInput = document.getElementById("token") as HTMLInputElement;
  saveButton = document.getElementById("saveButton") as HTMLButtonElement;
  testButton = document.getElementById("testButton") as HTMLButtonElement;
  statusEl = document.getElementById("status") as HTMLElement;

  await loadSettings();

  saveButton.addEventListener("click", () => {
    void saveSettings(requestHostPermission(normalizeBackendUrl(urlInput.value)));
  });

  testButton.addEventListener("click", () => {
    void testConnection(requestHostPermission(normalizeBackendUrl(urlInput.value)));
  });

  document.getElementById("presetOnline")?.addEventListener("click", () => {
    urlInput.value = DEFAULT_BACKEND_URL;
  });
  document.getElementById("presetLocal")?.addEventListener("click", () => {
    urlInput.value = LOCAL_BACKEND_URL;
  });

  // Last and not awaited: a slow or failing own-sites section never blocks the backend controls.
  initOwnSites(document).catch((err) => console.warn("DAOlicious: own sites", err));
});
