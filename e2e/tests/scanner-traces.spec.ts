import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// "Avoid traces too" (ADR 0032 item 6): the demo "Reis-Kartoffel-Pfanne" has no nuts in its
// list but says "may contain nuts". For a person who avoids nuts it is Green with the traces
// line; once they switch on "avoid traces too" for nuts it is Red with the traces as the reason.
// Phone only: the scan sheet is a phone tool, and the test writes a person into the shared
// demo settings (deleted again at the end).
test('Check a product: traces count once the person avoids traces too', async ({ page, context, baseURL }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool, writes the shared demo settings');
  const name = `Spuren ${Date.now() % 100000}`;

  // A new person who avoids nuts: the traces switch shows only once the chip is ticked.
  await page.goto('/profile/person/neu');
  await page.locator('#name').fill(name);
  const traces = page.locator('label[for="tracesToo-TreeNuts"]');
  await expect(traces).toBeHidden();
  await page.locator('label.chip', { has: page.locator('input[name="avoid"][value="TreeNuts"]') }).first().click();
  await expect(traces).toBeVisible();
  await expect(page.locator('label[for="tracesToo-Peanut"]')).toBeHidden();
  await expectNoHorizontalScroll(page);
  await page.locator('form[action="/profile/speichern"] .person-form__footer button').click();
  await expect(page).toHaveURL(/gespeichert=1/);
  const row = page.locator('a.row[href^="/profile/person/"]', { hasText: name });
  const href = await row.getAttribute('href');
  const id = href!.split('/').pop()!;

  try {
    // "Today for" is only this person (the choice lives in a cookie, like a tap on the chip).
    await context.addCookies([{ name: 'dao-fuer', value: id, url: baseURL! }]);
    const check = async () => {
      await page.goto('/einkauf?scan=2000000000022');
      const sheet = page.locator('#scan');
      await expect(sheet.getByRole('heading', { name: 'Reis-Kartoffel-Pfanne Demo' })).toBeVisible();
      return sheet;
    };

    // Without the switch: Green, and the traces stand on their own line.
    let sheet = await check();
    await expect(sheet.locator('.verdict-panel')).toHaveClass(/verdict-panel--ok/);
    await expect(sheet.locator('.scan-answer__traces')).toContainText('Kann Spuren enthalten: Nüsse');

    // Traces of nuts count for this person now: Red, with the traces as the reason.
    await page.goto(href!);
    await page.locator('label[for="tracesToo-TreeNuts"]').click();
    await expect(page.locator('#tracesToo-TreeNuts')).toBeChecked();
    await page.locator('form[action="/profile/speichern"] .person-form__footer button').click();
    await expect(page).toHaveURL(/gespeichert=1/);
    await page.goto(href!);
    await expect(page.locator('#tracesToo-TreeNuts')).toBeChecked();

    sheet = await check();
    const panel = sheet.locator('.verdict-panel');
    await expect(panel).toContainText('Passt nicht');
    await expect(panel.locator('[data-scan-traces]')).toContainText('Kann Spuren enthalten: Nüsse');
    await expect(sheet.locator('.scan-answer__traces')).toHaveCount(0);
    await expectNoHorizontalScroll(page);
  } finally {
    // Also on a failed assertion: the person must not stay in the shared demo settings.
    await context.clearCookies({ name: 'dao-fuer' });
    await page.goto(href!);
    await page.locator('form[action="/profile/loeschen"] button').click();
    await expect(page).toHaveURL(/\/profile\?geloescht=1/);
  }
});
