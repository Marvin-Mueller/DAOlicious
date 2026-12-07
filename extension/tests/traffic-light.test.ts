// @vitest-environment jsdom
/**
 * traffic-light.test.ts — unit tests for lib/traffic-light.ts (jsdom via vitest)
 *
 * TDD: tests first (red), then the implementation. Labels are German UI text.
 */

import { describe, it, expect, beforeEach } from "vitest";
import {
  createTrafficLightBadge,
  createSpinnerBadge,
  createErrorBadge,
} from "../src/lib/traffic-light";
import type { Verdict } from "../src/lib/messages";

// ---------------------------------------------------------------------------
// createTrafficLightBadge
// ---------------------------------------------------------------------------

describe("createTrafficLightBadge", () => {
  it.each<[Verdict, string, string]>([
    ["Green", "dao-badge--green", "Grün"],
    ["Yellow", "dao-badge--yellow", "Gelb"],
    ["Red", "dao-badge--red", "Rot"],
  ])("verdict %s → right class '%s' and label '%s' in the tooltip", (verdict, expectedClass, expectedLabel) => {
    const el = createTrafficLightBadge(verdict);
    expect(el.classList.contains("dao-badge")).toBe(true);
    expect(el.classList.contains(expectedClass)).toBe(true);
    // The label is in the tooltip (title), not visible text.
    expect(el.title).toContain(expectedLabel);
  });

  it("without flagSummary → tooltip is the label only", () => {
    const el = createTrafficLightBadge("Green");
    expect(el.title).toBe("Grün");
  });

  it("empty flagSummary → tooltip is the label only", () => {
    const el = createTrafficLightBadge("Yellow", { flagSummary: [] });
    expect(el.title).toBe("Gelb");
  });

  it("flagSummary in the tooltip after the label", () => {
    const el = createTrafficLightBadge("Yellow", {
      flagSummary: ["Tomate (Histamin)", "Sahne (Laktose)"],
    });
    expect(el.title).toBe("Gelb – Tomate (Histamin), Sahne (Laktose)");
  });

  it("flagSummary with one entry", () => {
    const el = createTrafficLightBadge("Red", {
      flagSummary: ["Tomate (Histamin)"],
    });
    expect(el.title).toBe("Rot – Tomate (Histamin)");
  });

  it("is an HTMLElement (no text, no undefined)", () => {
    const el = createTrafficLightBadge("Green");
    expect(el).toBeInstanceOf(HTMLElement);
  });

  it("contains logo and traffic light dot", () => {
    const el = createTrafficLightBadge("Red");
    expect(el.querySelector(".dao-badge__logo")).toBeTruthy();
    expect(el.querySelector(".dao-badge__dot")).toBeTruthy();
  });

  it("without detailUrl → not clickable (span)", () => {
    const el = createTrafficLightBadge("Green");
    expect(el.tagName).toBe("SPAN");
  });

  it("with detailUrl → clickable link (a) in a new tab", () => {
    const el = createTrafficLightBadge("Red", {
      detailUrl: "https://localhost:7061/recipe/chefkoch-123",
    });
    expect(el.tagName).toBe("A");
    expect((el as HTMLAnchorElement).href).toBe("https://localhost:7061/recipe/chefkoch-123");
    expect((el as HTMLAnchorElement).target).toBe("_blank");
  });

  it("badge has a data-dao-verdict attribute with the verdict value", () => {
    const el = createTrafficLightBadge("Red");
    expect(el.getAttribute("data-dao-verdict")).toBe("Red");
  });
});

// ---------------------------------------------------------------------------
// createSpinnerBadge
// ---------------------------------------------------------------------------

describe("createSpinnerBadge", () => {
  it("returns an HTMLElement", () => {
    const el = createSpinnerBadge();
    expect(el).toBeInstanceOf(HTMLElement);
  });

  it("has the class dao-spinner", () => {
    const el = createSpinnerBadge();
    expect(el.classList.contains("dao-spinner")).toBe(true);
  });

  it("has an aria-label for accessibility", () => {
    const el = createSpinnerBadge();
    expect(el.getAttribute("aria-label")).toBeTruthy();
  });
});

// ---------------------------------------------------------------------------
// createErrorBadge
// ---------------------------------------------------------------------------

describe("createErrorBadge", () => {
  it("returns an HTMLElement", () => {
    const el = createErrorBadge("Backend unreachable");
    expect(el).toBeInstanceOf(HTMLElement);
  });

  it("has the class dao-error-badge", () => {
    const el = createErrorBadge("Error");
    expect(el.classList.contains("dao-error-badge")).toBe(true);
  });

  it("shows '?' as the label", () => {
    const el = createErrorBadge("Error");
    expect(el.textContent).toContain("?");
  });

  it("shows the given error message as the tooltip (title)", () => {
    const el = createErrorBadge("Backend unreachable");
    expect(el.title).toBe("Backend unreachable");
  });

  it("an empty error message leaves the title empty", () => {
    const el = createErrorBadge("");
    expect(el.title).toBe("");
  });
});
