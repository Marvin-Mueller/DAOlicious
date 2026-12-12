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

/** Opens a group of the person page as its sheet (wish 49l stage 3), e.g. 'allergies', 'own', 'taste'. */
export async function openPersonSheet(page: Page, id: string): Promise<void> {
  if (await page.locator('.settings-sheet:popover-open').count() > 0) {
    await closePersonSheet(page);
  }
  await page.getByTestId(`person-row-${id}`).click();
  await expect(page.locator(`#person-${id}`)).toBeVisible();
}

/** Closes the open sheet of the person page with its ×, so the page's save button is reachable again. */
export async function closePersonSheet(page: Page): Promise<void> {
  await page.locator('.settings-sheet:popover-open .settings-sheet__close').click();
  await expect(page.locator('.settings-sheet:popover-open')).toHaveCount(0);
}

/** Saves the person page: closes an open sheet first, then taps "Speichern" under the rows. */
export async function savePerson(page: Page): Promise<void> {
  if (await page.locator('.settings-sheet:popover-open').count() > 0) {
    await closePersonSheet(page);
  }
  await page.locator('form[action="/profile/speichern"] .person-form__footer button').click();
}
