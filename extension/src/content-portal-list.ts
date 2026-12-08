/**
 * content-portal-list.ts — Swiss recipe portals: traffic lights on recipe cards.
 *
 * Runs on every page of the supported portals (list, overview, search and the
 * "more recipes" blocks on recipe pages). Data flow:
 *  1. Collect same-site links (lib/portal-links.ts), at most MAX_LINKS.
 *  2. Ask the backend in batches of BATCH_SIZE (`urls`, read-only: the backend
 *     maps each address to its recipe ID and never imports).
 *  3. Put a badge on the card of every link the household already has.
 *  4. Errors → no badge, no crash. Idempotent per card (data-dao-injected).
 *
 * No I/O except DOM + browser.runtime.
 */

import browser from "webextension-polyfill";

import { readBackendUrl } from "./lib/backend-url";
import { isBatchOkResponse, type BatchRequest, type Verdict } from "./lib/messages";
import { cardFor, collectPortalLinks, type PortalLink } from "./lib/portal-links";
import { createTrafficLightBadge } from "./lib/traffic-light";

/** Marker attribute for idempotency per card. */
const INJECTED_MARKER = "data-dao-injected";

/** The backend accepts at most 100 entries per batch request. */
const BATCH_SIZE = 100;

/** Upper bound per page, so a long overview costs at most three requests. */
const MAX_LINKS = 300;

interface Found {
  link: PortalLink;
  verdict: Verdict;
  id: string | undefined;
}

/** Asks the backend for one batch; errors give an empty result. */
async function lookUp(links: PortalLink[]): Promise<Found[]> {
  const request: BatchRequest = { type: "batch", ids: [], urls: links.map((l) => l.url) };
  let response: unknown;
  try {
    response = await browser.runtime.sendMessage(request);
  } catch {
    return [];
  }
  if (!isBatchOkResponse(response)) return [];

  const found: Found[] = [];
  for (const link of links) {
    const verdict = response.verdicts[link.url];
    if (verdict !== undefined) {
      found.push({ link, verdict, id: response.urlIds?.[link.url] });
    }
  }
  return found;
}

/**
 * Initialises a portal page: finds links, fetches batch verdicts, injects badges.
 * May be called several times — idempotency via INJECTED_MARKER.
 */
export async function initPortalListPage(): Promise<void> {
  const links = collectPortalLinks(document, document.location.href, MAX_LINKS);
  if (links.length === 0) return;

  const found: Found[] = [];
  for (let start = 0; start < links.length; start += BATCH_SIZE) {
    found.push(...(await lookUp(links.slice(start, start + BATCH_SIZE))));
  }
  if (found.length === 0) return;

  const backendUrl = await readBackendUrl();
  for (const { link, verdict, id } of found) {
    const card = cardFor(link.anchor);
    if (card.hasAttribute(INJECTED_MARKER)) continue;

    card.setAttribute(INJECTED_MARKER, "1");
    const detailUrl = backendUrl && id ? `${backendUrl}/recipe/${id}` : undefined;
    card.appendChild(createTrafficLightBadge(verdict, { detailUrl }));
  }
}

void initPortalListPage();
