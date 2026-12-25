import type { Page } from '@playwright/test';
import { test, expect, afterPost, expectNoHorizontalScroll } from './fixtures';

// "+" on the recipe list opens every way to add a recipe in one sheet (AddRecipeSheet.razor).

const sheet = (page: Page) => page.locator('#add-recipe');
const linkField = (page: Page) => sheet(page).locator('#recipe-url');

async function openSheet(page: Page): Promise<void> {
  await page.goto('/recipes');
  await page.getByRole('button', { name: 'Rezept hinzufügen' }).first().click();
  await expect(sheet(page)).toBeVisible();
}

test('Add recipe: the sheet shows equal ways, a field opens only once chosen', async ({ page }) => {
  await openSheet(page);
  await expect(linkField(page)).toBeHidden();
  await sheet(page).getByRole('radio', { name: 'Link' }).check();
  await expect(linkField(page)).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('Add recipe: the sheet holds on a small phone with very large text', async ({ page, context, baseURL }) => {
  await page.setViewportSize({ width: 320, height: 700 });
  await context.addCookies([{ name: 'dao-text', value: 'sehr-gross', url: baseURL ?? '' }]);
  await openSheet(page);
  await sheet(page).getByRole('radio', { name: 'Link' }).check();
  expect(await sheet(page).evaluate(el => el.scrollWidth - el.clientWidth)).toBe(0);
});

test('Add recipe: a refused link keeps the sheet open with its reason', async ({ page }) => {
  await openSheet(page);
  await sheet(page).getByRole('radio', { name: 'Link' }).check();
  await linkField(page).fill('https://kuchen/rezept');
  await afterPost(page, () => sheet(page).getByRole('button', { name: 'Importieren' }).click());
  await expect(sheet(page)).toBeVisible();
  await expect(linkField(page)).toHaveAccessibleDescription(/Kein gültiger Link/);
  await expect(linkField(page)).toHaveValue('https://kuchen/rezept');
});

test('Add recipe: "Einfügen" takes the link out of the copied text', async ({ page }) => {
  let copied = 'Schau mal: https://www.chefkoch.de/rezepte/1/suppe.html.';
  await page.exposeFunction('copiedText', () => copied);
  await page.addInitScript(() => {
    const w = window as unknown as { copiedText: () => Promise<string> };
    Object.defineProperty(navigator, 'clipboard', { value: { readText: () => w.copiedText() } });
  });
  await openSheet(page);
  await sheet(page).getByRole('radio', { name: 'Link' }).check();
  const paste = sheet(page).getByRole('button', { name: 'Einfügen' });
  await paste.click();
  await expect(linkField(page)).toHaveValue('https://www.chefkoch.de/rezepte/1/suppe.html');

  for (const text of ['Schau (https://www.chefkoch.de/rezepte/2/a.html)!', '„https://www.chefkoch.de/rezepte/2/a.html“', '“https://www.chefkoch.de/rezepte/2/a.html”?']) {
    copied = text;
    await paste.click();
    await expect(linkField(page)).toHaveValue('https://www.chefkoch.de/rezepte/2/a.html');
  }

  copied = '';
  await paste.click();
  await expect(linkField(page)).toBeFocused();
  await expect(linkField(page)).toHaveValue('https://www.chefkoch.de/rezepte/2/a.html');
});

test('Add recipe: writing it yourself opens an empty draft', async ({ page }) => {
  await openSheet(page);
  await sheet(page).getByRole('button', { name: 'Selbst schreiben' }).click();
  await expect(page).toHaveURL(/\/import\/draft\//);
});

test('Import page: without reading, a post is not sent to a way that is missing', async ({ page }) => {
  await page.goto(`/import?url=${encodeURIComponent('https://www.instagram.com/reel/X/')}&problem=instagram`);
  await expect(page.locator('.notice--error')).toContainText('nicht eingerichtet');
  await expect(page.locator('.add-way')).toHaveText(['Link', 'Selbst schreiben']);
});
