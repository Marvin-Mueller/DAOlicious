import { test, expect, expectNoHorizontalScroll } from './fixtures';

// All about a substitute (docs/features/substitutes.md, wish 36b): the substitute's name opens a sheet with the
// stored facts, in the recipe's "why" rows and in "Check an ingredient". Reads only, so the
// shared demo household is enough.

test('Recipe: tapping the substitute opens its sheet with the facts', async ({ page }) => {
  await page.goto('/recipe/yellow-pasta-cremefraiche');
  // The name in the traffic light's sentence opens the reason, its substitute the facts.
  await page.locator('.verdict-panel__details > summary').click(); // the verdict box opens on its label
  await page.locator('.verdict-sentence .swap-link', { hasText: 'Crème fraîche' }).click();
  const opener = page.locator('.why-sheet .why .swap-link').filter({ visible: true }).first();
  const name = (await opener.textContent())!.trim();
  await opener.click();

  const sheet = page.locator(`#${await opener.getAttribute('popovertarget')}`);
  await expect(sheet).toBeVisible();
  await expect(sheet.locator('.sheet__title')).toHaveText(`${name} statt Crème fraîche`);
  await expect(sheet.locator('.facts dt').first()).toHaveText('Menge');
  await expect(sheet.locator('.facts')).toContainText('Wofür');
  await expectNoHorizontalScroll(page);

  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await expect(sheet).toBeHidden();
  await expect(opener).toBeVisible();
});

test('Check an ingredient: the substitute opens the same sheet', async ({ page }) => {
  await page.goto('/?q=sahne');
  const check = page.locator('section.ingredient-check');
  const opener = check.locator('.swap-link').first();
  await expect(opener).toBeVisible();
  const name = (await opener.textContent())!.trim();
  await opener.click();

  const sheet = page.locator(`#${await opener.getAttribute('popovertarget')}`);
  await expect(sheet).toBeVisible();
  await expect(sheet.locator('.sheet__title')).toContainText(`${name} statt `);
  await expect(sheet.locator('.facts dt').first()).toHaveText('Menge');
  await expectNoHorizontalScroll(page);
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await expect(sheet).toBeHidden();
});
