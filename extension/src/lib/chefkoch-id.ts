/**
 * chefkoch-id.ts — Extract stable recipe IDs from Chefkoch URLs.
 *
 * Single Source of Truth: the rule here mirrors the Python `scrape_web.recipe_id_for_url`
 * in `ingest/daolicious_ingest/import_recipes.py` and the C# `RecipeIdFromAddress`
 * in `src/DAOlicious.Web/Import/RecipeImportHelper.cs`.
 *
 * Rule: search for `/rezepte/(\d+)/` anywhere in the URL path.
 *   Match  → return `"chefkoch-<digits>"`
 *   No match → return null
 *
 * This is a pure function with no side effects — safe to call in any context
 * (content scripts, background worker, options page, tests).
 */

/** Pattern mirrors Python: `re.search(r"/rezepte/(\d+)/", url)` */
const RECIPE_ID_RE = /\/rezepte\/(\d+)\//;

/**
 * Extract the stable recipe ID from a Chefkoch URL.
 *
 * @param url - Any URL string (Chefkoch or otherwise).
 * @returns `"chefkoch-<digits>"` when the URL contains a `/rezepte/<digits>/`
 *   segment, or `null` when no match is found.
 *
 * @example
 * extractRecipeId("https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html")
 * // → "chefkoch-4432551781096876"
 *
 * extractRecipeId("https://www.chefkoch.de/rezepte/kategorien/")
 * // → null
 */
export function extractRecipeId(url: string): string | null {
  const match = RECIPE_ID_RE.exec(url);
  if (match === null) {
    return null;
  }
  // match[1] is the captured digit group — guaranteed non-null when exec succeeds
  return `chefkoch-${match[1]}`;
}
