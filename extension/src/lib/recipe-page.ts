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

/** True when one of the page's JSON-LD blocks describes a schema.org Recipe. */
export function hasRecipeJsonLd(doc: Document | ParentNode = document): boolean {
  const scripts = doc.querySelectorAll?.('script[type="application/ld+json"]') ?? [];
  for (const script of Array.from(scripts)) {
    try {
      if (containsRecipe(JSON.parse(script.textContent ?? ""), 0)) {
        return true;
      }
    } catch {
      // Broken JSON on the portal: not our recipe signal, keep looking.
    }
  }
  return false;
}

/** True for a page that should get the traffic light next to its title. */
export function isRecipePage(url: string, doc: Document | ParentNode = document): boolean {
  return extractRecipeId(url) !== null || (!isChefkoch(url) && hasRecipeJsonLd(doc));
}

function isChefkoch(url: string): boolean {
  try {
    return new URL(url).hostname.endsWith("chefkoch.de");
  } catch {
    return false;
  }
}

/** Walks arrays, `@graph` and nested objects (depth-limited) looking for `@type: Recipe`. */
function containsRecipe(node: unknown, depth: number): boolean {
  if (depth > 4 || node === null || typeof node !== "object") {
    return false;
  }
  if (Array.isArray(node)) {
    return node.some((item) => containsRecipe(item, depth + 1));
  }
  const record = node as Record<string, unknown>;
  const type = record["@type"];
  if (type === "Recipe" || (Array.isArray(type) && type.includes("Recipe"))) {
    return true;
  }
  return containsRecipe(record["@graph"], depth + 1) || containsRecipe(record["mainEntity"], depth + 1);
}
