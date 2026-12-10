import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "⋯" on the recipe page (wish 49i): the rarer actions live in one sheet with a small recipe
// header; only shopping, planning and cooking stay on the page. Rows that open another sheet
// hand over to it instead of stacking.
const recipe = '/recipe/yellow-kartoffelgratin';

test('Recipe: ⋯ opens the sheet with the rarer actions', async ({ page }) => {
  await page.goto(recipe);
  // Off the page now: edit, delete and print sit only in the sheet.
  await expect(page.locator('main a[href$="/bearbeiten"]:visible')).toHaveCount(0);
  await expect(page.locator('main form[action="/rezept/loeschen"] button:visible')).toHaveCount(0);
  await expect(page.locator('main [data-print]:visible')).toHaveCount(0);

  const more = page.getByRole('button', { name: 'Mehr', exact: true });
  const box = await more.boundingBox();
  expect(box!.width).toBeGreaterThanOrEqual(44);
  await more.click();

  const sheet = page.locator('#recipe-more');
  await expect(sheet).toBeVisible();
  await expect(sheet.locator('.more-sheet__title')).toHaveText(await page.locator('h1').innerText());
  await expect(sheet.locator('.verdict')).toBeVisible();
  for (const name of ['Rezept teilen', 'Notiz hinzufügen', 'Wie war’s?', 'Drucken oder als PDF']) {
    await expect(sheet.getByRole('button', { name }).or(sheet.getByRole('link', { name }))).toBeVisible();
  }
  await expect(sheet.getByRole('link', { name: 'Bearbeiten' })).toBeVisible();
  await expect(sheet.getByRole('button', { name: 'Rezept löschen' })).toBeVisible();
  // Every row is a full-width tap target.
  for (const row of await sheet.locator('.more-row:visible').all()) {
    expect((await row.boundingBox())!.height).toBeGreaterThanOrEqual(44);
  }
  await expectNoHorizontalScroll(page);

  await sheet.getByRole('button', { name: /Schlie(ß|ss)en/ }).click();
  await expect(sheet).toBeHidden();
});

test('Recipe: a row hands over to its own sheet or place', async ({ page }) => {
  await page.goto(recipe);
  const more = page.locator('button[data-tour="recipe-more"]');
  const sheet = page.locator('#recipe-more');

  // Share: the share sheet rises alone.
  await more.click();
  await sheet.getByRole('button', { name: 'Rezept teilen' }).click();
  await expect(sheet).toBeHidden();
  await expect(page.locator('#recipe-share')).toBeVisible();
  await page.locator('#recipe-share button[popovertargetaction="hide"]').click();
  await expect(page.locator('#recipe-share')).toBeHidden();

  // "How was it?": the sheet closes and the page goes to that section.
  await more.click();
  await sheet.getByRole('link', { name: 'Wie war’s?' }).click();
  await expect(sheet).toBeHidden();
  await expect(page).toHaveURL(/#vertragen$/);
  await expect(page.locator('#vertragen')).toBeInViewport();
});
