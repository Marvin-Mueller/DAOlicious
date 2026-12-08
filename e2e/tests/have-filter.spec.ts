import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Ich habe noch" (wish 28b, docs/features/leftovers.md): words typed in the filter sheet become chips, the list
// keeps recipes using them with "Hast du" on the row, removing a chip widens the list again.

test('Ich habe noch: type two words, see what uses them, remove one', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/?showRed=true');
  await page.locator('button[popovertarget="filter-sheet"]').first().click();
  const sheet = page.locator('#filter-sheet');
  const field = sheet.locator('#habe-input');
  await field.fill('Reis');
  await field.press('Enter');
  await field.fill('Knoblauch');
  await field.press('Enter');
  // Enter adds a chip and keeps the sheet open and the field focused.
  await expect(sheet.locator('.chip-input__chip')).toHaveCount(2);
  await expect(sheet).toBeVisible();
  await expect(field).toBeFocused();
  await expectNoHorizontalScroll(page);
  await sheet.locator('button[type="submit"]').click();

  await expect(page).toHaveURL(/habe=Reis&habe=Knoblauch/);
  const chicken = page.locator('.recipe-list li', { has: page.locator('a[href="/recipe/green-haehnchen-reis"]') });
  const pasta = page.locator('.recipe-list li', { has: page.locator('a[href="/recipe/yellow-pasta-cremefraiche"]') });
  await expect(chicken.locator('.row__pantry')).toContainText('Hast du: Reis');
  await expect(pasta.locator('.row__pantry')).toContainText('Hast du: Knoblauch');
  await expect(page.locator('a[href="/recipe/red-shakshuka"]')).toHaveCount(0);
  await expect(page.locator('button[popovertarget="filter-sheet"]').first()).toContainText('2');
  await expectNoHorizontalScroll(page);

  await page.getByRole('link', { name: 'Noch da: Reis entfernen' }).click();
  await expect(page).toHaveURL(/habe=Knoblauch/);
  await expect(page).not.toHaveURL(/habe=Reis/);
  await expect(page.locator('a[href="/recipe/green-haehnchen-reis"]')).toHaveCount(0);
  await expect(pasta.locator('.row__pantry')).toBeVisible();

  await page.getByRole('link', { name: 'Noch da: Knoblauch entfernen' }).click();
  await expect(page.locator('.row__pantry')).toHaveCount(0);
  await expect(page.locator('a[href="/recipe/green-haehnchen-reis"]')).toBeVisible();
  expect(errors).toEqual([]);
});

test('Ich habe noch: nothing uses the word, the empty state says so and resets', async ({ page }) => {
  await page.goto('/?showRed=true&habe=Spargelspitzen');
  await expect(page.getByText('Kein Rezept braucht das', { exact: true })).toBeVisible();
  await page.getByRole('link', { name: 'Filter zurücksetzen' }).click();
  await expect(page).not.toHaveURL(/habe=/);
  await expect(page.locator('a[href="/recipe/green-haehnchen-reis"]')).toBeVisible();
});
