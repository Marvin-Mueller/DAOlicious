import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';
import type { Page } from '@playwright/test';

// The printer button on the shopping list and the week plan: tapping it opens the print
// dialog (stubbed here), and the print view keeps the lines but drops every control.
// Both lists are shared server state, so only the phone run taps through it.

async function stubPrint(page: Page): Promise<void> {
  await page.evaluate(() => {
    const w = window as unknown as { printed: number; print: () => void };
    w.printed = 0;
    w.print = () => { w.printed++; };
  });
}

const printed = (page: Page) => page.evaluate(() => (window as unknown as { printed: number }).printed);

test('Shopping list: print button opens the dialog, paper shows only the lines', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-plan', 'shared shopping list, phone run only');

  await page.goto('/shopping');
  const own = `Druck-Test ${Date.now()}`;
  await page.locator('#shop-add-name').fill(own);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());

  // Print is a row of the list's "⋯"; it closes the sheet before the dialog opens.
  await page.locator('[aria-haspopup][popovertarget="shop-more"]').click();
  const print = page.getByRole('button', { name: 'Drucken oder als PDF' });
  await expect(print).toBeVisible();
  await expectNoHorizontalScroll(page);
  await stubPrint(page);
  await print.click();
  expect(await printed(page)).toBe(1);
  await expect(page.locator('#shop-more')).not.toBeVisible();

  await page.emulateMedia({ media: 'print' });
  const line = page.locator('.shop-item', { hasText: own });
  await expect(line).toBeVisible();
  await expect(page.locator('#shop-add-name')).toBeHidden();
  await expect(page.locator('[aria-haspopup][popovertarget="shop-more"]')).toBeHidden();
  await page.emulateMedia({ media: 'screen' });

  // Tidy up: tick the line off and clear the ticked lines.
  await afterPost(page, () => line.click());
  await page.locator('.shop-done__summary').click();
  await afterPost(page, () => page.locator('form[action="/shopping/remove-done"] button').click());
  await expect(page.locator('.shop-item', { hasText: own })).toHaveCount(0);
});

test('Week plan: print button opens the dialog, paper shows the meals without controls', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-plan', 'shared week plan, phone run only');

  await page.goto('/recipe/yellow-kartoffelgratin');
  await page.locator('.section-dock [data-tour="plan"]').click();
  await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());
  await page.locator('.notice a[href^="/week"]').first().click();
  await expect(page).toHaveURL(/\/week/);

  const meal = page.locator('.plan-meal').filter({ has: page.locator('a[href="/recipe/yellow-kartoffelgratin"]') }).first();
  await expect(meal).toBeVisible();
  const print = page.getByRole('button', { name: 'Drucken oder als PDF' });
  await expect(print).toBeVisible();
  await expectNoHorizontalScroll(page);
  await stubPrint(page);
  await print.click();
  expect(await printed(page)).toBe(1);

  await page.emulateMedia({ media: 'print' });
  await expect(meal.locator('.plan-meal__title')).toBeVisible();
  // No controls on paper: neither the meal's forms nor its buttons (meal prep, cook fresh, remove).
  for (const control of await meal.locator('form, button').all()) await expect(control).toBeHidden();
  await expect(meal.locator('[data-plan-move]')).toBeHidden();
  await expect(print).toBeHidden();
  // Nor those of the week and its days: only the dates stay on the subtitle line.
  await expect(page.locator('.plan-week-nav')).toBeVisible();
  for (const control of await page.locator('.plan-week-nav a, .plan-strip a, .plan-day__plus').all()) await expect(control).toBeHidden();
  await page.emulateMedia({ media: 'screen' });

  // Tidy up: remove the dish again.
  await afterPost(page, () => meal.locator('form[action="/week/remove"] button').click());
});

test.describe('live', () => {
  test.use({ live: true });

  // Safari on the iPhone holds window.print() back while a request is still open, and the
  // shopping list's live stream never ends: the dialog only came up after leaving the page.
  test('Shopping list: printing lets go of the live stream first, and picks it up again after', async ({ page }) => {
    await page.addInitScript(() => {
      const Real = window.EventSource;
      const open: EventSource[] = [];
      (window as unknown as { liveOpen: () => number }).liveOpen = () =>
        open.filter(s => s.readyState !== Real.CLOSED).length;
      window.EventSource = class extends Real {
        constructor(url: string | URL, init?: EventSourceInit) { super(url, init); open.push(this); }
      } as typeof EventSource;
    });
    const liveOpen = () => page.evaluate(() => (window as unknown as { liveOpen: () => number }).liveOpen());

    await page.goto('/shopping');
    // Only a list with something on it can be printed.
    await page.locator('#shop-add-name').fill(`Kerzen ${Date.now()}`);
    await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
    await expect.poll(liveOpen).toBe(1);

    await page.evaluate(() => {
      const w = window as unknown as { openAtPrint: number; liveOpen: () => number; print: () => void };
      w.openAtPrint = -1;
      w.print = () => { w.openAtPrint = w.liveOpen(); };
    });
    await page.locator('[aria-haspopup][popovertarget="shop-more"]').click();
    await page.getByRole('button', { name: 'Drucken oder als PDF' }).click();
    expect(await page.evaluate(() => (window as unknown as { openAtPrint: number }).openAtPrint)).toBe(0);

    // The dialog is done: the list follows other people's changes again.
    await page.evaluate(() => window.dispatchEvent(new Event('afterprint')));
    await expect.poll(liveOpen).toBe(1);
  });
});
