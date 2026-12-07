/**
 * traffic-light.ts — DOM building blocks for the tolerance traffic light.
 *
 * Pure functions without side effects other than creating elements.
 * No I/O, no browser.* API calls — so directly unit-testable (jsdom).
 *
 * Used by T5:
 *   - content-detail.ts: spinner → traffic light badge after the worker's answer
 *   - content-list.ts:   traffic light badge per card for known IDs
 */

import type { Verdict } from "./messages";

// ---------------------------------------------------------------------------
// Public option types
// ---------------------------------------------------------------------------

export interface TrafficLightBadgeOptions {
  /**
   * Short list of reasons for the tooltip ("why yellow?").
   * Joined into a comma-separated string and shown in the tooltip after the
   * verdict label. Empty array → the label only.
   */
  flagSummary?: string[];

  /**
   * When set, the badge becomes a link to the detail page in the app
   * (e.g. `https://localhost:7061/recipe/chefkoch-123`) that shows the full
   * reasoning in a new tab. Without a value the badge is not clickable.
   */
  detailUrl?: string | undefined;
}

// ---------------------------------------------------------------------------
// DAOlicious logo (leaf D, negative space) — as inline SVG so it scales
// losslessly without web_accessible_resources. Colour via CSS (fill).
// ---------------------------------------------------------------------------

const SVG_NS = "http://www.w3.org/2000/svg";

/** Creates the DAOlicious logo (leaf D) as an inline SVG element. */
function createLogo(): SVGSVGElement {
  const svg = document.createElementNS(SVG_NS, "svg");
  svg.setAttribute("class", "dao-badge__logo");
  svg.setAttribute("viewBox", "0 0 64 64");
  svg.setAttribute("aria-hidden", "true");
  const path = document.createElementNS(SVG_NS, "path");
  path.setAttribute("fill-rule", "evenodd");
  // Outer "D" minus a leaf-shaped inner space (negative space).
  path.setAttribute(
    "d",
    "M14 10 H34 C49 10 56 19 56 32 C56 45 49 54 34 54 H14 Z " +
      "M30 21 C22 27 22 37 30 43 C39 38 39 27 30 21 Z"
  );
  svg.appendChild(path);
  return svg;
}

// ---------------------------------------------------------------------------
// Internal helper
// ---------------------------------------------------------------------------

/**
 * Creates a span element with the given classes and optional text.
 */
function makeSpan(classes: string[], text?: string): HTMLSpanElement {
  const el = document.createElement("span");
  for (const cls of classes) {
    el.classList.add(cls);
  }
  if (text !== undefined) {
    el.textContent = text;
  }
  return el;
}

// ---------------------------------------------------------------------------
// Public API
// ---------------------------------------------------------------------------

/**
 * DAOlicious badge for a concrete verdict: logo pill with a traffic light dot.
 *
 * Layout: [leaf-D logo] [coloured traffic light dot]. The verdict label and the
 * reasoning are in the tooltip (title), the full breakdown behind the link to
 * the detail page (detailUrl set → clickable <a>, otherwise <span>).
 *
 * Classes:
 *   dao-badge  (always set — shared base class)
 *   dao-badge--green | dao-badge--yellow | dao-badge--red
 *
 * Attributes:
 *   data-dao-verdict — e.g. "Green", "Yellow", "Red"
 *   title            — "<Label>" or "<Label> – <flagSummary>"
 *   aria-label       — "DAOlicious: <Label> – <flagSummary>"
 *
 * The labels are German UI text.
 */
export function createTrafficLightBadge(
  verdict: Verdict,
  opts?: TrafficLightBadgeOptions
): HTMLElement {
  const colorMap: Record<Verdict, { cls: string; label: string }> = {
    Green:  { cls: "dao-badge--green",  label: "Grün" },
    Yellow: { cls: "dao-badge--yellow", label: "Gelb" },
    Red:    { cls: "dao-badge--red",    label: "Rot"  },
  };

  const { cls, label } = colorMap[verdict];
  const summary = opts?.flagSummary ?? [];
  const tooltip = summary.length > 0 ? `${label} – ${summary.join(", ")}` : label;

  // Clickable to the detail page, otherwise a non-interactive span.
  const detailUrl = opts?.detailUrl;
  const root: HTMLElement = detailUrl
    ? document.createElement("a")
    : document.createElement("span");
  root.classList.add("dao-badge", cls);
  root.setAttribute("data-dao-verdict", verdict);
  root.title = tooltip;
  root.setAttribute("aria-label", `DAOlicious: ${tooltip}`);

  if (root instanceof HTMLAnchorElement && detailUrl) {
    root.href = detailUrl;
    root.target = "_blank";
    root.rel = "noopener noreferrer";
  }

  root.appendChild(createLogo());

  const dot = document.createElement("span");
  dot.classList.add("dao-badge__dot");
  root.appendChild(dot);

  return root;
}

/**
 * Spinner badge for the loading state (while the backend request runs).
 *
 * Class: dao-spinner
 * aria-label: accessibility
 */
export function createSpinnerBadge(): HTMLElement {
  const el = makeSpan(["dao-spinner"]);
  el.setAttribute("aria-label", "Verträglichkeit wird geprüft…");
  el.setAttribute("role", "status");
  return el;
}

/**
 * Error badge for when the backend is unreachable or the import failed.
 *
 * Class: dao-error-badge
 * Shows "?" as the label; the error message as the tooltip.
 */
export function createErrorBadge(message: string): HTMLElement {
  const el = makeSpan(["dao-error-badge"], "?");
  if (message) {
    el.title = message;
  }
  return el;
}
