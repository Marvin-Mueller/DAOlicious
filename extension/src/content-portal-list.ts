/**
 * content-portal-list.ts — Swiss recipe portals: traffic lights on recipe cards.
 *
 * Runs on every page of the supported portals (list, overview, search and the
 * "more recipes" blocks on recipe pages). Data flow:
 *  1. Collect same-site links (lib/portal-links.ts), at most MAX_LINKS.
 *  2. Ask the backend in batches of BATCH_SIZE (`urls`, read-only: the backend
 *     maps each address to its recipe ID and never imports). The page's own address
 *     rides along in the first batch, so a link back to the current recipe (other
 *     slash or tracking parameters) gets no second traffic light.
 *  3. Put a badge on the card of every link the household already has, or right after
 *     the link when the card holds other recipes too (lib/portal-links.ts).
 *  4. Errors → no badge, no crash. Idempotent per card (data-dao-injected).
 *  5. Client-side navigation to another URL: remove this script's badges and markers
 *     and start over, so no verdict stays next to a card that now shows another dish.
 *
 * No I/O except DOM + browser.runtime.
 */

import browser from "webextension-polyfill";

import { readBackendUrl } from "./lib/backend-url";
import { isBatchOkResponse, type BatchRequest, type Verdict } from "./lib/messages";
import { badgeSpotFor, collectPortalLinks, type PortalLink } from "./lib/portal-links";
import { createTrafficLightBadge } from "./lib/traffic-light";

/** Marker attribute for idempotency per card (or per link when the badge sits after it). */
const INJECTED_MARKER = "data-dao-injected";

/** Marks the badges of this script, so a new page can remove exactly them. */
const BADGE_MARKER = "data-dao-portal-badge";

/** The backend accepts at most 100 entries per batch request. */
const BATCH_SIZE = 100;

/** Upper bound per page, so a long overview costs at most three or four requests. */
const MAX_LINKS = 300;

/** Debounce of the page watcher, as in content-detail.ts. */
const WATCH_DEBOUNCE_MS = 50;

interface Found {
  link: PortalLink;
  verdict: Verdict;
  id: string | undefined;
}

/** URL the current badges belong to. */
let pageUrl: string | null = null;
let observer: MutationObserver | null = null;
let watchTimer: ReturnType<typeof setTimeout> | null = null;

/** Asks the backend for one batch; errors give no result. */
async function lookUp(
  urls: string[]
): Promise<{ verdicts: Record<string, Verdict>; urlIds: Record<string, string> } | null> {
  const request: BatchRequest = { type: "batch", ids: [], urls };
  let response: unknown;
  try {
    response = await browser.runtime.sendMessage(request);
  } catch {
    return null;
  }
  if (!isBatchOkResponse(response)) return null;
  return { verdicts: response.verdicts, urlIds: response.urlIds ?? {} };
}

/** Looks up all links; the page's own address goes along in the first batch. */
async function lookUpAll(links: PortalLink[], ownUrl: string): Promise<Found[]> {
  const found: Found[] = [];
  let ownId: string | undefined;
  for (let start = 0; start < links.length; ) {
    const first = start === 0;
    const batch = links.slice(start, start + (first ? BATCH_SIZE - 1 : BATCH_SIZE));
    start += batch.length;
    const answer = await lookUp(first ? [...batch.map((l) => l.url), ownUrl] : batch.map((l) => l.url));
    if (answer === null) continue;
    if (first) ownId = answer.urlIds[ownUrl];

    for (const link of batch) {
      const verdict = answer.verdicts[link.url];
      if (verdict !== undefined) {
        found.push({ link, verdict, id: answer.urlIds[link.url] });
      }
    }
  }
  // A link back to the recipe this page shows: content-detail.ts already has its badge.
  return ownId === undefined ? found : found.filter((f) => f.id !== ownId);
}

/** Removes this script's badges and markers (client-side navigation to another page). */
function clearBadges(): void {
  for (const badge of Array.from(document.querySelectorAll(`[${BADGE_MARKER}]`))) {
    badge.remove();
  }
  for (const marked of Array.from(document.querySelectorAll(`[${INJECTED_MARKER}]`))) {
    marked.removeAttribute(INJECTED_MARKER);
  }
}

/** Watches for client-side navigation (history API) and starts over on a new URL. */
function startWatching(): void {
  if (observer !== null || typeof MutationObserver === "undefined") return;
  observer = new MutationObserver(() => {
    if (watchTimer !== null) return;
    watchTimer = setTimeout(() => {
      watchTimer = null;
      if (location.href !== pageUrl) {
        clearBadges();
        void initPortalListPage();
      }
    }, WATCH_DEBOUNCE_MS);
  });
  observer.observe(document.documentElement, { childList: true, subtree: true });
}

/**
 * Stops watching the page. Tests call it after each case, so no timer of an earlier
 * module instance fires once the DOM environment is gone.
 */
export function stopPortalListPage(): void {
  observer?.disconnect();
  observer = null;
  if (watchTimer !== null) {
    clearTimeout(watchTimer);
    watchTimer = null;
  }
}

/**
 * Initialises a portal page: finds links, fetches batch verdicts, injects badges.
 * May be called several times — idempotency via INJECTED_MARKER.
 */
export async function initPortalListPage(): Promise<void> {
  const requestUrl = location.href;
  pageUrl = requestUrl;
  startWatching();

  const links = collectPortalLinks(document, requestUrl, MAX_LINKS);
  if (links.length === 0) return;

  const found = await lookUpAll(links, requestUrl);
  // The page changed while we were asking: these verdicts belong to the old one.
  if (found.length === 0 || location.href !== requestUrl) return;

  const backendUrl = await readBackendUrl();
  if (location.href !== requestUrl) return;
  for (const { link, verdict, id } of found) {
    const spot = badgeSpotFor(link.anchor);
    if (spot.element.hasAttribute(INJECTED_MARKER)) continue;

    spot.element.setAttribute(INJECTED_MARKER, "1");
    const detailUrl = backendUrl && id ? `${backendUrl}/recipe/${id}` : undefined;
    const badge = createTrafficLightBadge(verdict, { detailUrl });
    badge.setAttribute(BADGE_MARKER, "1");
    if (spot.mode === "append") {
      spot.element.appendChild(badge);
    } else {
      spot.element.after(badge);
    }
  }
}

void initPortalListPage();
