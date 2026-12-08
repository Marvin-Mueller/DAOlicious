/**
 * portal-links.ts — Finds links to other pages of the same portal (pure DOM).
 *
 * Used on the Swiss recipe portals' list and overview pages: every same-site link
 * is a candidate; the backend answers only for recipes the household already has,
 * so no portal-specific card selectors are needed (they break with every redesign).
 * Page-level navigation, header and footer are skipped, and so is the page itself.
 * Nobody could check the rules against every portal layout, so they fail safe: when a
 * card is ambiguous, the badge goes right next to its own link instead.
 *
 * No I/O, no browser APIs.
 */

/** A candidate link: the address sent to the backend and the first anchor with it. */
export interface PortalLink {
  url: string;
  anchor: HTMLAnchorElement;
}

/** Where a badge goes: appended to a card, or right after the link itself. */
export interface BadgeSpot {
  element: HTMLElement;
  mode: "append" | "after";
}

/** Always menus or our own output, wherever they sit. */
const SKIPPED_ALWAYS = "nav, [role='navigation'], [role='banner'], [role='contentinfo'], .dao-badge";

/** Page header and footer; a card's own header or footer (inside article/li) is fine. */
const PAGE_AREAS = "header, footer";

/** Card-like containers a badge is put into (else the link's parent). */
const CARD_CONTAINERS = "article, li";

/** Links in these areas are the page's content and come first when the cap is reached. */
const CONTENT_AREAS = "main, [role='main'], article, li";

/** Host name without a leading `www.`, lower-cased. */
function siteOf(host: string): string {
  return host.toLowerCase().replace(/^www\./, "");
}

/** The address without its fragment, or null when it is no http(s) link. */
function withoutFragment(href: string): URL | null {
  try {
    const url = new URL(href);
    if (url.protocol !== "https:" && url.protocol !== "http:") return null;
    url.hash = "";
    return url;
  } catch {
    return null;
  }
}

/** True when the link sits in a menu, the page header/footer or one of our badges. */
function inSkippedArea(anchor: HTMLAnchorElement): boolean {
  if (anchor.closest(SKIPPED_ALWAYS) !== null) return true;
  const area = anchor.closest(PAGE_AREAS);
  return area !== null && area.closest(CARD_CONTAINERS) === null;
}

/** The candidate address of `anchor` on `site`, or null when it is none. */
function candidateOf(anchor: HTMLAnchorElement, site: string): URL | null {
  if (inSkippedArea(anchor)) return null;
  const url = withoutFragment(anchor.href);
  if (url === null || siteOf(url.hostname) !== site) return null;
  if (url.pathname === "/" || url.pathname === "") return null;
  return url;
}

/**
 * Collects same-site links of `doc`, one per address, at most `max`. Links inside the
 * page's content (main, article, li) come first, so sidebars and tag lists do not push
 * the result cards past the cap; otherwise document order.
 * `pageUrl` is the page's own address (skipped, also with another fragment).
 */
export function collectPortalLinks(
  doc: Document,
  pageUrl: string,
  max: number
): PortalLink[] {
  const page = withoutFragment(pageUrl);
  if (page === null) return [];
  const site = siteOf(page.hostname);

  const seen = new Set<string>([page.href]);
  const content: PortalLink[] = [];
  const rest: PortalLink[] = [];
  for (const anchor of Array.from(doc.querySelectorAll("a[href]"))) {
    if (content.length >= max) break;
    if (!(anchor instanceof HTMLAnchorElement)) continue;
    const url = candidateOf(anchor, site);
    if (url === null || seen.has(url.href)) continue;

    seen.add(url.href);
    (anchor.closest(CONTENT_AREAS) !== null ? content : rest).push({ url: url.href, anchor });
  }
  return [...content, ...rest].slice(0, max);
}

/**
 * Where the badge for `anchor` goes: its card (closest article/li, else its parent) when
 * that holds no link to another address of the site, else right after the link. A
 * container with several recipes (a whole recipe page in one article, a grid of bare
 * links) would otherwise put one recipe's traffic light next to another dish.
 */
export function badgeSpotFor(anchor: HTMLAnchorElement): BadgeSpot {
  const own = withoutFragment(anchor.href);
  const container = anchor.closest(CARD_CONTAINERS) ?? anchor.parentElement;
  if (own === null || !(container instanceof HTMLElement)) {
    return { element: anchor, mode: "after" };
  }

  const site = siteOf(own.hostname);
  const mixed = Array.from(container.querySelectorAll("a[href]")).some((other) => {
    if (!(other instanceof HTMLAnchorElement) || other === anchor) return false;
    const url = candidateOf(other, site);
    return url !== null && url.href !== own.href;
  });
  return mixed ? { element: anchor, mode: "after" } : { element: container, mode: "append" };
}
