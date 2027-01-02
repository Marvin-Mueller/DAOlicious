import AxeBuilder from '@axe-core/playwright';
import type { Page } from '@playwright/test';
import { ownPerson } from './diary-person';
import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Text size per device (features/display-settings.md): a segmented control under
// Settings → Darstellung sets the dao-text cookie, <html data-text> raises the root size.
// The reflow gate opens the main pages at 320 CSS px with "Sehr gross" (150 %) and fails on
// sideways scrolling (WCAG 1.4.10); axe checks a few pages at that size too.
test.skip(({ isMobile }) => !isMobile, 'Phone only: large text is about the small screen.');

test('Settings: tapping a text size grows the page and marks the choice', async ({ page, context }) => {
  await context.clearCookies({ name: 'dao-text' });
  await page.goto('/profile');
  // In the "Darstellung" sheet.
  await page.getByTestId('look-row').click();
  const picker = page.locator('.text-size-picker');
  const rootSize = () => page.evaluate(() => parseFloat(getComputedStyle(document.documentElement).fontSize));
  const before = await rootSize();
  await expect(picker.locator('[aria-current="page"]')).toContainText('Normal');

  await picker.getByRole('link', { name: 'Gross', exact: true }).click();
  await expect(page.locator('html')).toHaveAttribute('data-text', 'large');
  await expect(picker.locator('[aria-current="page"]')).toContainText('Gross');
  expect(await rootSize()).toBeCloseTo(before * 1.25, 1);
  await expect(picker).toBeInViewport();

  await picker.getByRole('link', { name: 'Normal', exact: true }).click();
  await expect(page.locator('html')).not.toHaveAttribute('data-text', /.+/);
  expect(await rootSize()).toBeCloseTo(before, 1);
});

// Chromium has no iOS text size, so the system font and its measured size are put in place.
const setIosTextSize = (page: Page, px: number) => page.addInitScript(size => {
  const supports = CSS.supports.bind(CSS) as (...args: string[]) => boolean;
  CSS.supports = (...args: string[]) => args[1] === '-apple-system-body' || supports(...args);
  const computed = window.getComputedStyle.bind(window);
  const w = window as unknown as { iosBody: number };
  w.iosBody = size;
  window.getComputedStyle = (el: Element, pseudo?: string | null) =>
    el instanceof HTMLSpanElement && el.parentNode === document.documentElement
      ? { fontSize: `${w.iosBody}px` } as CSSStyleDeclaration
      : computed(el, pseudo);
}, px);

test('Automatic follows the iPhone text size until the person chooses one', async ({ page, context }) => {
  await setIosTextSize(page, 17);
  const html = page.locator('html');
  await page.goto('/profile');
  await expect(html).not.toHaveAttribute('data-text', /.+/);

  // Larger text set in the iOS settings, then back to the app.
  await page.evaluate(() => {
    (window as unknown as { iosBody: number }).iosBody = 21;
    document.dispatchEvent(new Event('visibilitychange'));
  });
  await expect(html).toHaveAttribute('data-text', 'large');

  // The settings have no tab bar on phones: back to a page with one.
  await page.locator('.back-link').click();
  await expect(page).not.toHaveURL(/\/profile/);

  // A page rendered without knowing the device's size (a stored one) gets it when it opens.
  await context.clearCookies({ name: 'dao-text-device' });
  await page.getByRole('navigation', { name: 'Hauptnavigation' }).getByRole('link', { name: 'Einkauf' }).click();
  await expect(page).toHaveURL(/\/shopping/);
  await expect(page.locator('h1').first()).toHaveText('Einkauf');
  await expect(html).toHaveAttribute('data-text', 'large');

  await setIosTextSize(page, 33);
  await page.goto('/profile');
  await expect(html).toHaveAttribute('data-text', 'larger');
  await page.reload(); // now the server knows it and offers "Automatisch"
  await page.getByTestId('look-row').click();
  const picker = page.locator('.text-size-picker');
  await expect(picker.locator('[aria-current="page"]')).toContainText('Automatisch');
  for (const width of [320, 390]) {
    await page.setViewportSize({ width, height: 640 });
    for (const item of await picker.getByRole('link').all()) {
      const box = (await item.boundingBox())!;
      expect(box.x + box.width, `segment at ${width} px`).toBeLessThanOrEqual(width);
    }
  }

  await picker.getByRole('link', { name: 'Normal', exact: true }).click();
  await expect(picker.locator('[aria-current="page"]')).toContainText('Normal');
  await expect(html).not.toHaveAttribute('data-text', /.+/);

  await picker.getByRole('link', { name: 'Automatisch', exact: true }).click();
  await expect(picker.locator('[aria-current="page"]')).toContainText('Automatisch');
  await expect(html).toHaveAttribute('data-text', 'larger');
});

// The market map's tiles come from OpenStreetMap, which CI cannot rely on (as in a11y.spec.ts).
const blankTile = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=', 'base64');

const reflowPages = [
  '/', '/recipes', '/shopping', '/week', '/diary', '/profile', '/import', '/help', '/roadmap',
  '/shopping/markets', '/news', '/profile/areas', '/profile/person/standard', '/eating-out', '/knowledge/dao',
  '/knowledge/course/histamine-basics', '/recipe/green-haehnchen-reis', '/recipe/yellow-kartoffelgratin',
  '/recipe/green-haehnchen-reis/cook',
];

test.describe('with "Sehr gross" at 320 px', () => {
  test.use({ viewport: { width: 320, height: 640 } });

  test.beforeEach(async ({ context, baseURL }) => {
    await context.addCookies([{ name: 'dao-text', value: 'sehr-gross', url: baseURL! }]);
    await context.route('https://tile.openstreetmap.org/**', route => route.fulfill({ status: 200, contentType: 'image/png', body: blankTile }));
  });

  for (const path of reflowPages) {
    test(`No sideways scrolling on ${path}`, async ({ page }) => {
      await page.goto(path);
      await page.waitForLoadState('networkidle');
      await expect(page.locator('html')).toHaveAttribute('data-text', 'larger');
      await expectNoHorizontalScroll(page);
    });
  }

  test('The tab bar shows icons only, each link keeps its name', async ({ page }) => {
    await page.goto('/recipes');
    const tabs = page.getByRole('navigation', { name: 'Hauptnavigation' });
    for (const name of ['Heute', 'Rezepte', 'Woche', 'Einkauf']) {
      await expect(tabs.getByRole('link', { name })).toBeVisible();
    }
    const overflow = await tabs.evaluate(el => el.scrollWidth - el.clientWidth);
    expect(overflow).toBeLessThanOrEqual(1);
  });

  test('The allergy card for somebody with a long name keeps to the page', async ({ page }, info) => {
    const { personId, post } = await ownPerson(page, `Maximiliane-Annegret ${info.project.name}`);
    try {
      await page.goto(`/eating-out?for=${personId}`);
      await expect(page.locator('.audience__pill')).toContainText('Maximiliane');
      await expectNoHorizontalScroll(page);
    } finally {
      await post('/profile/delete', { id: personId });
    }
  });

  test('The full-screen allergy card grows with the text size, headings included', async ({ page }) => {
    await page.goto('/eating-out');
    await page.locator('[data-card-full]').first().click();
    const card = page.locator('.allergy-card--full');
    await expect(card).toBeVisible();
    // 22 px at Normal, so 33 px at 150 %: it is read across a counter.
    for (const part of [card.locator('.allergy-card__list li').first(), card.locator('.allergy-card__heading').first()]) {
      await expect(part).toHaveCSS('font-size', '33px');
    }
    // The longest allergen word on the card (allergy-card.json), put in place of a line so the
    // shared demo person keeps their settings.
    await card.locator('.allergy-card__list li').first().evaluate(el => {
      el.textContent = 'Nachtschattengewächse: Tomate, Kartoffel, Peperoni, Chili, Paprikapulver';
    });
    await expectNoHorizontalScroll(page);
    for (const width of [320, 390]) {
      await page.setViewportSize({ width, height: 640 });
      expect(await card.evaluate(el => el.scrollWidth - el.clientWidth), `card at ${width} px`).toBeLessThanOrEqual(1);
    }
  });

  test('The three colour schemes are equally wide and never overlap', async ({ page }) => {
    for (const width of [320, 390]) {
      await page.setViewportSize({ width, height: 640 });
      await page.goto('/profile?sheet=darstellung');
      const items = page.locator('.scheme-picker__item');
      await expect(items.first()).toBeVisible();
      const boxes = await items.evaluateAll(all => all.map(el => {
        const { left, right, top, bottom } = el.getBoundingClientRect();
        return { left, right, top, bottom, cut: el.scrollWidth - el.clientWidth };
      }));
      expect(boxes).toHaveLength(3);
      for (const [i, box] of boxes.entries()) {
        expect(box.right - box.left, `width at ${width} px`).toBeCloseTo(boxes[0].right - boxes[0].left, 0);
        expect(box.cut, `label cut at ${width} px`).toBeLessThanOrEqual(1);
        for (const other of boxes.slice(i + 1)) {
          expect(box.right <= other.left + 0.5 || box.bottom <= other.top + 0.5, `overlap at ${width} px`).toBe(true);
        }
      }
    }
  });

  test('The name of an area never breaks inside a word', async ({ page }) => {
    for (const width of [320, 390]) {
      await page.setViewportSize({ width, height: 640 });
      await page.goto('/profile/areas');
      const names = page.locator('.areas .toggle__text');
      await expect(names.first()).toBeVisible();
      const lines = await names.evaluateAll(all => all.map(el => {
        const text = document.createRange();
        text.selectNodeContents(el);
        return { name: el.textContent, words: el.textContent!.trim().split(/\s+/).length, lines: text.getClientRects().length };
      }));
      expect(lines.length).toBeGreaterThan(3);
      expect(lines.filter(l => l.lines > l.words), `at ${width} px`).toEqual([]);
    }
  });

  test('A dependent switch is as high as its text', async ({ page }) => {
    await page.goto('/profile/person/standard?sheet=person-intolerances');
    // Its switch may be off; nothing is saved here.
    const master = page.locator('#avoidUncertain');
    await expect(page.locator('label[for="avoidUncertain"]')).toBeVisible();
    if (!await master.isChecked()) await page.locator('label[for="avoidUncertain"]').click();
    const row = page.locator('label[for="assumeFresh"]');
    await expect(row).toBeVisible();
    // Once it has folded out, the text stays inside the row.
    await expect.poll(() => row.evaluate(el => {
      const [box, text] = [el, el.querySelector('.toggle__text')!].map(e => e.getBoundingClientRect());
      return text.top >= box.top && text.bottom <= box.bottom && el.scrollHeight <= el.clientHeight + 1;
    })).toBe(true);
  });

  for (const path of ['/', '/recipes', '/profile', '/recipe/yellow-kartoffelgratin']) {
    test(`No serious a11y violation on ${path}`, async ({ page }) => {
      await page.emulateMedia({ reducedMotion: 'reduce' });
      await page.goto(path);
      await page.waitForLoadState('networkidle');
      const result = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
      const serious = result.violations.filter(v => v.impact === 'serious' || v.impact === 'critical').map(v => v.id);
      expect(serious).toEqual([]);
    });
  }
});
