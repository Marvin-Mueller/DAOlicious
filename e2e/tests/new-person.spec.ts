import { test, expect, expectNoHorizontalScroll, openPersonSheet, closePersonSheet } from './fixtures';

// A new person starts with nothing ticked. Adding them without a choice asks once instead of
// saving; a choice answers the question too. Phone only; deleted again.
test('Add person: nothing is preset and an empty choice is asked about', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'writes the shared demo household');
  const name = `Allesesser ${Date.now() % 100000}`;
  await page.goto('/profile/person/new');
  await expect(page.getByTestId('person-row-intolerances')).toContainText('Keine');
  const add = page.locator('.person-form__footer button');
  const ask = page.locator('[data-no-restrictions]');

  // Without a name the browser asks for that first.
  await add.click();
  await expect(ask).toBeHidden();

  await page.locator('#name').fill(name);
  await add.click();
  await expect(ask).toBeInViewport();
  await expect(ask).toContainText('Verträgt und isst die Person alles?');
  await expect(page).toHaveURL(/\/profile\/person\/new$/);
  await expect(page.locator('#name')).toHaveValue(name);
  await expectNoHorizontalScroll(page);

  // A choice answers it; taken back, the question comes again.
  await openPersonSheet(page, 'intolerances');
  await page.locator('label[for="lactose"]').click();
  await closePersonSheet(page);
  await expect(ask).toBeHidden();
  await openPersonSheet(page, 'intolerances');
  await page.locator('label[for="lactose"]').click();
  await closePersonSheet(page);
  await add.click();
  await ask.getByRole('button', { name: 'Keine Einschränkungen' }).click();

  await expect(page).toHaveURL(/\/profile\?saved=1/);
  const row = page.locator('a.row[href^="/profile/person/"]', { hasText: name });
  await expect(row).toContainText('Keine Einschränkungen');
  await row.click();
  await page.locator('form[action="/profile/delete"] button').click();
  await expect(page.locator('a.row', { hasText: name })).toHaveCount(0);
});
