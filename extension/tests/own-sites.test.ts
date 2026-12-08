/**
 * own-sites.test.ts — pure helpers for sites a person adds themselves.
 */

import { describe, it, expect } from "vitest";
import {
  MAX_OWN_SITES,
  isBuiltInSite,
  normalizeSite,
  planSync,
  readOwnSites,
  scriptIdFor,
  sitePattern,
  withSite,
  withoutSite,
} from "../src/lib/own-sites";

describe("normalizeSite", () => {
  it.each([
    ["example.org", "https://example.org"],
    ["  www.Example.org/rezepte/42?x=1 ", "https://www.example.org"],
    ["http://kochen.example.ch:8080/a", "http://kochen.example.ch"],
    ["https://www.example.org/", "https://www.example.org"],
  ])("%s → %s", (input, expected) => {
    expect(normalizeSite(input)).toBe(expected);
  });

  it.each(["", "   ", "localhost", "ftp://example.org", "javascript:alert(1)", "https://", "not a site"])(
    "rejects %j",
    (input) => {
      expect(normalizeSite(input)).toBeUndefined();
    }
  );
});

describe("isBuiltInSite", () => {
  it("knows the manifest portals, with and without subdomain", () => {
    expect(isBuiltInSite("https://www.chefkoch.de")).toBe(true);
    expect(isBuiltInSite("https://fooby.ch")).toBe(true);
    expect(isBuiltInSite("https://migusto.migros.ch")).toBe(true);
  });

  it("does not mistake look-alike hosts", () => {
    expect(isBuiltInSite("https://notchefkoch.de")).toBe(false);
    expect(isBuiltInSite("https://www.example.org")).toBe(false);
  });
});

describe("sitePattern and scriptIdFor", () => {
  it("builds a match pattern for the whole site", () => {
    expect(sitePattern("https://www.example.org")).toBe("https://www.example.org/*");
  });

  it("gives stable ids that keep http and https apart", () => {
    expect(scriptIdFor("https://www.example.org")).toBe("dao-own-www.example.org");
    expect(scriptIdFor("http://www.example.org")).toBe("dao-own-http-www.example.org");
  });
});

describe("readOwnSites", () => {
  it("returns an empty list for missing or broken values", () => {
    expect(readOwnSites({})).toEqual([]);
    expect(readOwnSites({ ownSites: "https://example.org" })).toEqual([]);
  });

  it("normalises, drops invalid entries and duplicates", () => {
    expect(
      readOwnSites({ ownSites: ["example.org", 42, "https://example.org/x", "nope", "b.example.ch"] })
    ).toEqual(["https://example.org", "https://b.example.ch"]);
  });

  it("is bounded", () => {
    const many = Array.from({ length: MAX_OWN_SITES + 10 }, (_, i) => `site${i}.example.org`);
    expect(readOwnSites({ ownSites: many })).toHaveLength(MAX_OWN_SITES);
  });
});

describe("withSite and withoutSite", () => {
  it("adds sorted by host and never twice", () => {
    const one = withSite([], "https://zeta.example.org");
    const two = withSite(one, "https://alpha.example.org");
    expect(two).toEqual(["https://alpha.example.org", "https://zeta.example.org"]);
    expect(withSite(two, "https://alpha.example.org")).toEqual(two);
  });

  it("removes only the given site", () => {
    expect(withoutSite(["https://a.example.org", "https://b.example.org"], "https://a.example.org"))
      .toEqual(["https://b.example.org"]);
  });
});

describe("planSync", () => {
  it("registers new sites and unregisters gone ones", () => {
    const plan = planSync(
      ["https://a.example.org", "https://b.example.org"],
      ["dao-own-a.example.org", "dao-own-c.example.org"]
    );
    expect(plan.register).toEqual(["https://b.example.org"]);
    expect(plan.unregister).toEqual(["dao-own-c.example.org"]);
  });

  it("never touches scripts of other features", () => {
    const plan = planSync([], ["something-else", "dao-own-a.example.org"]);
    expect(plan.unregister).toEqual(["dao-own-a.example.org"]);
  });

  it("does nothing when everything matches", () => {
    expect(planSync(["https://a.example.org"], ["dao-own-a.example.org"]))
      .toEqual({ register: [], unregister: [] });
  });
});
