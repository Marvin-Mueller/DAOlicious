/**
 * recipe-page.ts — Decides whether the current page is a single recipe.
 *
 * Chefkoch: the URL carries the recipe ID (`chefkoch-id.ts`).
 * Other portals (manifest `content_scripts`): the page publishes a schema.org/Recipe
 * as JSON-LD, the same data the server import reads. Category and search pages of
 * those portals publish none, so they stay untouched.
 *
 * Pure functions on the given document — no network, no storage.
 */

import { extractRecipeId } from "./chefkoch-id";

/**
 * True when the page's JSON-LD describes exactly one schema.org Recipe. A list page that
 * publishes several recipes is no single recipe and gets no traffic light.
 */
export function hasRecipeJsonLd(doc: Document | ParentNode = document): boolean {
  const scripts = doc.querySelectorAll?.('script[type="application/ld+json"]') ?? [];
  let recipes = 0;
  for (const script of Array.from(scripts)) {
    try {
      recipes += countRecipes(JSON.parse(script.textContent ?? ""), 0);
    } catch {
      // Broken JSON on the portal: not our recipe signal, keep looking.
    }
  }
  return recipes === 1;
}

/**
 * True for a page that should get the traffic light next to its title. Chefkoch is
 * decided by its URL alone; every other portal by its JSON-LD (some, like Fooby, use
 * Chefkoch-like `/rezepte/<n>/` paths, so the Chefkoch rule must not apply there).
 */
export function isRecipePage(url: string, doc: Document | ParentNode = document): boolean {
  return isChefkoch(url) ? extractRecipeId(url) !== null : hasRecipeJsonLd(doc);
}

function isChefkoch(url: string): boolean {
  try {
    const host = new URL(url).hostname;
    return host === "chefkoch.de" || host.endsWith(".chefkoch.de");
  } catch {
    return false;
  }
}

/** `Recipe`, `schema:Recipe`, `https://schema.org/Recipe` and similar spellings. */
function isRecipeType(type: unknown): boolean {
  return typeof type === "string" && /(^|[/:#])Recipe$/.test(type);
}

/** Counts Recipe nodes in arrays, `@graph` and nested objects (depth-limited). */
function countRecipes(node: unknown, depth: number): number {
  if (depth > 4 || node === null || typeof node !== "object") {
    return 0;
  }
  if (Array.isArray(node)) {
    return node.reduce<number>((sum, item) => sum + countRecipes(item, depth + 1), 0);
  }
  const record = node as Record<string, unknown>;
  const type = record["@type"];
  if (isRecipeType(type) || (Array.isArray(type) && type.some(isRecipeType))) {
    return 1;
  }
  return countRecipes(record["@graph"], depth + 1) + countRecipes(record["mainEntity"], depth + 1);
}
