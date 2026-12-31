import { test, expect, expectClosesSmoothly, expectNoHorizontalScroll } from './fixtures';
import { expectAccessibleInBothSchemes } from './axe';

// The link for whoever cooks for the household (docs/features/host-guide.md): made below the
// allergy card, opened without the household's cookies, ended again. Leaves no link behind.

test('A host opens the link without an account until it is ended', async ({ page, browser, baseURL }, info) => {
  test.skip(info.project.name !== 'handy', 'shared household, phone run only');
  // Not "everyone": a link ends with any person on it, and other specs add and delete theirs meanwhile.
  await page.context().addCookies([{ name: 'dao-fuer', value: 'standard', url: baseURL! }]);

  await page.goto('/eating-out');
  await page.getByRole('button', { name: 'Für Gastgeber' }).click();
  const sheet = page.locator('#host-link');
  await sheet.getByRole('button', { name: 'Link erstellen' }).click();
  const field = sheet.locator('#host-link-url');
  await expect(field).toHaveValue(/\/host\/[A-Za-z0-9_-]{30,}$/);
  const link = await field.inputValue();

  const host = await browser.newContext({ locale: 'de-CH', viewport: info.project.use.viewport });
  try {
    const theirs = await host.newPage();
    await theirs.goto(link);
    await expect(theirs.getByRole('heading', { level: 1 })).toHaveText('Kochen für uns');
    await expect(theirs.getByRole('heading', { name: 'Passt das?' })).toBeVisible();
    await expect(theirs.locator('details[open]')).toHaveCount(0);
    await expect(theirs.getByRole('navigation')).toHaveCount(0);
    await expectNoHorizontalScroll(theirs);
    await expectAccessibleInBothSchemes(theirs);

    // A food is answered at once, a list after the ingest has rated it.
    const typed = theirs.getByRole('textbox');
    const answer = theirs.locator('.host__answer');
    await typed.fill('Rahm');
    await theirs.getByRole('button', { name: 'Prüfen' }).click();
    await expect(answer).toContainText('Rahm');
    await typed.fill('200 g Reis\n2 dl Rahm\n1 Quarxyz');
    await theirs.getByRole('button', { name: 'Prüfen' }).click();
    await expect(answer).toContainText('Quarxyz', { timeout: 30_000 });
    await expect(answer).toContainText('nicht geprüft');
    await expectNoHorizontalScroll(theirs);
    await expectAccessibleInBothSchemes(theirs);

    // Shown once: opening the card again has the open link to end, not its address.
    await page.goto('/eating-out');
    await page.getByRole('button', { name: 'Für Gastgeber' }).click();
    await expect(field).toHaveCount(0);
    const end = sheet.getByRole('button', { name: /^Link beenden/ });
    const open = await end.count();
    await page.emulateMedia({ reducedMotion: 'reduce' }); // nothing moves, the link still ends (checked below)
    // The row closes before the form is sent: leaving the page earlier would call the request off.
    const ended = page.waitForResponse(r => r.request().method() === 'POST' && r.url().endsWith('/end'));
    await end.first().click();
    await ended;
    await expect(end).toHaveCount(open - 1);
    await page.emulateMedia({ reducedMotion: 'no-preference' });

    const makeLink = async () => {
      await page.goto('/eating-out');
      await page.getByRole('button', { name: 'Für Gastgeber' }).click();
      await sheet.getByRole('button', { name: 'Link erstellen' }).click();
      return { id: await sheet.locator('.invite-code').getAttribute('data-link-id'), url: await field.inputValue() };
    };
    const older = await makeLink();
    const { id, url } = await makeLink();

    // An older link ended next to a fresh code: only its row goes, the code cannot be shown again and stays.
    await expectClosesSmoothly(page, [`#host-link li:has(form[data-ends-link="${older.id}"])`], () => sheet.locator(`form[data-ends-link="${older.id}"] button`).click());
    await expect(field).toHaveValue(url);
    await expect(sheet.getByRole('img', { name: 'QR-Code: Für Gastgeber' })).toBeVisible();
    await theirs.goto(older.url);
    await expect(theirs.getByRole('heading', { level: 1 })).toHaveText('Dieser Link gilt nicht mehr');
    await theirs.goto(url);
    await expect(theirs.getByRole('heading', { level: 1 })).toHaveText('Kochen für uns');

    // Ended next to its fresh code, the code closes with it.
    await expectClosesSmoothly(page, ['#host-link .invite-code', `#host-link li:has(form[data-ends-link="${id}"])`], () => sheet.locator(`form[data-ends-link="${id}"] button`).click());

    await theirs.goto(link);
    await expect(theirs.getByRole('heading', { level: 1 })).toHaveText('Dieser Link gilt nicht mehr');
  } finally {
    await host.close();
  }
});
