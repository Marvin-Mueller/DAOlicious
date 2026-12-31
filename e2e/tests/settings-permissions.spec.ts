import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Settings → App → Berechtigungen (stage 2, docs/plans/settings-as-sheets.md): the row
// opens a sheet that shows, per permission, what this browser allows, read on the device.

test('Berechtigungen: the sheet shows what this device allows', async ({ page, context }) => {
  await context.grantPermissions(['notifications', 'camera']);
  await page.goto('/profile');
  const row = page.getByTestId('permissions-row');
  await expect(row).toContainText('Mitteilungen, Kamera, Standort');
  await row.click();

  const sheet = page.locator('#berechtigungen');
  await expect(sheet).toBeVisible();
  await expect(sheet.getByRole('heading', { name: 'Berechtigungen' })).toBeVisible();
  const state = (name: string) => sheet.getByTestId(`permission-${name}`).locator('[data-state]:visible');
  await expect(state('notifications')).toHaveText('Erlaubt');
  await expect(state('camera')).toHaveText('Erlaubt');
  // How to change it is folded, for phone and browser.
  const [iphone, browser] = [sheet.getByText(/^iPhone:/), sheet.getByText(/^Im Browser:/)];
  await expect(iphone).toBeHidden();
  await sheet.getByText('So änderst du es').click();
  await expect(iphone).toBeVisible();
  await expect(browser).toBeVisible();
  await expectNoHorizontalScroll(page);

  // A change in the browser shows while the sheet is open.
  await context.clearPermissions();
  await expect(state('camera')).toHaveText('Noch nicht gefragt');

  await sheet.getByRole('button', { name: 'Schliessen' }).click();
  await expect(sheet).toBeHidden();
});
