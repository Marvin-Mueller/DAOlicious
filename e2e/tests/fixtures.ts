import { test as base, expect, type Page } from '@playwright/test';

// Every test fails on console errors, uncaught exceptions and horizontal scrolling,
// the three things a user notices first on the phone.
export const test = base.extend<{ page: Page }>({
  page: async ({ page }, use) => {
    const errors: string[] = [];
    page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
    page.on('pageerror', e => errors.push(e.message));
    await use(page);
    expect(errors, 'Konsolenfehler').toEqual([]);
  },
});

export async function expectNoHorizontalScroll(page: Page): Promise<void> {
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
  expect(overflow, 'seitliches Scrollen').toBeLessThanOrEqual(1);
}

export { expect };
