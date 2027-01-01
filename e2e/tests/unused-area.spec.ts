import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// A household that has not used the diary for three months (scripts/e2e.sh). One household, and
// "Keep" is for good, so everything is one walk on the phone.
test.use({ baseURL: process.env.E2E_TRIP_URL ?? 'http://localhost:5244' });

test('An area nobody uses can be hidden, brought back and kept', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'one household, so on the phone only');
  const line = page.getByTestId('unused-area');
  const row = page.locator('[data-tour="nav-diary"]');

  await page.goto('/setup/later?returnUrl=/');
  await expect(line).toContainText('Tagebuch ausblenden?');
  for (const button of await line.getByRole('button').all()) {
    expect((await button.boundingBox())!.height).toBeGreaterThanOrEqual(44);
  }
  const size = page.viewportSize()!;
  await page.setViewportSize({ width: 320, height: size.height });
  await expectNoHorizontalScroll(page);
  await page.setViewportSize(size);

  // Hidden: the row and the line are gone, and the notice says where it can be switched on.
  await afterPost(page, () => line.getByRole('button', { name: 'Ausblenden' }).click());
  await expect(row).toHaveCount(0);
  await expect(line).toHaveCount(0);
  const notice = page.locator('.notice--undo');
  await expect(notice.getByRole('link', { name: 'Einstellungen › Bereiche' })).toHaveAttribute('href', '/profile/areas');

  await afterPost(page, () => notice.getByRole('button', { name: 'Rückgängig' }).click());
  await expect(row).toBeVisible();
  await expect(line).toHaveCount(0);
  await page.reload();
  await expect(row).toBeVisible();
  await expect(line).toHaveCount(0);
});
