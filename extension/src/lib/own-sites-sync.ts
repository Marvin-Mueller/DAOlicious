/**
 * own-sites-sync.ts — Keeps the dynamically registered content scripts in line with the
 * person's own sites (`own-sites.ts`).
 *
 * A site carries the traffic light only while it is in the stored list AND the browser
 * still grants access to it (a person can revoke it in the browser's own settings). The
 * background worker calls `syncOwnSites` on install, on browser start, when the list
 * changes and when a permission is added or removed. Errors are swallowed: without the
 * scripting API (old browsers) the built-in portals keep working.
 */

import browser from "webextension-polyfill";

import {
  OWN_SITES_KEY,
  OWN_SITE_SCRIPT_PREFIX,
  planSync,
  readOwnSites,
  scriptIdFor,
  sitePattern,
} from "./own-sites";

/** Sites from storage that the browser still allows the extension to read. */
async function allowedSites(): Promise<string[]> {
  const sites = readOwnSites(await browser.storage.local.get(OWN_SITES_KEY));
  const allowed: string[] = [];
  for (const origin of sites) {
    if (await browser.permissions.contains({ origins: [sitePattern(origin)] })) {
      allowed.push(origin);
    }
  }
  return allowed;
}

/** Tail of the running syncs: one add fires several events, and syncs must not overlap. */
let queue: Promise<void> = Promise.resolve();

/**
 * Registers and unregisters content scripts until they match the allowed sites. Calls are
 * chained, so two events right after each other never register the same id twice.
 */
export function syncOwnSites(): Promise<void> {
  queue = queue.then(runSync);
  return queue;
}

async function runSync(): Promise<void> {
  try {
    const sites = await allowedSites();
    const registered = await browser.scripting.getRegisteredContentScripts();
    const plan = planSync(
      sites,
      registered.map((script) => script.id).filter((id) => id.startsWith(OWN_SITE_SCRIPT_PREFIX))
    );
    if (plan.unregister.length > 0) {
      await browser.scripting.unregisterContentScripts({ ids: plan.unregister });
    }
    if (plan.register.length > 0) {
      await browser.scripting.registerContentScripts(
        plan.register.map((origin) => ({
          id: scriptIdFor(origin),
          matches: [sitePattern(origin)],
          js: ["content-detail.js"],
          css: ["styles.css"],
          runAt: "document_idle" as const,
        }))
      );
    }
  } catch (err) {
    console.warn("DAOlicious: own sites could not be synced", err);
  }
}

/** Wires `syncOwnSites` to the browser events that can change the outcome. */
export function watchOwnSites(): void {
  browser.runtime.onStartup?.addListener(() => void syncOwnSites());
  browser.storage?.onChanged?.addListener((changes, area) => {
    if (area === "local" && OWN_SITES_KEY in changes) void syncOwnSites();
  });
  browser.permissions?.onAdded?.addListener(() => void syncOwnSites());
  browser.permissions?.onRemoved?.addListener(() => void syncOwnSites());
}
