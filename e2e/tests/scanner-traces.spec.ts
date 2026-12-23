import { test, expect, expectNoHorizontalScroll, afterPost , savePerson, openPersonSheet } from './fixtures';

// "Avoid traces too" (ADR 0032 item 6): the demo "Reis-Kartoffel-Pfanne" has no nuts in its
// list but says "may contain nuts and wheat". For a person who avoids one of them it is Green with
// the traces line; once they switch on "avoid traces too" it is Red with the traces as the reason.
// Wheat stands only in the printed statement: Open Food Facts files it under gluten.
// Phone only: the scan sheet is a phone tool, and the test writes a person into the shared
// demo settings (deleted again at the end).
for (const [trait, word] of [['TreeNuts', 'Nüsse'], ['Wheat', 'Weizen']]) {
test(`Check a product: ${trait} traces count once the person avoids traces too`, async ({ page, context, baseURL }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool, writes the shared demo settings');
  const name = `Spuren ${Date.now() % 100000}`;

  // A new person who avoids the trait: the traces switch shows only once the chip is ticked.
  await page.goto('/profile/person/new');
  await page.locator('#name').fill(name);
  await openPersonSheet(page, 'allergies');
  const traces = page.locator(`label[for="tracesToo-${trait}"]`);
  await expect(traces).toBeHidden();
  const chip = page.locator('label.chip', { has: page.locator(`input[name="avoid"][value="${trait}"]`) }).first();
  if (!(await chip.isVisible())) await page.locator('details.traits__all .more__summary').click();
  await chip.click();
  await expect(traces).toBeVisible();
  await expect(page.locator('label[for="tracesToo-Peanut"]')).toBeHidden();
  await expectNoHorizontalScroll(page);
  await savePerson(page);
  await expect(page).toHaveURL(/saved=1/);
  const row = page.locator('a.row[href^="/profile/person/"]', { hasText: name });
  const href = await row.getAttribute('href');
  const id = href!.split('/').pop()!;

  try {
    // "Today for" is only this person (the choice lives in a cookie, like a tap on the chip).
    await context.addCookies([{ name: 'dao-fuer', value: id, url: baseURL! }]);
    const check = async () => {
      await page.goto('/shopping?scan=2000000000022');
      const sheet = page.locator('#scan');
      await expect(sheet.getByRole('heading', { name: 'Reis-Kartoffel-Pfanne Demo' })).toBeVisible();
      return sheet;
    };

    // Without the switch: Green, and the traces stand on their own line.
    let sheet = await check();
    await expect(sheet.locator('.verdict-panel')).toHaveClass(/verdict-panel--ok/);
    await expect(sheet.locator('.scan-answer__traces')).toContainText(`Kann Spuren enthalten: ${word}`);

    // The row of the products checked last names them too, next to its light.
    await page.goto('/shopping?scan=1');
    await sheet.getByLabel('Oder Nummer eintippen').fill('2000000000022');
    await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen', exact: true }).click());
    await afterPost(page, () => sheet.getByRole('link', { name: 'Nächstes Produkt' }).click());
    const checked = sheet.locator('.scan-recent .row', { hasText: 'Reis-Kartoffel-Pfanne Demo' });
    await expect(checked.locator('.scan-answer__traces')).toHaveText(`Kann Spuren enthalten: ${word}`);
    await expect(checked.locator('.verdict')).toHaveText('Passt');

    // These traces count for this person now: Red, with the traces as the reason.
    await page.goto(href!);
    await openPersonSheet(page, 'allergies');
    await page.locator(`label[for="tracesToo-${trait}"]`).click();
    await expect(page.locator(`#tracesToo-${trait}`)).toBeChecked();
    await savePerson(page);
    await expect(page).toHaveURL(/saved=1/);
    await page.goto(href!);
    await expect(page.locator(`#tracesToo-${trait}`)).toBeChecked();

    sheet = await check();
    const panel = sheet.locator('.verdict-panel');
    await expect(panel).toContainText('Passt nicht');
    await expect(panel.locator('[data-scan-traces]')).toContainText(`Kann Spuren enthalten: ${word}`);
    await expect(sheet.locator('.scan-answer__traces')).toHaveCount(0);
    await expectNoHorizontalScroll(page);
  } finally {
    // Also on a failed assertion: the person must not stay in the shared demo settings.
    await context.clearCookies({ name: 'dao-fuer' });
    await page.goto(href!);
    await page.locator('form[action="/profile/delete"] button').click();
    await expect(page).toHaveURL(/\/profile\?deleted=1/);
  }
});
}

// The demo "Reisbeilage" names no traces, only a factory that also processes grain with gluten.
test('Check a product: a factory note counts as traces, and gluten may be wheat', async ({ page, context, baseURL }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool, writes the shared demo settings');
  const name = `Werk ${Date.now() % 100000}`;
  await page.goto('/profile/person/new');
  await page.locator('#name').fill(name);
  await openPersonSheet(page, 'allergies');
  const chip = page.locator('label.chip', { has: page.locator('input[name="avoid"][value="Wheat"]') }).first();
  if (!(await chip.isVisible())) await page.locator('details.traits__all .more__summary').click();
  await chip.click();
  await savePerson(page);
  await expect(page).toHaveURL(/saved=1/);
  const href = await page.locator('a.row[href^="/profile/person/"]', { hasText: name }).getAttribute('href');

  try {
    await context.addCookies([{ name: 'dao-fuer', value: href!.split('/').pop()!, url: baseURL! }]);
    await page.goto('/shopping?scan=2000000000053');
    const sheet = page.locator('#scan');
    await expect(sheet.getByRole('heading', { name: 'Reisbeilage Demo' })).toBeVisible();
    await expect(sheet.locator('.verdict-panel')).toHaveClass(/verdict-panel--ok/);
    await expect(sheet.locator('.scan-answer__traces')).toHaveText('Kann Spuren von Gluten enthalten. Das kann auch Weizen sein.');

    // The row of the products checked last names them too, next to its light.
    await page.goto('/shopping?scan=1');
    await sheet.getByLabel('Oder Nummer eintippen').fill('2000000000053');
    await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen', exact: true }).click());
    await afterPost(page, () => sheet.getByRole('link', { name: 'Nächstes Produkt' }).click());
    const checked = sheet.locator('.scan-recent .row', { hasText: 'Reisbeilage Demo' });
    await expect(checked.locator('.scan-answer__traces')).toHaveText('Kann Spuren von Gluten enthalten. Das kann auch Weizen sein.');
    await expect(checked.locator('.verdict')).toHaveText('Passt');
    await expectNoHorizontalScroll(page);
    for (const scheme of ['light', 'dark'] as const) {
      if (!process.env.SCAN_SHOTS) break;
      await page.emulateMedia({ colorScheme: scheme });
      await page.screenshot({ path: `${process.env.SCAN_SHOTS}/${scheme}.png` });
    }
  } finally {
    await context.clearCookies({ name: 'dao-fuer' });
    await page.goto(href!);
    await page.locator('form[action="/profile/delete"] button').click();
    await expect(page).toHaveURL(/\/profile\?deleted=1/);
  }
});
