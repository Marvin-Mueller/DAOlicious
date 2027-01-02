import { test, expect } from './fixtures';

// The household's oven (docs/plans/kitchen-fit.md): one tap on a temperature in a step picks fan or top and
// bottom heat, and every page shows that temperature from then on.

test('A tap on the temperature sets the oven for every recipe page', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelgratin/cook');
  const step = await page.locator('.oven-chip').first().evaluate(el => el.closest('[data-step]')!.id);
  await page.goto(`/recipe/yellow-kartoffelgratin/cook#${step}`);
  const chip = page.locator('.cook-step.is-current .oven-chip');
  await expect(chip).toHaveText('180 °C Ober-/Unterhitze');
  await expect(chip.locator('.visually-hidden')).toHaveText(' Ober-/Unterhitze');
  await expect(page.locator('.cook-step.is-current .step-picture use[href$="#oven-bars"]')).toHaveCount(1);

  await chip.click();
  const sheet = page.locator('.oven-sheet:popover-open');
  await expect(sheet.locator('.oven-tile')).toHaveCount(2);
  await expect(sheet.locator('.oven-tile__recipe')).toHaveCount(1);
  await expect(sheet.locator('.oven-tile[value="fan"] .oven-tile__degrees')).toHaveText('160 °C');
  await sheet.locator('.oven-tile[value="fan"]').click();

  // Back on the same step, with the fan in the text and in the picture.
  await expect(page).toHaveURL(new RegExp(`#${step}$`));
  await expect(chip).toHaveText('160 °C Umluft');
  // The sheet is the answer's and closes with it, also after the page has come back.
  await page.waitForTimeout(300);
  await expect(page.locator('.oven-sheet:popover-open')).toHaveCount(0);
  await expect(chip).toHaveAccessibleName('160 °C Umluft');
  await expect(page.locator('.cook-step.is-current .step-picture use[href$="#oven-fan"]')).toHaveCount(1);
  await expect(page.locator('.cook-step.is-current .step-picture__degrees')).toHaveText('160°');

  await page.goto('/recipe/yellow-kartoffelgratin');
  await expect(page.locator('.steps .oven-chip').first()).toHaveText('160 °C Umluft');
  await page.locator('.steps .oven-chip').first().click();
  await page.locator('.oven-sheet:popover-open .oven-tile[value="fan"]').click();
  await page.waitForTimeout(300);
  await expect(page.locator('.oven-sheet:popover-open')).toHaveCount(0);

  // As written stays as written.
  await page.goto('/recipe/yellow-kartoffelgratin?version=original');
  await expect(page.locator('.steps')).toContainText('180 °C Ober-/Unterhitze');

  // The settings forget it.
  await page.goto('/profile/language');
  await expect(page.getByTestId('oven-fan')).toHaveAttribute('aria-pressed', 'true');
  await page.getByTestId('oven-none').click();
  await expect(page.getByTestId('oven-none')).toHaveAttribute('aria-pressed', 'true');
  await page.goto('/recipe/yellow-kartoffelgratin');
  await expect(page.locator('.steps .oven-chip').first()).toHaveText('180 °C Ober-/Unterhitze');
});
