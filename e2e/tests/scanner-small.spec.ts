import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Products with small amounts (wish 13d): the demo "Haferriegel" prints honey at 2 % and a
// 25 g serving, so one serving has at most 0.5 g honey. For a person who avoids fructose it is
// Red; once they mark small amounts of fructose as fine it is Yellow with honey as the reason.
// Phone only: the scan sheet is a phone tool, and the test writes a person into the shared
// demo settings (deleted again at the end).
test('Check a product: a small amount late on the label is Yellow with the switch', async ({ page, context, baseURL }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool, writes the shared demo settings');
  const name = `Riegel ${Date.now() % 100000}`;

  // A person who avoids fructose, without the small-amounts switch yet.
  await page.goto('/profile/person/neu');
  await page.locator('#name').fill(name);
  await page.locator('details.traits__all .more__summary').click();
  await page.locator('label.chip', { has: page.locator('input[name="avoid"][value="Fructose"]') }).click();
  await page.locator('form[action="/profile/speichern"] .person-form__footer button').click();
  await expect(page).toHaveURL(/gespeichert=1/);
  const row = page.locator('a.row[href^="/profile/person/"]', { hasText: name });
  const href = await row.getAttribute('href');
  const id = href!.split('/').pop()!;

  try {
    // "Today for" is only this person (the choice lives in a cookie, like a tap on the chip).
    await context.addCookies([{ name: 'dao-fuer', value: id, url: baseURL! }]);

    const check = async () => {
      await page.goto('/einkauf');
      await page.getByRole('button', { name: 'Produkt prüfen' }).click();
      const sheet = page.locator('#scan');
      await sheet.getByLabel('Oder Nummer eintippen').fill('2000000000046');
      await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen' }).click());
      await expect(sheet.getByRole('heading', { name: 'Haferriegel Demo' })).toBeVisible();
      return sheet.locator('.verdict-panel');
    };

    let panel = await check();
    await expect(panel).toContainText('Passt nicht');
    await expect(panel.locator('.why__item')).toContainText('Honig');

    // Small amounts of fructose are fine for this person: the same product is Yellow, honey stays
    // the reason, and the text says it holds for the label's serving.
    await page.goto(href!);
    await page.locator('label[for="smallFine-Fructose"]').click();
    await page.locator('form[action="/profile/speichern"] .person-form__footer button').click();
    await expect(page).toHaveURL(/gespeichert=1/);

    // The answer again, this time through the scan address (the sheet keeps it in the URL).
    await page.goto('/einkauf?scan=2000000000046');
    const sheet = page.locator('#scan');
    await expect(sheet.getByRole('heading', { name: 'Haferriegel Demo' })).toBeVisible();
    panel = sheet.locator('.verdict-panel');
    await expect(panel).toHaveClass(/verdict-panel--warn/);
    await expect(panel.locator('.verdict-panel__label')).toHaveText('In kleinen Mengen okay');
    await expect(panel).toContainText('Gilt für eine Portion, wie sie auf dem Etikett steht.');
    await expect(panel).toContainText('Mehr als eine Portion kann zu viel sein');
    await expect(panel.locator('.why__item--ok')).toContainText('Honig');
    await expectNoHorizontalScroll(page);
  } finally {
    // Also on a failed assertion: the person must not stay in the shared demo settings.
    await context.clearCookies({ name: 'dao-fuer' });
    await page.goto(href!);
    await page.locator('form[action="/profile/loeschen"] button').click();
    await expect(page).toHaveURL(/\/profile\?geloescht=1/);
  }
});
