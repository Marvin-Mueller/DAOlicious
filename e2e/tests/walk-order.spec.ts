import { test, expect, expectNoHorizontalScroll } from './fixtures';
import type { Page } from '@playwright/test';

// "Our walking order" at the chosen market (scripts/e2e.sh seeds one made-up favourite):
// moving a department in the sheet keeps the sheet open, moves the row and reorders the list.
// The trip and the order are shared server state, so only the phone run taps through it.

const market = 'Quartiermarkt Demo';

async function afterPost(page: Page, action: () => Promise<void>): Promise<void> {
  const done = page.evaluate(() => new Promise<void>(resolve => {
    (window as unknown as { Blazor: { addEventListener: (e: string, f: () => void) => void } })
      .Blazor.addEventListener('enhancedload', () => resolve());
  }));
  await action();
  await done;
}

test('Walking order: a department moves up and the list follows', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared trip state, phone run only');

  // Two departments on the list: own entries land in "other", a recipe brings produce.
  await page.goto('/recipe/yellow-kartoffelgratin');
  await afterPost(page, () => page.locator('form[action="/einkauf/rezept"] button[type="submit"]').first().click());
  await page.goto('/einkauf');
  const own = `Laufweg-Test ${Date.now()}`;
  await page.locator('#shop-add-name').fill(own);
  await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());

  // Choose the market for this trip.
  await afterPost(page, () => page.getByRole('button', { name: `Hier einkaufen (${market})` }).click());
  const open = page.getByRole('button', { name: `Laufweg bei ${market} anpassen` });
  await expect(open).toBeVisible();

  const headings = page.locator('.shop-group__title');
  await expect(headings.last()).toHaveText('Weiteres');

  await open.click();
  const sheet = page.locator('#walk-order');
  await expect(sheet).toBeVisible();
  const rows = sheet.locator('.walk-order__row');
  await expect(rows.first()).toHaveAttribute('data-department', 'produce');

  // "Weiteres" is last; nine taps up put it first, the sheet stays open throughout.
  for (let i = 0; i < 9; i++) {
    await afterPost(page, () => sheet.getByRole('button', { name: 'Weiteres nach oben' }).click());
    await expect(sheet).toBeVisible();
  }
  await expect(rows.first()).toHaveAttribute('data-department', 'other');
  await expect(sheet.getByRole('button', { name: 'Weiteres nach oben' })).toBeDisabled();
  await expectNoHorizontalScroll(page);

  await sheet.locator('button[popovertargetaction="hide"]').click();
  await expect(sheet).toBeHidden();
  await expect(headings.first()).toHaveText('Weiteres');

  // Back to the usual order, then end the trip so other tests see the plain list.
  await open.click();
  await afterPost(page, () => sheet.getByRole('button', { name: 'Übliche Reihenfolge' }).click());
  await expect(rows.first()).toHaveAttribute('data-department', 'produce');
  await sheet.locator('button[popovertargetaction="hide"]').click();
  await expect(headings.last()).toHaveText('Weiteres');
  await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click());
  await expect(open).toBeHidden();
  // Same market again: the market of the last trip leads the list and says so.
  const again = page.locator('.market__trip').first();
  await expect(again).toHaveText(/^Wieder hier einkaufen/);
  await expect(again).toHaveAccessibleName(`Wieder hier einkaufen (${market})`);
});
