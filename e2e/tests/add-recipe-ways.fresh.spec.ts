import { test, expect } from './fixtures';

// The fresh household can read photos and texts (a fixed answer instead of Claude), so all four
// ways show; the shared demo household offers only link and own recipe.

test('Add recipe: four ways, text opens its own field', async ({ page }) => {
  await page.goto('/');
  await page.locator('button[popovertarget="add-recipe"]').first().click();
  const sheet = page.locator('#add-recipe');
  await expect(sheet.locator('.add-way')).toHaveText(['Link', 'Foto oder PDF', 'Text', 'Selbst schreiben']);
  await sheet.getByRole('radio', { name: 'Text' }).check();
  await expect(sheet.locator('#recipe-text')).toBeVisible();
  await expect(sheet.locator('#recipe-url')).toBeHidden();
});

test('Import page: a shared post opens the way it needs', async ({ page }) => {
  await page.goto(`/import?url=${encodeURIComponent('https://www.instagram.com/reel/X/')}`);
  await expect(page.locator('.notice--error')).toContainText('Screenshots');
  await expect(page.locator('#foto .add-way--next')).toBeVisible();
  await expect(page.locator('#foto input[name="url"]')).toHaveValue('https://www.instagram.com/reel/X/');

  await page.goto(`/import?text=Hallo&url=${encodeURIComponent('https://www.tiktok.com/v/1')}#text`);
  await expect(page.locator('#recipe-text')).toHaveValue('Hallo');
  await expect(page.locator('#recipe-text')).toBeVisible();
});
