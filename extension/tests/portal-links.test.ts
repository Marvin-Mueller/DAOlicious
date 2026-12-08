// @vitest-environment jsdom
/**
 * portal-links.test.ts — same-site link collection on the Swiss portals.
 */

import { describe, it, expect, beforeEach } from "vitest";

import { badgeSpotFor, collectPortalLinks } from "../src/lib/portal-links";

const PAGE = "https://fooby.ch/de/rezepte.html";

describe("collectPortalLinks", () => {
  beforeEach(() => {
    document.body.innerHTML = "";
  });

  it("collects same-site links once each, without fragments, in document order", () => {
    document.body.innerHTML = `
      <article><a href="https://fooby.ch/de/rezepte/1/risotto#zubereitung"><img alt=""></a>
        <a href="https://fooby.ch/de/rezepte/1/risotto">Risotto</a></article>
      <article><a href="https://www.fooby.ch/de/rezepte/2/gratin">Gratin</a></article>`;

    const urls = collectPortalLinks(document, PAGE, 100).map((l) => l.url);

    expect(urls).toEqual([
      "https://fooby.ch/de/rezepte/1/risotto",
      "https://www.fooby.ch/de/rezepte/2/gratin",
    ]);
  });

  it("skips other sites, the home page, the page itself and non-http links", () => {
    document.body.innerHTML = `
      <a href="https://example.com/rezept/1">other site</a>
      <a href="https://fooby.ch/">home</a>
      <a href="${PAGE}#top">this page</a>
      <a href="mailto:hallo@fooby.ch">mail</a>
      <a href="javascript:void(0)">script</a>`;

    expect(collectPortalLinks(document, PAGE, 100)).toEqual([]);
  });

  it("keeps links in a card's own header or footer", () => {
    document.body.innerHTML = `
      <article><header><h3><a href="https://fooby.ch/de/rezepte/4/pasta">Pasta</a></h3></header></article>
      <ul><li><footer><a href="https://fooby.ch/de/rezepte/5/salat">Salat</a></footer></li></ul>`;

    const urls = collectPortalLinks(document, PAGE, 100).map((l) => l.url);

    expect(urls).toEqual(["https://fooby.ch/de/rezepte/4/pasta", "https://fooby.ch/de/rezepte/5/salat"]);
  });

  it("puts links of the page's content before sidebar links when the cap is reached", () => {
    document.body.innerHTML = `
      <aside><a href="https://fooby.ch/de/tag/herbst">Herbst</a></aside>
      <main><article><a href="https://fooby.ch/de/rezepte/6/kuerbis">Kürbis</a></article></main>`;

    const urls = collectPortalLinks(document, PAGE, 1).map((l) => l.url);

    expect(urls).toEqual(["https://fooby.ch/de/rezepte/6/kuerbis"]);
  });

  it("skips navigation, header, footer and own badges", () => {
    document.body.innerHTML = `
      <header><a href="https://fooby.ch/de/a">a</a></header>
      <nav><a href="https://fooby.ch/de/b">b</a></nav>
      <div role="navigation"><a href="https://fooby.ch/de/c">c</a></div>
      <footer><a href="https://fooby.ch/de/d">d</a></footer>
      <a class="dao-badge" href="https://fooby.ch/de/e">badge</a>
      <main><a href="https://fooby.ch/de/rezepte/3/suppe">Suppe</a></main>`;

    const urls = collectPortalLinks(document, PAGE, 100).map((l) => l.url);

    expect(urls).toEqual(["https://fooby.ch/de/rezepte/3/suppe"]);
  });

  it("stops at the maximum", () => {
    document.body.innerHTML = Array.from(
      { length: 5 },
      (_, i) => `<a href="https://fooby.ch/de/rezepte/${i}/x">${i}</a>`
    ).join("");

    expect(collectPortalLinks(document, PAGE, 3)).toHaveLength(3);
  });

  it("returns nothing for a page address that is no http(s) URL", () => {
    document.body.innerHTML = `<a href="https://fooby.ch/de/rezepte/1/x">x</a>`;

    expect(collectPortalLinks(document, "about:blank", 100)).toEqual([]);
  });
});

describe("badgeSpotFor", () => {
  it("uses the closest article or list item, else the link's parent, when it holds one recipe", () => {
    document.body.innerHTML = `
      <ul><li id="item"><div><a href="https://fooby.ch/x"><img alt=""></a><a id="in-li" href="https://fooby.ch/x#z">x</a></div></li></ul>
      <p id="para"><a id="in-p" href="https://fooby.ch/y">y</a></p>`;

    expect(badgeSpotFor(document.getElementById("in-li") as HTMLAnchorElement)).toEqual({
      element: document.getElementById("item"),
      mode: "append",
    });
    expect(badgeSpotFor(document.getElementById("in-p") as HTMLAnchorElement).element.id).toBe("para");
  });

  it("goes right after the link when the container holds another recipe", () => {
    document.body.innerHTML = `
      <article><a id="a" href="https://fooby.ch/a">a</a> <a id="b" href="https://fooby.ch/b">b</a></article>`;
    const a = document.getElementById("a") as HTMLAnchorElement;

    expect(badgeSpotFor(a)).toEqual({ element: a, mode: "after" });
  });
});
