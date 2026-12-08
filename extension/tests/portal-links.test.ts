// @vitest-environment jsdom
/**
 * portal-links.test.ts — same-site link collection on the Swiss portals.
 */

import { describe, it, expect, beforeEach } from "vitest";

import { cardFor, collectPortalLinks } from "../src/lib/portal-links";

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

describe("cardFor", () => {
  it("uses the closest article or list item, else the link's parent", () => {
    document.body.innerHTML = `
      <ul><li id="item"><div><a id="in-li" href="https://fooby.ch/x">x</a></div></li></ul>
      <p id="para"><a id="in-p" href="https://fooby.ch/y">y</a></p>`;

    expect(cardFor(document.getElementById("in-li") as HTMLAnchorElement).id).toBe("item");
    expect(cardFor(document.getElementById("in-p") as HTMLAnchorElement).id).toBe("para");
  });
});
