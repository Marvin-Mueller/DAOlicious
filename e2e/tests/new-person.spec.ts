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

// The question scrolls into view and its answer can land where the button just was: a double tap
// at the same place must not answer it.
test('Add person: a double tap does not answer the question', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'writes the shared demo household');
  await page.goto('/profile/person/new');
  await page.locator('#name').fill(`Doppeltipp ${Date.now() % 100000}`);
  await page.evaluate(() => scrollTo({ top: document.documentElement.scrollHeight, behavior: 'instant' }));
  const box = (await page.locator('.person-form__footer button').boundingBox())!;
  const [x, y] = [box.x + box.width / 2, box.y + box.height / 2];
  const saves: string[] = [];
  page.on('request', r => { if (r.url().endsWith('/profile/save')) saves.push(r.method()); });
  await page.touchscreen.tap(x, y);
  await page.waitForTimeout(150);
  await page.touchscreen.tap(x, y);
  await page.waitForTimeout(500); // a save would be on its way by now

  const answer = page.locator('[data-no-restrictions] button');
  await expect(answer).toBeInViewport();
  await expect(answer).toBeEnabled();
  expect(saves).toEqual([]);
  await expect(page).toHaveURL(/\/profile\/person\/new$/);
});

// One letter left in "Verträgt nicht" is no choice: the question comes without a page load, so the
// other entries stay.
test('Add person: a leftover letter is asked about and nothing is lost', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'one look is enough');
  await page.goto('/profile/person/new');
  await page.locator('#name').fill('Ria');
  await openPersonSheet(page, 'taste');
  await page.locator('#dislikes-input').fill('Koriander');
  await page.locator('#dislikes-input').press('Enter');
  await closePersonSheet(page);
  await openPersonSheet(page, 'own');
  await page.locator('#notTolerated-input').fill('x');
  await closePersonSheet(page);
  await page.locator('.person-form__footer button').click();

  await expect(page.locator('[data-no-restrictions]')).toBeVisible();
  await expect(page).toHaveURL(/\/profile\/person\/new$/);
  await expect(page.locator('input[name="dislikes"][value="Koriander"]')).toBeChecked();
});
