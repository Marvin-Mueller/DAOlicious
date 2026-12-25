import { test, expect, expectNoHorizontalScroll } from './fixtures';

// The culinary journey (docs/features/journey.md): from the week plan to the map, a continent
// opens, and a dish nobody has taken yet opens like any recipe.
test('Week plan leads to the journey, a continent opens its dishes', async ({ page }) => {
  await page.goto('/week');
  await page.getByTestId('journey-row').click();
  await expect(page).toHaveURL(/\/journey$/);
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Weltreise');
  await expect(page.getByRole('img', { name: /von 52 Ländern gekocht/ })).toBeVisible();
  await expectNoHorizontalScroll(page);

  await page.getByRole('heading', { name: 'Europa' }).click();
  await page.locator('[data-country="es"] a:visible').first().click();
  await expect(page).toHaveURL(/\/recipe\/journey-es$/);
  await expect(page.getByText('Für die Weltreise geschrieben, nicht probegekocht')).toBeVisible();
});
