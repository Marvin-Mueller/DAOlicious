import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Kitchen how-tos on a cooking step (docs/features/techniques.md): the demo pasta says "Knoblauch kurz
// anschwitzen"; the step shows "So geht's: Anschwitzen", the sheet opens over the step and
// closes again, and a running timer keeps running.

const cook = '/recipe/yellow-pasta-cremefraiche/cook';

test('How-to opens as a sheet on the step and closes without losing the step or the timer', async ({ page }) => {
  await page.goto(cook);
  const step = await page.locator('[data-step]').filter({ has: page.locator('.howto-link', { hasText: 'Anschwitzen' }) }).first().getAttribute('id');
  expect(step).not.toBeNull();
  await page.goto(`${cook}#${step}`);
  const screen = page.locator(`#${step}`);
  await expect(screen).toBeVisible();

  // A timer on the same step runs while the how-to is read.
  const chip = screen.locator('.timer-chip').first();
  await chip.click();
  // The large timer opens set to the step's time; started, back to the step.
  await page.getByRole('button', { name: 'Timer starten' }).click();
  await page.getByRole('button', { name: 'Zum Schritt' }).click();
  await expect(page.locator('[data-cook-timers]')).toBeVisible();

  const link = screen.locator('.howto-link', { hasText: 'Anschwitzen' });
  await expect(link).toBeVisible();
  await link.click();
  const sheet = page.locator('#howto-sweat');
  await expect(sheet).toBeVisible();
  await expect(sheet.getByRole('heading', { name: 'Anschwitzen' })).toBeVisible();
  await expect(sheet.locator('ol li')).toHaveCount(4);
  await expect(sheet.getByRole('link', { name: /Ganzer Artikel/ })).toHaveAttribute('href', /\/knowledge\/sweat\?returnUrl=/);
  await expectNoHorizontalScroll(page);

  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await expect(sheet).toBeHidden();
  await expect(screen).toBeVisible();
  await expect(page.locator('[data-cook-timers]')).toBeVisible();
});

test('Help lists the how-tos as kitchen techniques', async ({ page }) => {
  await page.goto('/help#techniken'); // a link into a folded group opens it
  await expect(page.getByRole('heading', { name: 'Küchentechniken' })).toBeVisible();
  await page.getByRole('link', { name: /Anschwitzen/ }).click();
  await expect(page).toHaveURL(/\/knowledge\/sweat/);
  await expect(page.getByRole('heading', { level: 1, name: 'Anschwitzen' })).toBeVisible();
});
