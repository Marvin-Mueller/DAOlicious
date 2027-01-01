import { test, expect, expectNoHorizontalScroll, openSavedRecipe } from './fixtures';

// docs/features/bring-back.md: a dish nobody finds becomes a draft, the cooking mode asks what was
// missing, the next version replaces the first, and the first can be brought back. The fresh
// household answers with a fixed model reply (e2e/fixtures/generated-draft.json).
test('A missed dish: first version, what was missing, next version, and back', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(150_000);
  // Own texts instead of the fixed reply's: leftover-draft.fresh.spec.ts needs a household without its words.
  const save = async (title: string) => {
    await page.locator('input[name="Form.Title"]').fill(title);
    const lines = page.locator('[data-rows="Ingredient"] [data-row-field]');
    await lines.nth(0).fill('200 g Reis');
    await lines.nth(1).fill('2 Karotten');
    await page.locator('button[name="Form.Action"][value="save"]').click();
  };
  const title = 'Moussaka mit Karotte';
  await page.goto('/recipes?showRed=true&q=Moussaka');
  const offer = page.locator('form[data-comeback-offer]');
  await expect(offer.locator('.leftover-draft__hint')).toContainText('du prüfst ihn');
  await expectNoHorizontalScroll(page);
  await expect(offer.getByRole('button', { name: 'Passende Version entwerfen' })).toBeVisible();

  // The same by name, on the page of the round button; a name of spaces only is not sent.
  await page.goto('/scan');
  const sheet = page.locator('.add-recipe__more');
  await sheet.getByText('Ein Gericht, das dir fehlt').click();
  const dish = sheet.getByRole('textbox', { name: 'Ein Gericht, das dir fehlt' });
  // Only the list says what went wrong with a draft.
  await expect(sheet.locator('form[data-comeback-add] input[name="back"]')).toHaveValue('/recipes');
  await dish.fill('    ');
  await sheet.getByRole('button', { name: 'Passende Version entwerfen' }).click();
  expect(await dish.evaluate((el: HTMLInputElement) => el.validity.patternMismatch)).toBe(true);
  await expect(page).toHaveURL(/\/scan$/);
  await dish.fill('Moussaka');
  await sheet.getByRole('button', { name: 'Passende Version entwerfen' }).click();

  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 30_000 });
  await expect(page.getByRole('heading', { name: 'So kommt es ans Original heran' })).toBeVisible();
  await expect(page.locator('.comeback-changes li')).toHaveText('Pastinake bringt die Süße, die sonst die Tomate gibt.');
  await save(title);
  await openSavedRecipe(page, title, 30_000);
  const address = new URL(page.url()).pathname;
  await expect(page.locator('#versions .section__title')).toHaveText('Version 1');

  // The cooking mode's last screen asks; the chips are real checkboxes.
  await page.goto(`${address}/cook`);
  const ask = page.locator('form[data-comeback-ask]');
  await expect(ask).toContainText('Was fehlt noch zu „Moussaka“?');
  await page.goto(`${address}#versions`);
  await expect(ask.getByText('Cremigkeit')).toBeVisible();
  await ask.locator('label.chip', { hasText: 'Cremigkeit' }).click();
  await expect(ask.locator('input[value="creaminess"]')).toBeChecked();
  await ask.getByLabel('Etwas anderes').fill('mehr Sauce');
  await expectNoHorizontalScroll(page);
  await ask.getByRole('button', { name: 'Nächste Version' }).click();

  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 30_000 });
  await expect(page.getByRole('heading', { name: 'Das ist neu' })).toBeVisible();
  const old = await page.context().newPage();
  await old.goto(page.url());
  await save('Moussaka');

  // Same recipe, new text; the first version stays with what it lacked.
  await openSavedRecipe(page, 'Moussaka', 30_000);
  await expect(page.locator('#versions .section__title')).toHaveText('Version 2');
  const first = page.locator('.comeback-versions li');
  await expect(first).toContainText('Version 1');
  await expect(first).toContainText('Es fehlte: Cremigkeit, mehr Sauce');

  // Other text sent from a page of that draft left open: not saved, says so in view, and is not lost.
  const line = old.locator('[data-rows="Ingredient"] [data-row-field]').first();
  await line.fill('300 g Reis');
  await old.locator('button[name="Form.Action"][value="save"]').click();
  const notice = old.locator('.notice', { hasText: 'Schon gespeichert' });
  await expect(notice).toBeInViewport({ ratio: 1 });
  await expect(line).toHaveValue('300 g Reis');
  await notice.getByRole('link', { name: 'Zum Rezept' }).click();
  await expect(old.locator('h1')).toHaveText('Moussaka');
  await expect(old.locator('main')).not.toContainText('300 g');
  await old.goBack();
  await expect(line).toHaveValue('300 g Reis');
  await old.close();

  await first.getByRole('button', { name: 'Zurückholen' }).click();
  // The page of the recipe taking shape already carries its title: only the version says it is in.
  await expect(page.locator('#versions .section__title')).toHaveText('Version 3', { timeout: 30_000 });
  await expect(page.locator('h1')).toHaveText(title);

  await page.goto(`${address}#versions`);
  await ask.getByRole('button', { name: 'Schmeckt wie früher' }).click();
  await expect(page.locator('#versions .fold__value')).toHaveText('Schmeckt wie früher');
  await page.goto(`${address}/cook`);
  await expect(page.locator('.cook, main').first()).toBeVisible();
  await expect(ask).toHaveCount(0);

  // Clean up: the fresh household is shared, so a retry must find the empty state again.
  await page.goto(address);
  await page.locator('button[data-tour="recipe-more"]').click();
  await page.getByRole('button', { name: 'Rezept löschen' }).click();
  await expect(page).toHaveURL(/[?&]deleted=/);
});
