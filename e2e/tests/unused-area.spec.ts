import { writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// The household next door has not used the diary for three months. Every answer is
// for good, so each test starts with its own record of the use.
test.use({ baseURL: process.env.E2E_TRIP_URL ?? 'http://localhost:5244' });
test.describe.configure({ mode: 'serial' });

test.beforeEach(({}, info) => {
  test.skip(info.project.name !== 'handy', 'one household, so on the phone only');
  const since = new Date(Date.now() - 90 * 86_400_000).toISOString().slice(0, 10);
  writeFileSync(join(process.env.E2E_TRIP_DATA!, 'area-use.json'), JSON.stringify([
    { since, areas: ['WeekPlan', 'Shopping'].map(area => ({ area, kept: true })) },
  ]));
});

test('An area nobody uses stays after "Keep", and nobody asks again', async ({ page }) => {
  const line = page.getByTestId('unused-area');
  const row = page.locator('[data-tour="nav-diary"]');
  await page.goto('/setup/later?returnUrl=/');
  await expect(line).toContainText('Tagebuch ausblenden?');

  await afterPost(page, () => line.getByRole('button', { name: 'Behalten' }).click());
  await expect(line).toHaveCount(0);
  await expect(row).toBeVisible();
  await page.reload();
  await expect(row).toBeVisible();
  await expect(line).toHaveCount(0);
});

test('An area nobody uses can be hidden and brought back', async ({ page }) => {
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
