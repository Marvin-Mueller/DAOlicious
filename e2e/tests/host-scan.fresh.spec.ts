import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';
import { expectAccessibleInBothSchemes } from './axe';
import { withCamera } from './camera';
import { withClipboard } from './clipboard';

// The host's page has the ways in of the app's scan page (docs/features/host-guide.md). The fresh
// household reads photos and texts with a fixed answer instead of Claude.

test('A host checks a photo and a pasted recipe, and shares it only on purpose', { tag: '@ingest' }, async ({ page, browser }, info) => {
  test.setTimeout(120_000);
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
    await withCamera(theirs);
    await withClipboard(theirs, 'Hirse-Pfanne\n150 g Hirse\n2 Pastinaken\nZubereitung:\nGaren, anbraten, mischen.');
    await theirs.goto(link);
    const answer = theirs.locator('.host__answer');

    // The camera waits for the tap, then its picture is answered without a step in between.
    await expect(theirs.locator('[data-scan-view]')).toHaveCount(0);
    await theirs.getByRole('link', { name: 'Scannen' }).click();
    await expect(theirs.locator('[data-state="live"]')).toBeVisible();
    await expectNoHorizontalScroll(theirs);
    await expectAccessibleInBothSchemes(theirs);
    await afterPost(theirs, () => theirs.getByRole('button', { name: 'Foto machen' }).click());
    await expect(answer).toContainText('Hirse-Pfanne mit Pastinake', { timeout: 60_000 });
    await expect(theirs.getByRole('textbox')).toHaveValue(/150 g Hirse/);

    // So is a pasted recipe. Nothing of either has reached the household.
    await theirs.getByRole('link', { name: 'Scannen' }).click();
    await afterPost(theirs, () => theirs.getByRole('button', { name: 'Einfügen', exact: true }).click());
    await expect(answer).toContainText('Hirse-Pfanne mit Pastinake', { timeout: 60_000 });
    await page.goto('/import');
    await expect(page.locator('.open-draft')).toHaveCount(0);

    await afterPost(theirs, () => theirs.getByRole('button', { name: 'Rezept mit ihnen teilen' }).click());
    await expect(theirs.getByText('Geteilt', { exact: true })).toBeVisible();
    await expect(theirs.getByRole('button', { name: 'Rezept mit ihnen teilen' })).toHaveCount(0);
    await expectAccessibleInBothSchemes(theirs);

    await page.goto('/import');
    await page.locator('.open-draft').getByRole('link').first().click();
    await expect(page.locator('input[name="Form.Title"]')).toHaveValue('Hirse-Pfanne mit Pastinake');
    await page.locator('button[name="Form.Action"][value="discard"]').click();
    await expect(page).not.toHaveURL(/\/import\/draft\//);

    await page.goto('/eating-out');
    await page.getByRole('button', { name: 'Für Gastgeber' }).click();
    await sheet.getByRole('button', { name: /^Link beenden/ }).first().click();
    await expect(sheet.getByRole('button', { name: /^Link beenden/ })).toHaveCount(0);
  } finally {
    await host.close();
  }
});
