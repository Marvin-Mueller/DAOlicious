import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Open drafts: a recipe started on the check page and left unsaved shows on the import
// page, opens again with what was typed, and goes away after "Discard" and its confirmation.
test('Import: an unsaved draft can be continued and discarded from the import page', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'handy', 'one phone run is enough; the list is shared');

  await page.goto('/import');
  await page.locator('form:has(input[name="_handler"][value="own-recipe"]) button[type="submit"]').click();
  await expect(page).toHaveURL(/\/import\/entwurf\//);
  const draftUrl = page.url();

  // Saving without steps fails on a wrong number, but keeps the typed text.
  const title = `Offener Entwurf ${Date.now()}`;
  await page.locator('input[name="Form.Title"]').fill(title);
  await page.locator('textarea[name="Form.Ingredients"]').fill('50 g Haferflocken');
  await page.locator('input[name="Form.Total"]').fill('9999');
  await page.locator('button[name="Form.Action"][value="save"]').click();
  await expect(page.locator('.notice--error')).toBeVisible();

  await page.goto('/import');
  const row = page.locator('.open-draft', { hasText: title });
  await expect(row).toBeVisible();
  await expectNoHorizontalScroll(page);

  // Continue: the check page opens with the title and ingredients typed before.
  await row.locator('.open-draft__link').click();
  await expect(page).toHaveURL(draftUrl);
  await expect(page.locator('input[name="Form.Title"]')).toHaveValue(title);
  await expect(page.locator('textarea[name="Form.Ingredients"]')).toHaveValue('50 g Haferflocken');

  // Discard asks once more, then the draft is gone.
  await page.goto('/import');
  await row.locator('summary').click();
  const confirm = row.locator('button[type="submit"]');
  await expect(confirm).toBeVisible();
  await confirm.click();
  await expect(page).toHaveURL(/\/import$/);
  await expect(page.locator('.open-draft', { hasText: title })).toHaveCount(0);

  await page.goto(draftUrl);
  await expect(page.locator('.empty')).toBeVisible();
});
