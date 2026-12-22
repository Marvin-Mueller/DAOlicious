import { test, expect } from './fixtures';
import { ownPerson } from './diary-person';

type Page = import('@playwright/test').Page;

// Redesign R7 (docs/plans/redesign.md): the knob of a segmented control glides to the chosen
// item (js/seg-knob.js), and a "⋯" opens a small glass menu that grows out of its button
// (js/more-menu.js) instead of a sheet from below.

const box = (page: Page, selector: string) => page.locator(selector).first().evaluate(el => {
  const r = el.getBoundingClientRect();
  return { x: Math.round(r.x), y: Math.round(r.y), w: Math.round(r.width), h: Math.round(r.height) };
});

test('Segments: the knob stands under the chosen item and follows a new choice', async ({ page }) => {
  await page.goto('/eating-out');
  const knob = '.eat__tabs > .segmented__knob';
  const current = '.eat__tabs [aria-current="page"]';
  await expect(page.locator(knob)).toHaveCount(1);
  await expect.poll(async () => JSON.stringify(await box(page, knob)) === JSON.stringify(await box(page, current))).toBe(true);

  await page.locator('.eat__tabs a[href="/eating-out/menu"]').click();
  await expect(page).toHaveURL(/\/eating-out\/menu$/);
  await expect(page.locator('.eat__tabs a[href="/eating-out/menu"]')).toHaveAttribute('aria-current', 'page');
  await expect(page.locator(knob)).toHaveCount(1);
  await expect.poll(async () => JSON.stringify(await box(page, knob)) === JSON.stringify(await box(page, current))).toBe(true);
  await expect(page.locator(knob)).toHaveAttribute('aria-hidden', 'true');
});

test('Menus: "⋯" opens a menu next to its button, on screen, and Escape closes it', async ({ page }, testInfo) => {
  const { personId, post } = await ownPerson(page, `Menü ${testInfo.project.name} ${testInfo.repeatEachIndex}`);
  try {
    await post('/diary/meal', { personId, what: 'Reis' });
    await page.goto(`/diary?person=${personId}`);
    const button = page.locator('.diary-item__more').first();
    await button.click();
    const menu = page.locator('.more-menu:popover-open');
    await expect(menu).toBeVisible();
    await expect(menu.getByRole('button', { name: /Reis/ })).toBeVisible();
    await expect.poll(() => menu.evaluate(el => getComputedStyle(el).transform)).toBe('none');

    const b = (await button.boundingBox())!;
    const m = (await menu.boundingBox())!;
    const viewport = page.viewportSize()!;
    // Right edges line up and the menu starts just below (or ends just above) the button.
    expect(Math.abs(m.x + m.width - (b.x + b.width))).toBeLessThan(2);
    expect(Math.min(Math.abs(m.y - (b.y + b.height)), Math.abs(m.y + m.height - b.y))).toBeLessThan(16);
    expect(m.x).toBeGreaterThanOrEqual(0);
    expect(m.y + m.height).toBeLessThanOrEqual(viewport.height);
    // Its rows are full tap targets.
    for (const row of await menu.locator('.more-row:visible').all()) {
      expect((await row.boundingBox())!.height).toBeGreaterThanOrEqual(44);
    }

    await page.keyboard.press('Escape');
    await expect(page.locator('.more-menu:popover-open')).toHaveCount(0);
    await expect(button).toBeFocused();
  } finally {
    await post('/profile/delete', { id: personId });
  }
});
