/**
 * backend-url.ts — Reads the app's base URL for the clickable badges.
 *
 * Without a stored value: the online app. Returns `undefined` only on a storage
 * error → badges then stay non-clickable instead of breaking.
 */

import browser from "webextension-polyfill";

import { resolveConfig } from "./config";

export async function readBackendUrl(): Promise<string | undefined> {
  try {
    const stored = await browser.storage.local.get("backendUrl");
    return resolveConfig(stored).backendUrl;
  } catch {
    return undefined;
  }
}
