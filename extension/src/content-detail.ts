/**
 * content-detail.ts — Recipe page (Chefkoch or another portal from the manifest):
 * traffic light next to the recipe title.
 *
 * Data flow:
 *  1. isRecipePage(location.href, document) → no recipe yet → watch the page for a while.
 *     Single-page portals may add the schema.org Recipe (or the title) only after
 *     hydration, so detection runs again on DOM changes for LATE_RECIPE_WINDOW_MS.
 *     On client-side navigation to another URL everything starts over (badge removed).
 *  2. Find the title element defensively via selectors.ts → not found → as in 1.
 *  3. Idempotency check via data-dao-injected on the title.
 *  4. Inject a spinner inline next to the title.
 *  5. Send a VerdictRequest via browser.runtime.sendMessage.
 *  6. Evaluate the answer with type guards:
 *     VerdictOk → replace the spinner with the traffic light (flagSummary as tooltip).
 *     Error     → replace the spinner with an error badge.
 *
 * No I/O except DOM + browser.runtime — no fetch, no token access.
 */

import browser from "webextension-polyfill";

import { resolveConfig } from "./lib/config";
import { isRecipePage } from "./lib/recipe-page";
import { findRecipeTitleElement } from "./lib/selectors";
import {
  createTrafficLightBadge,
  createSpinnerBadge,
  createErrorBadge,
} from "./lib/traffic-light";
import {
  isVerdictOkResponse,
  isErrorResponse,
  type VerdictRequest,
} from "./lib/messages";

// ---------------------------------------------------------------------------
// Constants
// ---------------------------------------------------------------------------

/** Marker on the injected badge — detects an injection that already happened. */
const BADGE_MARKER = "data-dao-badge";
/** Phase marker on the badge, so render() avoids needless redraws. */
const PHASE_MARKER = "data-dao-phase";
/**
 * How long after a page (URL) starts a recipe that shows up late is still picked up.
 * Bounded, so list pages with endless scrolling do not re-parse their JSON-LD forever.
 */
export const LATE_RECIPE_WINDOW_MS = 10_000;

// ---------------------------------------------------------------------------
// Module state: the verdict is fetched exactly ONCE per page URL; render() is
// idempotent and may run any number of times (e.g. when the SPA re-renders the title).
// When a portal navigates client-side (history API), the observer notices the new URL,
// drops the old badge and starts over, so no verdict ever sits next to another dish.
// ---------------------------------------------------------------------------

type BadgeState =
  | { phase: "loading" }
  | {
      phase: "ok";
      verdict: Parameters<typeof createTrafficLightBadge>[0];
      flagSummary: string[];
      detailUrl?: string | undefined;
    }
  | { phase: "error"; message: string };

let state: BadgeState = { phase: "loading" };
let requested = false;
/** URL the current state belongs to (set when initDetailPage runs). */
let pageUrl: string | null = null;
let observer: MutationObserver | null = null;
let renderTimer: ReturnType<typeof setTimeout> | null = null;
/** When the current URL was first seen; starts the window for a late recipe. */
let pageStartedAt = 0;

/** Builds the DOM node for the current state (fresh, never reused). */
function buildBadgeNode(): HTMLElement {
  let node: HTMLElement;
  if (state.phase === "ok") {
    node = createTrafficLightBadge(state.verdict, {
      flagSummary: state.flagSummary,
      detailUrl: state.detailUrl,
    });
  } else if (state.phase === "error") {
    node = createErrorBadge(state.message);
  } else {
    node = createSpinnerBadge();
  }
  node.setAttribute(BADGE_MARKER, "1");
  node.setAttribute(PHASE_MARKER, state.phase);
  return node;
}

/**
 * Ensures the title carries exactly one badge matching the current state.
 * Idempotent: if a badge of the current phase already exists, nothing happens
 * (prevents flicker and endless loops with the MutationObserver).
 */
function render(): void {
  if (location.href !== pageUrl) {
    return; // navigated away: the state belongs to the previous page
  }
  const titleEl = findRecipeTitleElement(document);
  if (titleEl === null) {
    return;
  }
  const existing = titleEl.querySelector(`[${BADGE_MARKER}]`);
  if (existing !== null && existing.getAttribute(PHASE_MARKER) === state.phase) {
    return; // already up to date
  }
  if (existing !== null) {
    existing.remove();
  }
  titleEl.appendChild(buildBadgeNode());
}

/**
 * Watches the DOM for SPA re-renders (Chefkoch hydrates and replaces the title
 * element after loading) and re-attaches the badge when needed.
 * Debounced; the render() dedup prevents a loop through our own mutations.
 */
function startObserver(): void {
  if (observer !== null || typeof MutationObserver === "undefined") {
    return;
  }
  observer = new MutationObserver(() => {
    if (renderTimer !== null) {
      return;
    }
    renderTimer = setTimeout(() => {
      renderTimer = null;
      if (location.href !== pageUrl) {
        void restartForNewPage();
        return;
      }
      if (!requested && Date.now() - pageStartedAt < LATE_RECIPE_WINDOW_MS) {
        void initDetailPage(); // the recipe data or the title may have arrived just now
        return;
      }
      if (requested) {
        render(); // only a detected recipe carries a badge
      }
    }, 50);
  });
  observer.observe(document.documentElement, { childList: true, subtree: true });
}

/**
 * Client-side navigation to another URL: remove every badge of the previous page,
 * forget its verdict and run the detection again for the new page.
 */
async function restartForNewPage(): Promise<void> {
  for (const badge of Array.from(document.querySelectorAll(`[${BADGE_MARKER}]`))) {
    badge.remove();
  }
  state = { phase: "loading" };
  requested = false;
  await initDetailPage();
}

/**
 * Builds the URL of the detail page in the app (`<backendUrl>/recipe/<id>`) for
 * the clickable badge. Without a stored URL: the online app. If storage access
 * fails, `undefined` is returned → the badge stays non-clickable instead of
 * breaking.
 */
async function resolveDetailUrl(id: string): Promise<string | undefined> {
  try {
    const stored = await browser.storage.local.get("backendUrl");
    return `${resolveConfig(stored).backendUrl}/recipe/${id}`;
  } catch {
    return undefined;
  }
}

/**
 * Stops watching the page: disconnects the observer and drops a pending re-render.
 * Tests call it after each case, so no timer of an earlier module instance fires once
 * the DOM environment is gone.
 */
export function stopDetailPage(): void {
  observer?.disconnect();
  observer = null;
  if (renderTimer !== null) {
    clearTimeout(renderTimer);
    renderTimer = null;
  }
}

// ---------------------------------------------------------------------------
// Core logic (exported for tests)
// ---------------------------------------------------------------------------

/**
 * Initialises the detail page: finds the title, injects the spinner, fetches the
 * verdict (exactly once) and keeps the badge stable across SPA re-renders.
 */
export async function initDetailPage(): Promise<void> {
  const requestUrl = location.href;
  if (requestUrl !== pageUrl) {
    pageStartedAt = Date.now();
  }
  pageUrl = requestUrl;
  // Watch the DOM from the start: SPA re-renders, client-side navigation and a recipe
  // that a single-page portal only adds after hydration (checked again for a while).
  startObserver();

  // 1. Only single recipes: a Chefkoch recipe URL, or a portal page with a schema.org Recipe
  if (!isRecipePage(requestUrl, document)) {
    // Not a recipe (yet; e.g. category page) → no badge
    return;
  }

  // 2. Find the title element
  const titleEl = findRecipeTitleElement(document);
  if (titleEl === null) {
    // DOM has no recognisable title (yet) → no badge
    return;
  }

  // 3. Inject the spinner (the observer keeps it across SPA re-renders)
  render();

  // 4. Fetch the verdict only ONCE (idempotent on repeated calls/SPA)
  if (requested) {
    return;
  }
  requested = true;

  // 5. Send the VerdictRequest
  const request: VerdictRequest = { type: "verdict", url: requestUrl };
  let response: unknown;
  try {
    response = await browser.runtime.sendMessage(request);
  } catch {
    if (requestUrl !== pageUrl) {
      return; // navigated away meanwhile; the new page has its own request
    }
    // Communication error with the worker (e.g. extension reload) → error badge
    state = { phase: "error", message: "Extension-Worker nicht erreichbar" };
    render();
    return;
  }

  // 6. Evaluate the answer → set state → re-render (only for the page that asked)
  const detailUrl = isVerdictOkResponse(response)
    // The server names the stored ID (portal IDs are hashes only it computes).
    ? await resolveDetailUrl(response.id)
    : undefined;
  if (requestUrl !== pageUrl) {
    return; // navigated away meanwhile; never show this verdict next to another dish
  }
  if (isVerdictOkResponse(response)) {
    state = {
      phase: "ok",
      verdict: response.verdict,
      flagSummary: response.flagSummary,
      detailUrl,
    };
  } else if (isErrorResponse(response)) {
    state = { phase: "error", message: errorCodeToMessage(response.error, response.detail) };
  } else {
    state = { phase: "error", message: "Unbekannte Antwort vom Backend" };
  }
  render();
}

// ---------------------------------------------------------------------------
// Error code → display text (German UI strings)
// ---------------------------------------------------------------------------

function errorCodeToMessage(
  error: string,
  detail?: string
): string {
  const messages: Record<string, string> = {
    backend_unreachable: "Backend nicht erreichbar",
    unauthorized:        "Ungültiger Token (Einstellungen prüfen)",
    invalid_url:         "Keine gültige Rezept-URL",
    import_failed:       "Import fehlgeschlagen",
    import_inconsistent: "Import fehlgeschlagen (inkonsistent)",
    bad_request:         "Ungültige Anfrage",
    unknown:             "Unbekannter Fehler",
  };
  const base = messages[error] ?? "Unbekannter Fehler";
  return detail ? `${base}: ${detail}` : base;
}

// ---------------------------------------------------------------------------
// Auto-initialisation (content script entry point)
// ---------------------------------------------------------------------------

void initDetailPage();
