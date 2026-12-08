/**
 * own-sites.ts — Recipe sites a person adds themselves (pure, no browser APIs).
 *
 * The manifest covers Chefkoch and a few Swiss portals. Anyone can add more sites on the
 * options page: the extension asks the browser for access to that one site and then
 * registers the same detail content script there (`own-sites-sync.ts`). Whether a site
 * allows this is the person's call (its terms of use); the server import still respects
 * the site's robots.txt.
 *
 * Storage key in browser.storage.local:
 *   "ownSites" — list of origins, e.g. ["https://www.example.org"]
 */

/** Storage key of the list of own sites. */
export const OWN_SITES_KEY = "ownSites";

/** Prefix of the ids of dynamically registered content scripts. */
export const OWN_SITE_SCRIPT_PREFIX = "dao-own-";

/** Upper bound, so a broken storage value can never register hundreds of scripts. */
export const MAX_OWN_SITES = 50;

/**
 * Exact hosts of the manifest's detail-page content scripts (a test keeps this list in
 * sync with manifest.json). An own site whose pattern covers one of them would inject the
 * detail script twice there, so such a site counts as built in.
 */
export const BUILT_IN_HOSTS = [
  "www.chefkoch.de",
  "fooby.ch",
  "www.bettybossi.ch",
  "www.swissmilk.ch",
  "migusto.migros.ch",
  "www.gutekueche.ch",
];

/**
 * Turns what a person typed ("example.org", "https://www.example.org/rezepte/42") into the
 * site's origin ("https://www.example.org"). Without a scheme https is assumed. Returns
 * `undefined` for anything that is no http(s) site with a dotted host name.
 */
export function normalizeSite(input: string): string | undefined {
  let value = input.trim();
  if (value.length === 0) return undefined;
  if (!/^[a-z][a-z0-9+.-]*:\/\//i.test(value)) value = `https://${value}`;
  let parsed: URL;
  try {
    parsed = new URL(value);
  } catch {
    return undefined;
  }
  if (parsed.protocol !== "http:" && parsed.protocol !== "https:") return undefined;
  const host = parsed.hostname.toLowerCase();
  if (!/^[a-z0-9-]+(\.[a-z0-9-]+)+$/.test(host)) return undefined;
  return `${parsed.protocol}//${host}`;
}

/**
 * The domain an own site covers: the host without a leading "www.", so "example.org" and
 * "www.example.org" both cover the site with all its subdomains (most sites redirect the
 * bare domain to www. or the other way round).
 */
export function siteDomain(origin: string): string {
  return new URL(origin).hostname.replace(/^www\./, "");
}

/** True when the site's pattern covers the given host. */
export function coversHost(origin: string, host: string): boolean {
  const domain = siteDomain(origin);
  return host === domain || host.endsWith(`.${domain}`);
}

/** True when the manifest already shows the traffic light on (part of) this site. */
export function isBuiltInSite(origin: string): boolean {
  return BUILT_IN_HOSTS.some((known) => coversHost(origin, known));
}

/**
 * Match pattern for permissions and content scripts: the domain and all its subdomains
 * ("https://*.example.org/*" also matches "https://example.org/").
 */
export function sitePattern(origin: string): string {
  return `${new URL(origin).protocol}//*.${siteDomain(origin)}/*`;
}

/** Stable content-script id for a site; only letters, digits, dots and dashes. */
export function scriptIdFor(origin: string): string {
  const url = new URL(origin);
  const scheme = url.protocol === "http:" ? "http-" : "";
  return `${OWN_SITE_SCRIPT_PREFIX}${scheme}${siteDomain(origin).replace(/[^a-z0-9.-]/g, "-")}`;
}

/** True when both origins cover the same site ("example.org" and "www.example.org"). */
export function sameSite(a: string, b: string): boolean {
  return sitePattern(a) === sitePattern(b);
}

/** Reads the stored list defensively: valid, normalised, without duplicates, bounded. */
export function readOwnSites(stored: Record<string, unknown>): string[] {
  const raw = stored[OWN_SITES_KEY];
  if (!Array.isArray(raw)) return [];
  const sites: string[] = [];
  for (const item of raw) {
    if (typeof item !== "string") continue;
    const origin = normalizeSite(item);
    if (origin && !sites.some((site) => sameSite(site, origin))) sites.push(origin);
    if (sites.length >= MAX_OWN_SITES) break;
  }
  return sites;
}

/** The list with the site added, sorted by host; unchanged when the site is already there. */
export function withSite(sites: readonly string[], origin: string): string[] {
  if (sites.some((site) => sameSite(site, origin))) return [...sites];
  return [...sites, origin].sort((a, b) =>
    new URL(a).hostname.localeCompare(new URL(b).hostname)
  );
}

/** True when one more site would pass the bound (the caller refuses the add then). */
export function isListFull(sites: readonly string[], origin: string): boolean {
  return sites.length >= MAX_OWN_SITES && !sites.some((site) => sameSite(site, origin));
}

/** The list without the site. */
export function withoutSite(sites: readonly string[], origin: string): string[] {
  return sites.filter((site) => site !== origin);
}

export interface SyncPlan {
  /** Sites that need a content script registered. */
  register: string[];
  /** Ids of registered scripts whose site is gone or no longer allowed. */
  unregister: string[];
}

/**
 * Compares the sites that should carry the traffic light (stored and allowed) with the
 * content scripts registered right now. Scripts of other features (ids without the
 * prefix) are never touched.
 */
export function planSync(
  allowedSites: readonly string[],
  registeredIds: readonly string[]
): SyncPlan {
  const ours = registeredIds.filter((id) => id.startsWith(OWN_SITE_SCRIPT_PREFIX));
  const wanted = new Map(allowedSites.map((origin) => [scriptIdFor(origin), origin]));
  return {
    register: [...wanted].filter(([id]) => !ours.includes(id)).map(([, origin]) => origin),
    unregister: ours.filter((id) => !wanted.has(id)),
  };
}
