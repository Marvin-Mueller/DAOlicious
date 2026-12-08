// @vitest-environment jsdom
/**
 * recipe-page.test.ts — which pages get the traffic light (Chefkoch URL or schema.org Recipe).
 */

import { describe, it, expect, beforeEach } from "vitest";

import { hasRecipeJsonLd, isRecipePage } from "../src/lib/recipe-page";

function jsonLd(content: string): string {
  return `<script type="application/ld+json">${content}</script>`;
}

describe("hasRecipeJsonLd", () => {
  beforeEach(() => {
    document.head.innerHTML = "";
    document.body.innerHTML = "";
  });

  it("finds a plain Recipe object", () => {
    document.head.innerHTML = jsonLd('{"@type":"Recipe","name":"Suppe"}');
    expect(hasRecipeJsonLd(document)).toBe(true);
  });

  it("finds a Recipe inside @graph and with a type list", () => {
    document.head.innerHTML = jsonLd(
      '{"@context":"https://schema.org","@graph":[{"@type":"WebPage"},{"@type":["Recipe","NewsArticle"]}]}'
    );
    expect(hasRecipeJsonLd(document)).toBe(true);
  });

  it("finds a Recipe in a top-level array after another block", () => {
    document.head.innerHTML =
      jsonLd('{"@type":"Organization","name":"Portal"}') + jsonLd('[{"@type":"BreadcrumbList"},{"@type":"Recipe"}]');
    expect(hasRecipeJsonLd(document)).toBe(true);
  });

  it("ignores pages without a Recipe and broken JSON", () => {
    document.head.innerHTML = jsonLd('{"@type":"ItemList","itemListElement":[]}') + jsonLd("{not json");
    expect(hasRecipeJsonLd(document)).toBe(false);
  });

  it("accepts prefixed and full IRI types", () => {
    document.head.innerHTML = jsonLd('{"@type":"schema:Recipe"}');
    expect(hasRecipeJsonLd(document)).toBe(true);
    document.head.innerHTML = jsonLd('{"@type":"https://schema.org/Recipe"}');
    expect(hasRecipeJsonLd(document)).toBe(true);
    document.head.innerHTML = jsonLd('{"@type":"RecipeCollection"}');
    expect(hasRecipeJsonLd(document)).toBe(false);
  });

  it("ignores list pages with several recipes", () => {
    document.head.innerHTML = jsonLd('[{"@type":"Recipe","name":"A"},{"@type":"Recipe","name":"B"}]');
    expect(hasRecipeJsonLd(document)).toBe(false);
  });

  it("ignores a Recipe word in other script types", () => {
    document.body.innerHTML = '<script type="application/json">{"@type":"Recipe"}</script>';
    expect(hasRecipeJsonLd(document)).toBe(false);
  });
});

describe("isRecipePage", () => {
  beforeEach(() => {
    document.head.innerHTML = "";
  });

  it("Chefkoch recipe URL counts without JSON-LD", () => {
    expect(isRecipePage("https://www.chefkoch.de/rezepte/123/Suppe.html", document)).toBe(true);
  });

  it("Chefkoch pages other than recipes do not count, even with JSON-LD", () => {
    document.head.innerHTML = jsonLd('{"@type":"Recipe"}');
    expect(isRecipePage("https://www.chefkoch.de/magazin/artikel/1/", document)).toBe(false);
  });

  it("portal with a Chefkoch-like /rezepte/<n>/ path still needs JSON-LD", () => {
    expect(isRecipePage("https://fooby.ch/de/rezepte/21359/risotto", document)).toBe(false);
    document.head.innerHTML = jsonLd('{"@type":"Recipe"}');
    expect(isRecipePage("https://fooby.ch/de/rezepte/21359/risotto", document)).toBe(true);
  });

  it("portal page counts only with a schema.org Recipe", () => {
    expect(isRecipePage("https://www.swissmilk.ch/de/rezepte-kochideen/", document)).toBe(false);
    document.head.innerHTML = jsonLd('{"@type":"Recipe"}');
    expect(isRecipePage("https://www.swissmilk.ch/de/rezepte-kochideen/rezepte/X1/suppe/", document)).toBe(true);
  });
});
