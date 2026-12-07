/**
 * Tests for extractRecipeId — must mirror the Python scrape_web.recipe_id_for_url rule exactly.
 *
 * Python reference (import_recipes.py):
 *   match = re.search(r"/rezepte/(\d+)/", url)
 *   return f"chefkoch-{match.group(1)}"
 *
 * These tests run BEFORE the implementation (TDD: red -> green).
 */

import { describe, it, expect } from "vitest";
import { extractRecipeId } from "../src/lib/chefkoch-id";

describe("extractRecipeId", () => {
  // --- Valid URLs (parity with Python examples) ---

  it("extracts the recipe ID from a canonical Chefkoch detail URL", () => {
    expect(
      extractRecipeId(
        "https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html"
      )
    ).toBe("chefkoch-4432551781096876");
  });

  it("works with the example ID from the plan (4432551781096876)", () => {
    const url =
      "https://www.chefkoch.de/rezepte/4432551781096876/foo.html";
    expect(extractRecipeId(url)).toBe("chefkoch-4432551781096876");
  });

  it("works with a short numeric ID", () => {
    expect(
      extractRecipeId("https://www.chefkoch.de/rezepte/123/Einfaches-Rezept.html")
    ).toBe("chefkoch-123");
  });

  it("works with a trailing slash after digits", () => {
    expect(
      extractRecipeId("https://www.chefkoch.de/rezepte/987654321/titel/")
    ).toBe("chefkoch-987654321");
  });

  it("matches anywhere in the path (Python uses re.search, not re.match)", () => {
    // re.search finds the pattern anywhere — our TS function must behave the same
    expect(
      extractRecipeId("http://example.com/rezepte/111222/foo")
    ).toBe("chefkoch-111222");
  });

  it("returns the ID embedded in a longer path", () => {
    expect(
      extractRecipeId(
        "https://www.chefkoch.de/rezepte/1234567890123456/Pasta-al-Limone.html?utm=test"
      )
    ).toBe("chefkoch-1234567890123456");
  });

  // --- Invalid URLs → null ---

  it("returns null when there is no /rezepte/<digits>/ segment", () => {
    expect(extractRecipeId("https://www.chefkoch.de/")).toBeNull();
  });

  it("returns null for a category page URL", () => {
    expect(
      extractRecipeId("https://www.chefkoch.de/rezepte/kategorien/")
    ).toBeNull();
  });

  it("returns null when /rezepte/ is present but digits are missing", () => {
    // Path has /rezepte/ but no digit segment followed by /
    expect(
      extractRecipeId("https://www.chefkoch.de/rezepte/abc/foo.html")
    ).toBeNull();
  });

  it("returns null for an empty string", () => {
    expect(extractRecipeId("")).toBeNull();
  });

  it("returns null for a completely unrelated URL", () => {
    expect(extractRecipeId("https://example.com/some/path")).toBeNull();
  });

  it("returns null for a search/result page URL", () => {
    expect(
      extractRecipeId("https://www.chefkoch.de/rs/s0/pasta/Rezepte.html")
    ).toBeNull();
  });

  it("requires digits between the slashes — letters alone do not match", () => {
    expect(
      extractRecipeId("https://www.chefkoch.de/rezepte/abc123/foo/")
    ).toBeNull();
  });
});
