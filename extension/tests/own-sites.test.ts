/**
 * own-sites.test.ts — pure helpers for sites a person adds themselves.
 */

import { describe, it, expect } from "vitest";
import {
  BUILT_IN_HOSTS,
  MAX_OWN_SITES,
  coversHost,
  isListFull,
  sameSite,
  isBuiltInSite,
  normalizeSite,
  planSync,
  readOwnSites,
  scriptIdFor,
  sitePattern,
  withSite,
  withoutSite,
} from "../src/lib/own-sites";
import manifest from "../manifest.json";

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
  it("knows the manifest portals, typed with or without www", () => {
    expect(isBuiltInSite("https://www.chefkoch.de")).toBe(true);
    expect(isBuiltInSite("https://chefkoch.de")).toBe(true);
    expect(isBuiltInSite("https://fooby.ch")).toBe(true);
    expect(isBuiltInSite("https://migusto.migros.ch")).toBe(true);
  });

  it("counts a wider site that covers a portal as built in (no double script)", () => {
    expect(isBuiltInSite("https://migros.ch")).toBe(true);
  });

  it("does not mistake look-alike hosts", () => {
    expect(isBuiltInSite("https://notchefkoch.de")).toBe(false);
    expect(isBuiltInSite("https://www.example.org")).toBe(false);
    expect(isBuiltInSite("https://shop.fooby.ch.example.org")).toBe(false);
  });

  it("lists exactly the hosts of the manifest's detail scripts", () => {
    const hosts = manifest.content_scripts
      .filter((script) => script.js.includes("content-detail.js"))
      .flatMap((script) => script.matches)
      .map((pattern) => /^[^:]+:\/\/([^/]+)\//.exec(pattern)![1]);
    expect([...new Set(hosts)].sort()).toEqual([...BUILT_IN_HOSTS].sort());
  });
});

describe("sitePattern and scriptIdFor", () => {
  it("covers the domain and its subdomains, typed with or without www", () => {
    expect(sitePattern("https://example.org")).toBe("https://*.example.org/*");
    expect(sitePattern("https://www.example.org")).toBe("https://*.example.org/*");
    expect(sitePattern("https://kochen.example.ch")).toBe("https://*.kochen.example.ch/*");
  });

  it("lets a bare domain reach its www. host", () => {
    expect(coversHost("https://example.org", "www.example.org")).toBe(true);
    expect(coversHost("https://example.org", "example.org")).toBe(true);
    expect(coversHost("https://example.org", "notexample.org")).toBe(false);
  });

  it("gives stable ids that keep http and https apart", () => {
    expect(scriptIdFor("https://www.example.org")).toBe("dao-own-example.org");
    expect(scriptIdFor("https://example.org")).toBe("dao-own-example.org");
    expect(scriptIdFor("http://www.example.org")).toBe("dao-own-http-example.org");
  });

  it("treats www and bare domain as the same site", () => {
    expect(sameSite("https://example.org", "https://www.example.org")).toBe(true);
    expect(sameSite("http://example.org", "https://example.org")).toBe(false);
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

  it("keeps only one of www and bare domain", () => {
    expect(readOwnSites({ ownSites: ["example.org", "www.example.org"] })).toEqual(["https://example.org"]);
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
    expect(withSite(["https://example.org"], "https://www.example.org")).toEqual(["https://example.org"]);
  });

  it("knows when the list is full", () => {
    const full = Array.from({ length: MAX_OWN_SITES }, (_, i) => `https://site${i}.example.org`);
    expect(isListFull(full, "https://new.example.ch")).toBe(true);
    expect(isListFull(full, "https://site3.example.org")).toBe(false);
    expect(isListFull([], "https://new.example.ch")).toBe(false);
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
