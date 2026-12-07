import { test, expect, expectNoHorizontalScroll } from './fixtures';
import type { Page } from '@playwright/test';

// Bottom sheets (native popovers). A tap on a form inside an open sheet (a chip, the guest
// stepper, a note) re-renders the page in place; the sheet must stay open so the person can
// go on. Only a form that is the sheet itself ("Save") or carries data-close-sheet closes it.

const isOpen = (page: Page, id: string) =>
  page.evaluate(sheetId => document.getElementById(sheetId)?.matches(':popover-open') ?? false, id);

/** Waits until the enhanced re-render after a form post has landed. */
async function afterPost(page: Page, action: () => Promise<void>): Promise<void> {
  const done = page.evaluate(() => new Promise<void>(resolve => {
    (window as unknown as { Blazor: { addEventListener: (e: string, f: () => void) => void } })
      .Blazor.addEventListener('enhancedload', () => resolve());
  }));
  await action();
  await done;
}

test('Guest sheet stays open while counting guests', async ({ page }) => {
  await page.goto('/');
  const sheet = page.locator('#audience-label-guest');
  await page.locator('button[data-tour="guest"]').click();
  await expect(sheet).toBeVisible();

  // A guest without details only counts; the stepper then appears in the sheet.
  await afterPost(page, () => sheet.locator('form[action="/fuer/gast"] button[type="submit"]').click());
  expect(await isOpen(page, 'audience-label-guest')).toBe(true);
  const value = sheet.locator('.stepper__value');
  await expect(value).toHaveText('1');

  await afterPost(page, () => sheet.locator('button[name="gaeste"][value="plus"]').click());
  expect(await isOpen(page, 'audience-label-guest')).toBe(true);
  await expect(value).toHaveText('2');

  await afterPost(page, () => sheet.locator('button[name="gaeste"][value="minus"]').click());
  expect(await isOpen(page, 'audience-label-guest')).toBe(true);
  await expect(value).toHaveText('1');
  await expectNoHorizontalScroll(page);

  // "Fertig" closes it.
  await sheet.locator('button[popovertargetaction="hide"]').click();
  await expect(sheet).toBeHidden();

});

// Generic guard: every sheet on these pages that holds its own forms keeps open after the
// first harmless one is used. New sheets are covered without a test of their own.
for (const path of ['/', '/recipe/yellow-kartoffelgratin', '/einkauf']) {
  test(`Sheets on ${path} stay open after a tap inside`, async ({ page }) => {
    await page.goto(path);
    const ids = await page.evaluate(() =>
      [...document.querySelectorAll<HTMLElement>('[popover]:not(form)')]
        // The walking-order sheet changes shared trip state: walk-order.spec.ts covers it.
        .filter(s => s.id && s.id !== 'walk-order' && s.querySelector('form:not([data-close-sheet]) button[type="submit"]'))
        .map(s => s.id));

    for (const id of ids) {
      await page.evaluate(sheetId => document.getElementById(sheetId)?.showPopover(), id);
      // A submit button that needs no typing and deletes nothing.
      const button = page.locator(`#${id} form:not([data-close-sheet]) button[type="submit"]:not([disabled]):visible`)
        .filter({ hasNot: page.locator('xpath=ancestor::form[.//input[@required]]') })
        .filter({ hasNot: page.locator('xpath=ancestor::form[contains(@action, "loeschen") or contains(@action, "beenden") or contains(@action, "entfernen")]') });
      if (await button.count() === 0) {
        await page.evaluate(sheetId => document.getElementById(sheetId)?.hidePopover(), id);
        continue;
      }
      await afterPost(page, () => button.first().click());
      expect(await isOpen(page, id), `sheet #${id} closed after a tap inside`).toBe(true);
      await page.evaluate(sheetId => document.getElementById(sheetId)?.hidePopover(), id);
    }
  });
}
