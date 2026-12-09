import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Lines no rating list knows (ADR 0070): "Why?" names them for the people they matter to,
// as a quiet note that never changes the traffic light.
test('Recipe page: "Why?" names an ingredient that is on none of our lists', async ({ page }, testInfo) => {
  await page.goto('/import');
  await page.locator('form:has(input[name="_handler"][value="own-recipe"]) button[type="submit"]').click();
  await expect(page).toHaveURL(/\/import\/entwurf\//);

  const title = `Reis mit Sumach ${testInfo.project.name}`;
  await page.locator('input[name="Form.Title"]').fill(title);
  await page.locator('textarea[name="Form.Ingredients"]').fill('200 g Reis\n1 TL Sumach');
  await page.locator('button[name="Form.Action"][value="save"]').click();
  await expect(page).toHaveURL(/\/recipe\/[^/]+$/, { timeout: 20_000 });
  await expect(page.locator('h1')).toHaveText(title);

  const gaps = page.getByTestId('why-gaps');
  await expect(gaps).toBeVisible();
  await expect(gaps).toContainText('Sumach');
  await expect(gaps).toContainText('Selbst prüfen');
  // A note, not a reason: the recipe stays "Passt".
  await expect(page.locator('.verdict-panel__label')).toContainText('Passt');
  await expectNoHorizontalScroll(page);
});
