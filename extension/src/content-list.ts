/**
 * content-list.ts — Chefkoch search result/list page: batch traffic lights.
 *
 * Data flow:
 *  1. Find recipe cards via selectors.ts.
 *  2. For each card find the link href, call extractRecipeId → collect unique IDs.
 *  3. No IDs → no-op (no sendMessage).
 *  4. Send a BatchRequest ({type:"batch", ids}).
 *  5. Evaluate BatchOk: inject a badge only for IDs in the verdicts map.
 *     IDs without an entry get no traffic light — NO import is triggered.
 *  6. Error → no badge, no crash.
 *  7. Idempotency via data-dao-injected on cards.
 *
 * No I/O except DOM + browser.runtime.
 */

import browser from "webextension-polyfill";

import { extractRecipeId } from "./lib/chefkoch-id";
import { resolveConfig } from "./lib/config";
import { findRecipeCards, findCardLink } from "./lib/selectors";
import { createTrafficLightBadge } from "./lib/traffic-light";
import {
  isBatchOkResponse,
  type BatchRequest,
} from "./lib/messages";

// ---------------------------------------------------------------------------
// Constants
// ---------------------------------------------------------------------------

/** Marker attribute for idempotency per card. */
const INJECTED_MARKER = "data-dao-injected";

// ---------------------------------------------------------------------------
// Core logic (exported for tests)
// ---------------------------------------------------------------------------

/**
 * Initialises the list page: finds cards, fetches batch verdicts, injects badges.
 * May be called several times — idempotency via INJECTED_MARKER.
 */
export async function initListPage(): Promise<void> {
  // 1. Find recipe cards
  const cards = findRecipeCards(document);
  if (cards.length === 0) {
    return;
  }

  // 2. Cards → link → extractRecipeId; valid IDs only; remember the card
  const cardMap = new Map<string, HTMLElement>(); // id → first card with this ID
  for (const card of cards) {
    const link = findCardLink(card);
    if (link === null) continue;
    const id = extractRecipeId(link.href);
    if (id === null) continue;
    if (!cardMap.has(id)) {
      cardMap.set(id, card);
    }
  }

  if (cardMap.size === 0) {
    // No recipe links found → no-op
    return;
  }

  // 3. Send the BatchRequest (only asks for known IDs — no import)
  const ids = Array.from(cardMap.keys());
  const request: BatchRequest = { type: "batch", ids };
  let response: unknown;
  try {
    response = await browser.runtime.sendMessage(request);
  } catch {
    // Communication error → silent (no badge, no crash)
    return;
  }

  // 4. Only evaluate BatchOk — ignore errors (no badge)
  if (!isBatchOkResponse(response)) {
    return;
  }

  // 5. Put a badge on the card for every ID in the verdicts map
  const verdicts = response.verdicts;
  const backendUrl = await resolveBackendUrl();
  for (const [id, card] of cardMap.entries()) {
    // Idempotency: already injected?
    if (card.hasAttribute(INJECTED_MARKER)) continue;

    const verdict = verdicts[id];
    if (verdict === undefined) {
      // Unknown ID → no badge, no import trigger
      continue;
    }

    // Inject the badge on the card (links to the detail page when the URL is known)
    card.setAttribute(INJECTED_MARKER, "1");
    const detailUrl = backendUrl ? `${backendUrl}/recipe/${id}` : undefined;
    const badge = createTrafficLightBadge(verdict, { detailUrl });
    card.appendChild(badge);
  }
}

/**
 * Reads the backend URL defensively from storage for the detail links
 * (without a stored value: the online app). Returns `undefined` only on a
 * storage error → badges then stay non-clickable.
 */
async function resolveBackendUrl(): Promise<string | undefined> {
  try {
    const stored = await browser.storage.local.get("backendUrl");
    return resolveConfig(stored).backendUrl;
  } catch {
    return undefined;
  }
}

// ---------------------------------------------------------------------------
// Auto-initialisation (content script entry point)
// ---------------------------------------------------------------------------

void initListPage();
