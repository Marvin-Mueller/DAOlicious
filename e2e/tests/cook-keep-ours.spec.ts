import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Keep what we cooked (docs/features/our-version.md point 10): after cooking the adapted view of a
// recipe from elsewhere, the last screen offers "Mit Ersatz als unsere Fassung behalten";
// the edit page opens with the substitutes in place. Nothing is saved here (the test cancels),
// so it runs on the shared demo household.

const cook = '/recipe/yellow-pasta-cremefraiche/kochen';

test('The last cooking screen opens the edit page with the substitutes in place', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  // As written: nothing to keep.
  await page.goto('/recipe/yellow-pasta-cremefraiche/bearbeiten');
  const plain = await page.locator('textarea[name="Form.Ingredients"]').inputValue();

  await page.goto(cook);
  const last = await page.locator('[data-step]').last().getAttribute('id');
  expect(last).not.toBeNull();
  await page.goto(`${cook}#${last}`);
  const keep = page.locator(`#${last} [data-cook-keep-ours]`);
  await expect(keep).toHaveText('Mit Ersatz als unsere Fassung behalten');
  await expectNoHorizontalScroll(page);
  await keep.click();

  await expect(page).toHaveURL(/\/recipe\/yellow-pasta-cremefraiche\/bearbeiten\?mit=ersatz$/);
  await expect(page.getByText('Der Ersatz von heute steht schon drin.', { exact: false })).toBeVisible();
  const adapted = await page.locator('textarea[name="Form.Ingredients"]').inputValue();
  expect(adapted).not.toEqual(plain);
  expect(adapted.split('\n')).toHaveLength(plain.split('\n').length);
  await expect(page.getByRole('button', { name: 'Als unsere Fassung speichern' })).toBeVisible();
  await expectNoHorizontalScroll(page);

  // Cancel saves nothing: the recipe page shows no own version.
  await page.getByRole('link', { name: 'Abbrechen' }).click();
  await expect(page).toHaveURL(/\/recipe\/yellow-pasta-cremefraiche$/);
  await expect(page.locator('details.recipe__own-delete')).toHaveCount(0);
  expect(errors).toEqual([]);
});

test('Cooking a recipe as written offers nothing to keep', async ({ page }) => {
  await page.goto(`${cook}?fassung=original`);
  await expect(page.locator('[data-cook-keep-ours]')).toHaveCount(0);
});
