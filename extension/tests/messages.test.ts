/**
 * Tests for lib/messages.ts — discriminated-union Message contracts + type guards.
 *
 * These are the shared contracts for T4 (background worker) and T5 (content scripts).
 * Tests run BEFORE the implementation (TDD: red -> green).
 */

import { describe, it, expect } from "vitest";
import {
  isVerdictRequest,
  isBatchRequest,
  isVerdictOkResponse,
  isBatchOkResponse,
  isErrorResponse,
} from "../src/lib/messages";
import type {
  VerdictRequest,
  BatchRequest,
  VerdictOkResponse,
  BatchOkResponse,
  ErrorResponse,
} from "../src/lib/messages";

// ---------------------------------------------------------------------------
// Request guards
// ---------------------------------------------------------------------------

describe("isVerdictRequest", () => {
  it("accepts a well-formed verdict request", () => {
    const msg: VerdictRequest = {
      type: "verdict",
      url: "https://www.chefkoch.de/rezepte/123/foo.html",
    };
    expect(isVerdictRequest(msg)).toBe(true);
  });

  it("rejects a batch request", () => {
    const msg: BatchRequest = { type: "batch", ids: ["chefkoch-123"] };
    expect(isVerdictRequest(msg)).toBe(false);
  });

  it("rejects a plain object without type", () => {
    expect(isVerdictRequest({ url: "https://example.com" })).toBe(false);
  });

  it("rejects null", () => {
    expect(isVerdictRequest(null)).toBe(false);
  });

  it("rejects undefined", () => {
    expect(isVerdictRequest(undefined)).toBe(false);
  });

  it("rejects an object with wrong type value", () => {
    expect(isVerdictRequest({ type: "batch", url: "https://example.com" })).toBe(false);
  });

  it("requires a url field", () => {
    expect(isVerdictRequest({ type: "verdict" })).toBe(false);
  });
});

describe("isBatchRequest", () => {
  it("accepts a well-formed batch request", () => {
    const msg: BatchRequest = { type: "batch", ids: ["chefkoch-123", "chefkoch-456"] };
    expect(isBatchRequest(msg)).toBe(true);
  });

  it("accepts an empty ids array", () => {
    const msg: BatchRequest = { type: "batch", ids: [] };
    expect(isBatchRequest(msg)).toBe(true);
  });

  it("rejects a verdict request", () => {
    const msg: VerdictRequest = { type: "verdict", url: "https://example.com" };
    expect(isBatchRequest(msg)).toBe(false);
  });

  it("rejects when ids is missing", () => {
    expect(isBatchRequest({ type: "batch" })).toBe(false);
  });

  it("rejects null", () => {
    expect(isBatchRequest(null)).toBe(false);
  });

  it("rejects when ids is not an array", () => {
    expect(isBatchRequest({ type: "batch", ids: "chefkoch-123" })).toBe(false);
  });
});

// ---------------------------------------------------------------------------
// Response guards
// ---------------------------------------------------------------------------

describe("isVerdictOkResponse", () => {
  it("accepts a valid verdict-ok response", () => {
    const resp: VerdictOkResponse = {
      ok: true,
      id: "chefkoch-4432551781096876",
      verdict: "Yellow",
      known: true,
      imported: false,
      flagSummary: ["Tomate (Histamin)", "Sahne (Laktose)"],
    };
    expect(isVerdictOkResponse(resp)).toBe(true);
  });

  it("accepts a fresh-import response (imported: true, empty flagSummary)", () => {
    const resp: VerdictOkResponse = {
      ok: true,
      id: "chefkoch-123",
      verdict: "Green",
      known: true,
      imported: true,
      flagSummary: [],
    };
    expect(isVerdictOkResponse(resp)).toBe(true);
  });

  it("accepts all three Verdict values", () => {
    const verdicts = ["Green", "Yellow", "Red"] as const;
    for (const verdict of verdicts) {
      const resp: VerdictOkResponse = {
        ok: true,
        id: "chefkoch-1",
        verdict,
        known: true,
        imported: false,
        flagSummary: [],
      };
      expect(isVerdictOkResponse(resp)).toBe(true);
    }
  });

  it("rejects when ok is false", () => {
    expect(
      isVerdictOkResponse({ ok: false, error: "import_failed" })
    ).toBe(false);
  });

  it("rejects when verdict field is missing", () => {
    expect(
      isVerdictOkResponse({ ok: true, id: "chefkoch-1", known: true, imported: false, flagSummary: [] })
    ).toBe(false);
  });

  it("rejects an invalid verdict string", () => {
    expect(
      isVerdictOkResponse({ ok: true, id: "chefkoch-1", verdict: "Purple", known: true, imported: false, flagSummary: [] })
    ).toBe(false);
  });

  it("rejects null", () => {
    expect(isVerdictOkResponse(null)).toBe(false);
  });
});

describe("isBatchOkResponse", () => {
  it("accepts a well-formed batch-ok response", () => {
    const resp: BatchOkResponse = {
      ok: true,
      verdicts: { "chefkoch-123": "Green", "chefkoch-789": "Red" },
    };
    expect(isBatchOkResponse(resp)).toBe(true);
  });

  it("accepts an empty verdicts map (all IDs unknown)", () => {
    const resp: BatchOkResponse = { ok: true, verdicts: {} };
    expect(isBatchOkResponse(resp)).toBe(true);
  });

  it("rejects when ok is false", () => {
    expect(isBatchOkResponse({ ok: false, error: "unauthorized" })).toBe(false);
  });

  it("rejects when verdicts is missing", () => {
    expect(isBatchOkResponse({ ok: true })).toBe(false);
  });

  it("rejects when verdicts is not an object", () => {
    expect(isBatchOkResponse({ ok: true, verdicts: "bad" })).toBe(false);
  });

  it("rejects null", () => {
    expect(isBatchOkResponse(null)).toBe(false);
  });
});

describe("isErrorResponse", () => {
  it("accepts all valid error codes", () => {
    const codes = [
      "invalid_url",
      "import_failed",
      "import_inconsistent",
      "unauthorized",
      "backend_unreachable",
      "bad_request",
      "unknown",
    ] as const;
    for (const error of codes) {
      const resp: ErrorResponse = { ok: false, error };
      expect(isErrorResponse(resp)).toBe(true);
    }
  });

  it("rejects when ok is true", () => {
    expect(isErrorResponse({ ok: true, error: "import_failed" })).toBe(false);
  });

  it("rejects when error is missing", () => {
    expect(isErrorResponse({ ok: false })).toBe(false);
  });

  it("rejects an unknown error code", () => {
    // Only defined error codes are accepted
    expect(isErrorResponse({ ok: false, error: "unknown_error" })).toBe(false);
  });

  it("rejects null", () => {
    expect(isErrorResponse(null)).toBe(false);
  });
});
