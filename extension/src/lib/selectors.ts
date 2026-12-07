/**
 * selectors.ts — Central, defensive Chefkoch DOM selectors.
 *
 * The ONLY place in the code that knows Chefkoch classes/attributes.
 * All lookups have fallbacks and return null/[] on failure instead of
 * throwing exceptions → graceful no-op in the content scripts.
 *
 * On a Chefkoch redesign: touch only this file.
 */

// ---------------------------------------------------------------------------
// Detail page: title element
// ---------------------------------------------------------------------------

/**
 * Finds the h1 title element on a Chefkoch detail page.
 *
 * Fallback chain (from specific to generic):
 *  1. h1[class*="recipe"]    — Chefkoch class contains "recipe"
 *  2. article h1             — h1 inside an article element
 *  3. main h1                — h1 inside main
 *  4. h1                     — the first h1 on the page
 *
 * @returns The element found, or null (no exception).
 */
export function findRecipeTitleElement(
  doc: Document | ParentNode = document
): HTMLElement | null {
  const selectors = [
    "h1[class*='recipe']",
    "article h1",
    "main h1",
    "h1",
  ];

  for (const sel of selectors) {
    const el = (doc as Document).querySelector?.(sel) ?? null;
    if (el instanceof HTMLElement) {
      return el;
    }
  }
  return null;
}

// ---------------------------------------------------------------------------
// List page: recipe cards
// ---------------------------------------------------------------------------

/**
 * Finds all recipe card containers on search result/category pages.
 *
 * Fallback chain:
 *  1. article.recipe-card          — current Chefkoch class
 *  2. [class*="recipe-card"]       — class contains "recipe-card"
 *  3. [class*="card"][data-id]     — generic with a data-id attribute
 *  4. article[class*="search"]     — in search results
 *
 * @returns Array of the elements found (may be empty, never null/undefined).
 */
export function findRecipeCards(
  doc: Document | ParentNode = document
): HTMLElement[] {
  const selectors = [
    "article.recipe-card",
    "[class*='recipe-card']",
    "article[class*='search-list-item']",
    "article",
  ];

  for (const sel of selectors) {
    const nodes = (doc as Document).querySelectorAll?.(sel) ?? [];
    const elements: HTMLElement[] = [];
    for (const node of Array.from(nodes)) {
      if (node instanceof HTMLElement) {
        elements.push(node);
      }
    }
    if (elements.length > 0) {
      return elements;
    }
  }
  return [];
}

/**
 * Finds the recipe link (<a href="/rezepte/.../">) inside a card.
 *
 * Fallback chain:
 *  1. a[href*="/rezepte/"]         — link with the recipe path segment
 *  2. a[class*="card"]            — link with "card" in the class
 *  3. a                            — the first link of any kind
 *
 * @returns The anchor element or null.
 */
export function findCardLink(card: HTMLElement): HTMLAnchorElement | null {
  const selectors = [
    "a[href*='/rezepte/']",
    "a[class*='card']",
    "a",
  ];

  for (const sel of selectors) {
    const el = card.querySelector(sel);
    if (el instanceof HTMLAnchorElement) {
      return el;
    }
  }
  return null;
}
