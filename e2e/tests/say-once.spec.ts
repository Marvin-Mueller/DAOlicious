import { test, expect } from './fixtures';
import { blankMapTiles } from './map-tiles';

// The two kinds of repetition a machine can tell for sure (skill ui-design, "At a glance, without
// duplication"): a value that repeats its own label, and the same text twice side by side. Closed
// sheets and folds count too. Everything else needs a look at the pictures of check-ui/repeats.cjs.
test.skip(({ isMobile }) => !isMobile, 'Phone only: the texts are the same on every width.');

const pages = ['/', '/recipes', '/recipe/yellow-kartoffelgratin', '/recipe/red-shakshuka', '/recipe/yellow-kartoffelgratin/cook', '/week',
  '/shopping', '/shopping/pantry', '/shopping/markets', '/eating-out', '/eating-out/menu', '/diary', '/diary/report', '/profile',
  '/profile/areas', '/profile/person/standard', '/design'];

for (const path of pages) {
  test(`Nothing is said twice in a row on ${path}`, async ({ page }) => {
    await blankMapTiles(page);
    await page.goto(path);
    const repeated = await page.evaluate(() => {
      const textOf = (el: Element | null) => {
        const copy = el?.cloneNode(true) as Element | undefined;
        copy?.querySelectorAll('.visually-hidden, [aria-hidden="true"], script, style').forEach(hidden => hidden.remove());
        return copy?.textContent?.replace(/\s+/g, ' ').trim().toLowerCase() ?? '';
      };
      const forEyes = (el: Element) => !el.closest('.visually-hidden, [aria-hidden="true"], script, style, option, .print-only');
      const words = (text: string) => text.split(/[^\p{L}]+/u);
      const found: string[] = [];
      for (const label of document.querySelectorAll('dt')) {
        const value = textOf(label.nextElementSibling);
        if (forEyes(label) && textOf(label).length > 3 && words(value).includes(textOf(label))) found.push(`${textOf(label)}: ${value}`);
      }
      for (const el of document.querySelectorAll('main span, main p, main strong, main h2, main h3, main small')) {
        const next = el.nextElementSibling;
        const text = textOf(el);
        if (next && forEyes(el) && forEyes(next) && /\p{L}{3}/u.test(text) && text === textOf(next)) found.push(`${text} | ${textOf(next)}`);
      }
      return found;
    });
    expect(repeated).toEqual([]);
  });
}
