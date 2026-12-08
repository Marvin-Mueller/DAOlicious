import { test as base, expect, type Page } from '@playwright/test';

// Every test fails on console errors, uncaught exceptions and horizontal scrolling,
// the three things a user notices first on the phone.
export const test = base.extend<{ page: Page }>({
  page: async ({ page }, use) => {
    const errors: string[] = [];
    // With the URL: "Failed to load resource" alone does not say which one.
    page.on('console', m => { if (m.type() === 'error') errors.push(`${m.text()} (${m.location().url})`); });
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

/** Runs a form post of the app and waits until Blazor's enhanced navigation has patched the page. */
export async function afterPost(page: Page, action: () => Promise<void>): Promise<void> {
  const done = page.evaluate(() => new Promise<void>(resolve => {
    (window as unknown as { Blazor: { addEventListener: (e: string, f: () => void) => void } })
      .Blazor.addEventListener('enhancedload', () => resolve());
  }));
  await action();
  await done;
}
