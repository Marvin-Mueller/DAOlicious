/**
 * portal-links.ts — Finds links to other pages of the same portal (pure DOM).
 *
 * Used on the Swiss recipe portals' list and overview pages: every same-site link
 * is a candidate; the backend answers only for recipes the household already has,
 * so no portal-specific card selectors are needed (they break with every redesign).
 * Links in navigation, header and footer are skipped, and so is the page itself.
 *
 * No I/O, no browser APIs.
 */

/** A candidate link: the address sent to the backend and the first anchor with it. */
export interface PortalLink {
  url: string;
  anchor: HTMLAnchorElement;
}

/** Areas that hold menus, not recipe cards. */
const SKIPPED_AREAS = "nav, header, footer, [role='navigation'], .dao-badge";

/** Card-like containers a badge is put into (else the link's parent). */
const CARD_CONTAINERS = "article, li";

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

/**
 * Collects same-site links of `doc` in document order, one per address, at most `max`.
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
  const links: PortalLink[] = [];
  for (const anchor of Array.from(doc.querySelectorAll("a[href]"))) {
    if (links.length >= max) break;
    if (!(anchor instanceof HTMLAnchorElement)) continue;
    if (anchor.closest(SKIPPED_AREAS) !== null) continue;

    const url = withoutFragment(anchor.href);
    if (url === null || siteOf(url.hostname) !== site) continue;
    if (url.pathname === "/" || url.pathname === "") continue;
    if (seen.has(url.href)) continue;

    seen.add(url.href);
    links.push({ url: url.href, anchor });
  }
  return links;
}

/** The element a badge for `anchor` goes into: its card, else its parent. */
export function cardFor(anchor: HTMLAnchorElement): HTMLElement {
  const card = anchor.closest(CARD_CONTAINERS);
  if (card instanceof HTMLElement) return card;
  return anchor.parentElement ?? anchor;
}
