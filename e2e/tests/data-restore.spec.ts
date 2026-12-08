import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Restore from a ZIP file" on the privacy page. A real restore replaces the shared demo
// data that other specs use in parallel, so this taps through the form with a file that is
// not an export: the page must explain it, keep the form open and change nothing.
// The successful restore is covered by DataRestoreTests.
test('Restore form refuses a file that is not an export and says why', async ({ page, hasTouch }) => {
  await page.goto('/datenschutz');
  const open = page.locator('.privacy__restore > summary');
  await expect(open).toBeVisible();
  await (hasTouch ? open.tap() : open.click());

  const confirm = page.getByRole('switch', { name: /Jetzige Daten ersetzen/ });
  await expect(confirm).toBeVisible();
  await expectNoHorizontalScroll(page);

  await page.getByLabel('ZIP-Datei').setInputFiles({
    name: 'daolicious-2026-12-07.zip',
    mimeType: 'application/zip',
    buffer: Buffer.from('not a zip'),
  });
  await (hasTouch ? confirm.tap() : confirm.click());
  await expect(confirm).toBeChecked();

  await page.getByRole('button', { name: 'Wiederherstellen' }).click();

  await expect(page).toHaveURL(/wiederherstellen=kaputt/);
  await expect(page.getByRole('alert')).toContainText('Es wurde nichts geändert');
  // The form stays open for the next try.
  await expect(page.getByLabel('ZIP-Datei')).toBeVisible();
  await expect(page.locator('a[href="/daten/export"]')).toBeVisible();
});
